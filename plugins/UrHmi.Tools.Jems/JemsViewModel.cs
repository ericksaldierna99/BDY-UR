using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed partial class JemsViewModel : ObservableObject, IDisposable
{
    public const string MissingUserTokenMessage = "Sign in first. UserToken is empty.";

    private readonly IJemsAuthClient _auth;
    private readonly string? _configDirectory;
    private readonly string _configPath;
    private readonly SynchronizationContext? _ui;
    private int _disposed;
    private string _signInUrl;
    private string _getWipUrl;

    /// <summary>Sign In response body, held in memory only. Never written to jems.json.</summary>
    private string _userToken = string.Empty;

    public JemsViewModel(
        IToolHost host,
        JemsConfiguration? configuration = null,
        IJemsAuthClient? authClient = null,
        string? configDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ui = SynchronizationContext.Current;
        var loaded = configuration ?? JemsConfigStore.LoadOrCreate(configDirectory);
        _configDirectory = configDirectory;
        _configPath = JemsConfigStore.ResolvePath(configDirectory);
        _auth = authClient ?? NullJemsAuthClient.Instance;
        _user = loaded.User;
        _password = loaded.Password;
        _signInUrl = loaded.SignInUrl;
        _getWipUrl = loaded.GetWipUrl;
    }

    [ObservableProperty]
    private string _user = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _answer = string.Empty;

    /// <summary>Editable serial for Get info. Not persisted to jems.json.</summary>
    [ObservableProperty]
    private string _testSn = string.Empty;

    [ObservableProperty]
    private string _getInfoAnswer = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LogInCommand))]
    [NotifyCanExecuteChangedFor(nameof(GetInfoCommand))]
    private bool _isBusy;

    internal string SignInUrl => _signInUrl;

    internal string GetWipUrl => _getWipUrl;

    internal string UserToken => _userToken;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _userToken = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanLogIn))]
    private async Task LogInAsync()
    {
        IsBusy = true;
        try
        {
            ReloadFromJson();
            var result = await _auth.SignInAsync(User, Password, _signInUrl).ConfigureAwait(false);
            Post(() =>
            {
                Answer = result.Body ?? string.Empty;
                _userToken = result.Succeeded ? result.Body ?? string.Empty : string.Empty;
            });
        }
        catch (Exception ex)
        {
            Post(() =>
            {
                Answer = ex.Message;
                _userToken = string.Empty;
            });
        }
        finally
        {
            Post(() => IsBusy = false);
        }
    }

    [RelayCommand(CanExecute = nameof(CanGetInfo))]
    private async Task GetInfoAsync()
    {
        if (string.IsNullOrEmpty(_userToken))
        {
            GetInfoAnswer = MissingUserTokenMessage;
            return;
        }

        IsBusy = true;
        try
        {
            ReloadFromJson();
            var result = await _auth
                .GetWipInformationAsync(_getWipUrl, TestSn, _userToken)
                .ConfigureAwait(false);
            Post(() => GetInfoAnswer = result.Body ?? string.Empty);
        }
        catch (Exception ex)
        {
            Post(() => GetInfoAnswer = ex.Message);
        }
        finally
        {
            Post(() => IsBusy = false);
        }
    }

    private bool CanLogIn() => !IsBusy;

    private bool CanGetInfo() => !IsBusy;

    private void ReloadFromJson()
    {
        if (!File.Exists(_configPath))
        {
            return;
        }

        var latest = JemsConfigStore.LoadOrCreate(_configDirectory);
        User = latest.User;
        Password = latest.Password;
        if (JemsConfiguration.IsValidSignInUrl(latest.SignInUrl))
        {
            _signInUrl = latest.SignInUrl;
        }

        if (JemsConfiguration.IsValidGetWipUrl(latest.GetWipUrl))
        {
            _getWipUrl = latest.GetWipUrl;
        }
    }

    private void Post(Action action)
    {
        if (_ui is null)
        {
            action();
            return;
        }

        _ui.Post(_ => action(), null);
    }
}
