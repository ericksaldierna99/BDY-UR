using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public interface IJemsGetInfo
{
    Task RunGetInfoAsync(string? serialNumber = null);
}

public sealed partial class JemsViewModel : ObservableObject, IJemsGetInfo, IDisposable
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
        GetInfoCommand = new AsyncRelayCommand<string?>(serial =>
        {
            if (serial is not null)
            {
                TestSn = serial;
            }

            return GetInfoAsync();
        });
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
    private bool _isBusy;

    /// <summary>
    /// Always executable. CanExecute was !IsBusy, which made Get info a silent no-op when Log In left IsBusy stuck
    /// or while AsyncRelayCommand considered a prior run still running.
    /// </summary>
    public IAsyncRelayCommand GetInfoCommand { get; }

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

    /// <summary>Click passes the SN textbox text so SerialNumber is never frozen from an earlier load.</summary>
    public Task RunGetInfoAsync(string? serialNumber = null)
    {
        if (serialNumber is not null)
        {
            TestSn = serialNumber;
        }

        return GetInfoAsync();
    }

    private async Task GetInfoAsync()
    {
        ReloadFromJson();
        var sn = TestSn ?? string.Empty;
        var url = JemsConfiguration.WithSerialNumber(_getWipUrl, sn);
        try
        {
            if (string.IsNullOrEmpty(_userToken))
            {
                SetGetInfoAnswer(MissingUserTokenMessage);
                return;
            }

            SetGetInfoAnswer("Requesting…" + Environment.NewLine + url);
            var result = await _auth
                .GetWipInformationAsync(_getWipUrl, sn, _userToken)
                .ConfigureAwait(false);
            var body = result.Body ?? string.Empty;
            if (!result.Succeeded)
            {
                SetGetInfoAnswer(
                    (string.IsNullOrWhiteSpace(body) ? $"HTTP {result.StatusCode}: empty response." : body)
                    + Environment.NewLine
                    + url);
                return;
            }

            SetGetInfoAnswer(string.IsNullOrWhiteSpace(body)
                ? $"HTTP {result.StatusCode}: empty response." + Environment.NewLine + url
                : body);
        }
        catch (Exception ex)
        {
            SetGetInfoAnswer(FormatGetInfoError(ex, url));
        }
    }

    private bool CanLogIn() => !IsBusy;

    /// <summary>Never put the UserToken value in the Get-info box.</summary>
    internal static string FormatGetInfoError(Exception ex, string url)
    {
        ArgumentNullException.ThrowIfNull(ex);
        if (IsCookieDump(ex))
        {
            return "The UserToken cookie could not be sent." + Environment.NewLine + url;
        }

        return ex.Message + Environment.NewLine + url;
    }

    private static bool IsCookieDump(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is CookieException || LooksLikeCookieDump(current.Message))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeCookieDump(string message) =>
        message.Contains("UserToken=", StringComparison.Ordinal)
        || message.Contains("part of the cookie is invalid", StringComparison.OrdinalIgnoreCase);

    private void SetGetInfoAnswer(string text)
    {
        GetInfoAnswer = text;
        Post(() => GetInfoAnswer = text);
    }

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
