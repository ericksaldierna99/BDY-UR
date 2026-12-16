using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed partial class JemsViewModel : ObservableObject, IDisposable
{
    private readonly IJemsAuthClient _auth;
    private readonly string? _configDirectory;
    private readonly string _configPath;
    private readonly SynchronizationContext? _ui;
    private int _disposed;
    private string _signInUrl;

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
    }

    [ObservableProperty]
    private string _user = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _answer = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LogInCommand))]
    private bool _isBusy;

    public void Dispose() => Interlocked.Exchange(ref _disposed, 1);

    [RelayCommand(CanExecute = nameof(CanLogIn))]
    private async Task LogInAsync()
    {
        IsBusy = true;
        try
        {
            ReloadFromJson();
            var body = await _auth.SignInAsync(User, Password, _signInUrl).ConfigureAwait(false);
            Post(() => Answer = body ?? string.Empty);
        }
        catch (Exception ex)
        {
            Post(() => Answer = ex.Message);
        }
        finally
        {
            Post(() => IsBusy = false);
        }
    }

    private bool CanLogIn() => !IsBusy;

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
