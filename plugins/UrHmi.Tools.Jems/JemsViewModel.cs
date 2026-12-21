using System.Net;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Domain;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public interface IJemsGetInfo
{
    Task RunGetInfoAsync(string? serialNumber = null);
    void UsePrompt(IJemsPrompt prompt);
}

public sealed partial class JemsViewModel : ObservableObject, IJemsGetInfo, IDisposable
{
    public const string MissingUserTokenMessage = "Sign in first. UserToken is empty.";
    public const string MissingWipIdMessage = "WipId is empty.";
    public const string ReadyPopup = "Unit ready to be processed in this station";
    public const string NotReadyPopup = "Unit not ready for this station";
    public const string StationNotReadyPopup = "Unit Not Ready for this station";
    public const string FailedPopup = "Failed at getting Information";
    public const string ScanTimeoutPopup = "Scan timed out.";
    public const string GetInfoTimeoutPopup = "Get info timed out.";
    public const string RouteStepTimeoutPopup = "RouteStep timed out.";

    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true
    };

    private readonly IToolHost _host;
    private readonly IJemsAuthClient _auth;
    private IJemsPrompt _prompt;
    private readonly string? _configDirectory;
    private readonly string _configPath;
    private readonly SynchronizationContext? _ui;
    private int _disposed;
    private string _signInUrl;
    private string _getWipUrl;
    private string _startWipUrl;
    private string _autoAssembleWipUrl;
    private string _completeWipUrl;
    private string _routeStep;

    /// <summary>Sign In response body, held in memory only. Never written to jems.json.</summary>
    private string _userToken = string.Empty;
    private readonly JemsUserSession? _session;

    public JemsViewModel(
        IToolHost host,
        JemsConfiguration? configuration = null,
        IJemsAuthClient? authClient = null,
        string? configDirectory = null,
        IJemsPrompt? prompt = null)
        : this(host, configuration, authClient, configDirectory, prompt, session: null)
    {
    }

    internal JemsViewModel(
        IToolHost host,
        JemsConfiguration? configuration,
        IJemsAuthClient? authClient,
        string? configDirectory,
        IJemsPrompt? prompt,
        JemsUserSession? session)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _ui = SynchronizationContext.Current;
        var loaded = configuration ?? JemsConfigStore.LoadOrCreate(configDirectory);
        _configDirectory = configDirectory;
        _configPath = JemsConfigStore.ResolvePath(configDirectory);
        _auth = authClient ?? NullJemsAuthClient.Instance;
        _prompt = prompt ?? NullJemsPrompt.Instance;
        _session = session;
        _user = loaded.User;
        _password = loaded.Password;
        _signInUrl = loaded.SignInUrl;
        _getWipUrl = loaded.GetWipUrl;
        _startWipUrl = loaded.StartWipUrl;
        _autoAssembleWipUrl = loaded.AutoAssembleWipUrl;
        _completeWipUrl = loaded.CompleteWipUrl;
        _routeStep = string.IsNullOrWhiteSpace(loaded.RouteStep)
            ? JemsConfiguration.DefaultRouteStep
            : loaded.RouteStep;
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

    /// <summary>Filled from Get info JSON field WipId (any nesting). Not persisted. Operator cannot edit.</summary>
    [ObservableProperty]
    private string _wipId = string.Empty;

    /// <summary>Start Wip answer box. Pretty-printed POST response.</summary>
    [ObservableProperty]
    private string _startWipAnswer = string.Empty;

    /// <summary>Auto Assemble Wip answer box. Pretty-printed POST response.</summary>
    [ObservableProperty]
    private string _autoAssembleWipAnswer = string.Empty;

    /// <summary>Complete Wip answer box. Pretty-printed POST response.</summary>
    [ObservableProperty]
    private string _completeWipAnswer = string.Empty;

    /// <summary>Abort Wip answer box. Empty until Erick provides the API.</summary>
    [ObservableProperty]
    private string _abortWipAnswer = string.Empty;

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

    internal string StartWipUrl => _startWipUrl;

    internal string AutoAssembleWipUrl => _autoAssembleWipUrl;

    internal string CompleteWipUrl => _completeWipUrl;

    internal string RouteStep => _routeStep;

    internal string UserToken => _session?.Peek() ?? _userToken;

    public void UsePrompt(IJemsPrompt prompt) =>
        _prompt = prompt ?? NullJemsPrompt.Instance;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _userToken = string.Empty;
    }

    /// <summary>
    /// Always executable. POST startWipUrl with WipId from the Get info textbox. Command only.
    /// </summary>
    [RelayCommand]
    private async Task StartWipAsync()
    {
        ReloadFromJson();
        var wipId = (WipId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(wipId))
        {
            SetStartWipAnswer(MissingWipIdMessage);
            return;
        }

        var token = await TokenAsync().ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            SetStartWipAnswer(MissingUserTokenMessage);
            return;
        }

        var url = JemsConfiguration.WithWipId(_startWipUrl, wipId);
        try
        {
            var result = await _auth
                .StartWipAsync(_startWipUrl, wipId, token)
                .ConfigureAwait(false);
            var body = result.Body ?? string.Empty;
            if (!result.Succeeded)
            {
                SetStartWipAnswer(
                    (string.IsNullOrWhiteSpace(body)
                        ? $"HTTP {result.StatusCode}: empty response."
                        : PrettyPrintGetInfoBody(body))
                    + Environment.NewLine
                    + url);
                return;
            }

            if (string.IsNullOrWhiteSpace(body))
            {
                SetStartWipAnswer($"HTTP {result.StatusCode}: empty response." + Environment.NewLine + url);
                return;
            }

            SetStartWipAnswer(PrettyPrintGetInfoBody(body));
        }
        catch (Exception ex)
        {
            SetStartWipAnswer(FormatGetInfoError(ex, url));
        }
    }

    /// <summary>
    /// Always executable. POST autoAssembleWipUrl with WipId from the Get info textbox. No request body. Command only.
    /// </summary>
    [RelayCommand]
    private async Task AutoAssembleWipAsync()
    {
        ReloadFromJson();
        var wipId = (WipId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(wipId))
        {
            SetAutoAssembleWipAnswer(MissingWipIdMessage);
            return;
        }

        var token = await TokenAsync().ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            SetAutoAssembleWipAnswer(MissingUserTokenMessage);
            return;
        }

        var url = JemsConfiguration.WithWipId(_autoAssembleWipUrl, wipId);
        try
        {
            var result = await _auth
                .AutoAssembleWipAsync(_autoAssembleWipUrl, wipId, token)
                .ConfigureAwait(false);
            var body = result.Body ?? string.Empty;
            if (!result.Succeeded)
            {
                SetAutoAssembleWipAnswer(
                    (string.IsNullOrWhiteSpace(body)
                        ? $"HTTP {result.StatusCode}: empty response."
                        : PrettyPrintGetInfoBody(body))
                    + Environment.NewLine
                    + url);
                return;
            }

            if (string.IsNullOrWhiteSpace(body))
            {
                SetAutoAssembleWipAnswer($"HTTP {result.StatusCode}: empty response." + Environment.NewLine + url);
                return;
            }

            SetAutoAssembleWipAnswer(PrettyPrintGetInfoBody(body));
        }
        catch (Exception ex)
        {
            SetAutoAssembleWipAnswer(FormatGetInfoError(ex, url));
        }
    }

    /// <summary>
    /// Always executable. POST completeWipUrl with WipId from the Get info textbox,
    /// Screw 1–17 torque/angle from the Screwing Database for that SN. Command only.
    /// </summary>
    [RelayCommand]
    private async Task CompleteWipAsync()
    {
        ReloadFromJson();
        var wipId = (WipId ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(wipId))
        {
            SetCompleteWipAnswer(MissingWipIdMessage);
            return;
        }

        var token = await TokenAsync().ConfigureAwait(false);
        if (string.IsNullOrEmpty(token))
        {
            SetCompleteWipAnswer(MissingUserTokenMessage);
            return;
        }

        var url = JemsConfiguration.WithWipId(_completeWipUrl, wipId);
        var screws = ReadScrewsForComplete(CompleteSerial());
        try
        {
            var result = await _auth
                .CompleteWipAsync(_completeWipUrl, wipId, token, screws, _host.ScrewLimits)
                .ConfigureAwait(false);
            var body = result.Body ?? string.Empty;
            if (!result.Succeeded)
            {
                SetCompleteWipAnswer(
                    (string.IsNullOrWhiteSpace(body)
                        ? $"HTTP {result.StatusCode}: empty response."
                        : PrettyPrintGetInfoBody(body))
                    + Environment.NewLine
                    + url);
                return;
            }

            if (string.IsNullOrWhiteSpace(body))
            {
                SetCompleteWipAnswer($"HTTP {result.StatusCode}: empty response." + Environment.NewLine + url);
                return;
            }

            SetCompleteWipAnswer(PrettyPrintGetInfoBody(body));
        }
        catch (Exception ex)
        {
            SetCompleteWipAnswer(FormatGetInfoError(ex, url));
        }
    }

    /// <summary>UI placeholder. Do not call JEMS until the Abort Wip URL is provided.</summary>
    [RelayCommand]
    private void AbortWip()
    {
    }

    [RelayCommand(CanExecute = nameof(CanLogIn))]
    private async Task LogInAsync()
    {
        IsBusy = true;
        try
        {
            ReloadFromJson();
            var result = await _auth.SignInAsync(User, Password, _signInUrl).ConfigureAwait(false);
            var token = result.Succeeded ? result.Body ?? string.Empty : string.Empty;
            _session?.Replace(token);
            Post(() =>
            {
                Answer = result.Body ?? string.Empty;
                _userToken = token;
            });
        }
        catch (Exception ex)
        {
            _session?.Replace(string.Empty);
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
            var token = await TokenAsync().ConfigureAwait(false);
            if (string.IsNullOrEmpty(token))
            {
                SetGetInfoAnswer(MissingUserTokenMessage);
                SetWipId(string.Empty);
                ShowPopup(FailedPopup);
                return;
            }

            SetGetInfoAnswer("Requesting…" + Environment.NewLine + url);
            var result = await _auth
                .GetWipInformationAsync(_getWipUrl, sn, token)
                .ConfigureAwait(false);
            var body = result.Body ?? string.Empty;
            if (!result.Succeeded)
            {
                SetGetInfoAnswer(
                    (string.IsNullOrWhiteSpace(body)
                        ? $"HTTP {result.StatusCode}: empty response."
                        : PrettyPrintGetInfoBody(body))
                    + Environment.NewLine
                    + url);
                SetWipId(string.Empty);
                ShowPopup(FailedPopup);
                return;
            }

            if (string.IsNullOrWhiteSpace(body))
            {
                SetGetInfoAnswer($"HTTP {result.StatusCode}: empty response." + Environment.NewLine + url);
                SetWipId(string.Empty);
                ShowPopup(FailedPopup);
                return;
            }

            SetGetInfoAnswer(PrettyPrintGetInfoBody(body));
            SetWipId(TryFindWipId(body, out var wipId) ? wipId : string.Empty);
            ShowPopup(ClassifyGetInfoPopup(true, sn, body, _routeStep));
        }
        catch (Exception ex)
        {
            SetGetInfoAnswer(FormatGetInfoError(ex, url));
            SetWipId(string.Empty);
            ShowPopup(FailedPopup);
        }
    }

    private bool CanLogIn() => !IsBusy;

    internal static string PrettyPrintGetInfoBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return body;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return JsonSerializer.Serialize(document.RootElement, PrettyJson);
        }
        catch (JsonException)
        {
            return body;
        }
    }

    /// <summary>
    /// Ready / not-ready only after HTTP success with InQueueRouteStepName present.
    /// Everything else uses FailedPopup.
    /// </summary>
    internal static string ClassifyGetInfoPopup(
        bool httpSucceeded,
        string? serialNumber,
        string? body,
        string routeStep)
    {
        if (!httpSucceeded
            || string.IsNullOrWhiteSpace(serialNumber)
            || string.IsNullOrWhiteSpace(body)
            || !TryFindInQueueRouteStepName(body, out var name)
            || string.IsNullOrWhiteSpace(name))
        {
            return FailedPopup;
        }

        if (string.Equals(name.Trim(), (routeStep ?? string.Empty).Trim(), StringComparison.Ordinal))
        {
            return ReadyPopup;
        }

        return NotReadyPopup;
    }

    internal static bool TryFindInQueueRouteStepName(string json, out string value) =>
        TryFindJsonField(json, "InQueueRouteStepName", out value);

    internal static bool TryFindWipId(string json, out string value) =>
        TryFindJsonField(json, "WipId", out value);

    private static bool TryFindJsonField(string json, string name, out string value)
    {
        value = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            return TryFindProperty(document.RootElement, name, out value);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryFindProperty(JsonElement element, string name, out string value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, name, StringComparison.Ordinal)
                        && TryGetScalarText(property.Value, out value))
                    {
                        return true;
                    }
                }

                foreach (var property in element.EnumerateObject())
                {
                    if (TryFindProperty(property.Value, name, out value))
                    {
                        return true;
                    }
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (TryFindProperty(item, name, out value))
                    {
                        return true;
                    }
                }

                break;
        }

        value = string.Empty;
        return false;
    }

    private static bool TryGetScalarText(JsonElement element, out string value)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                value = element.GetString() ?? string.Empty;
                return true;
            case JsonValueKind.Number:
                value = element.GetRawText();
                return true;
            default:
                value = string.Empty;
                return false;
        }
    }

    private void ShowPopup(string message) => Post(() => _prompt.Show(message));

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

    private void SetWipId(string text)
    {
        WipId = text;
        Post(() => WipId = text);
    }

    private void SetStartWipAnswer(string text)
    {
        StartWipAnswer = text;
        Post(() => StartWipAnswer = text);
    }

    private void SetAutoAssembleWipAnswer(string text)
    {
        AutoAssembleWipAnswer = text;
        Post(() => AutoAssembleWipAnswer = text);
    }

    private void SetCompleteWipAnswer(string text)
    {
        CompleteWipAnswer = text;
        Post(() => CompleteWipAnswer = text);
    }

    private Task<string> TokenAsync() =>
        _session is null ? Task.FromResult(_userToken) : _session.GetTokenAsync();

    private string CompleteSerial()
    {
        if (!string.IsNullOrWhiteSpace(TestSn))
        {
            return TestSn.Trim();
        }

        var serial = _host.Barcode?.Current.SerialNumber;
        if (serial is { Freshness: not Freshness.Unavailable }
            && !string.IsNullOrWhiteSpace(serial.Value))
        {
            return serial.Value.Trim();
        }

        return string.Empty;
    }

    private IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadScrewsForComplete(string serialNumber) =>
        _host.Screwing?.ReadTorqueAndAngle(serialNumber)
        ?? [];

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

        if (JemsConfiguration.IsValidStartWipUrl(latest.StartWipUrl))
        {
            _startWipUrl = latest.StartWipUrl;
        }

        if (JemsConfiguration.IsValidAutoAssembleWipUrl(latest.AutoAssembleWipUrl))
        {
            _autoAssembleWipUrl = latest.AutoAssembleWipUrl;
        }

        if (JemsConfiguration.IsValidCompleteWipUrl(latest.CompleteWipUrl))
        {
            _completeWipUrl = latest.CompleteWipUrl;
        }

        _routeStep = string.IsNullOrWhiteSpace(latest.RouteStep)
            ? JemsConfiguration.DefaultRouteStep
            : latest.RouteStep;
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
