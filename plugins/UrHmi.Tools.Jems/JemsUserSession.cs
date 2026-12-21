namespace UrHmi.Tools.Jems;

/// <summary>
/// In-memory UserToken from JEMS Sign In (GET + Basic Auth). Never written to jems.json.
/// Cached for <see cref="TokenLifetime"/>; Get info / Start / AutoAssemble / Complete
/// call <see cref="GetTokenAsync"/> so an expired token signs in again.
/// </summary>
internal sealed class JemsUserSession
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(10);

    internal const string StartupSignInFailedMessage = "JEMS Sign In failed.";

    private readonly IJemsAuthClient _auth;
    private readonly Func<JemsConfiguration> _load;
    private readonly IJemsPrompt _prompt;
    private readonly TimeProvider _clock;
    private readonly object _gate = new();
    private string _token = string.Empty;
    private DateTimeOffset _validUntil = DateTimeOffset.MinValue;
    private Task<string>? _inflight;

    public JemsUserSession(
        IJemsAuthClient auth,
        Func<JemsConfiguration>? load = null,
        IJemsPrompt? prompt = null,
        TimeProvider? clock = null)
    {
        _auth = auth;
        _load = load ?? (() => JemsConfigStore.LoadOrCreate());
        _prompt = prompt ?? NullJemsPrompt.Instance;
        _clock = clock ?? TimeProvider.System;
    }

    public string Peek()
    {
        lock (_gate)
        {
            return _token;
        }
    }

    public Task<string> SignInAtStartupAsync() => RefreshAsync(promptOnFailure: true);

    public Task<string> GetTokenAsync()
    {
        lock (_gate)
        {
            if (IsFresh_NoLock())
            {
                return Task.FromResult(_token);
            }
        }

        return RefreshAsync(promptOnFailure: false);
    }

    public void Replace(string signInBody)
    {
        lock (_gate)
        {
            Apply_NoLock(signInBody);
            _inflight = null;
        }
    }

    private Task<string> RefreshAsync(bool promptOnFailure)
    {
        lock (_gate)
        {
            if (IsFresh_NoLock())
            {
                return Task.FromResult(_token);
            }

            if (_inflight is { IsCompleted: false })
            {
                return _inflight;
            }

            var task = RefreshCoreAsync(promptOnFailure);
            _inflight = task;
            return task;
        }
    }

    private async Task<string> RefreshCoreAsync(bool promptOnFailure)
    {
        var configuration = _load();
        try
        {
            var result = await _auth
                .SignInAsync(configuration.User, configuration.Password, configuration.SignInUrl)
                .ConfigureAwait(false);
            var body = result.Succeeded ? result.Body ?? string.Empty : string.Empty;
            var parsed = string.IsNullOrWhiteSpace(body)
                ? string.Empty
                : HttpJemsAuthClient.ParseUserTokenValue(body);
            if (result.Succeeded && parsed.Length > 0)
            {
                lock (_gate)
                {
                    Apply_NoLock(body);
                }

                return body;
            }

            lock (_gate)
            {
                Apply_NoLock(string.Empty);
            }

            if (promptOnFailure)
            {
                ShowStartupFailure(result.StatusCode, null);
            }

            return string.Empty;
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                Apply_NoLock(string.Empty);
            }

            if (promptOnFailure)
            {
                ShowStartupFailure(0, ex);
            }

            return string.Empty;
        }
    }

    private void Apply_NoLock(string signInBody)
    {
        if (string.IsNullOrWhiteSpace(signInBody)
            || HttpJemsAuthClient.ParseUserTokenValue(signInBody).Length == 0)
        {
            _token = string.Empty;
            _validUntil = DateTimeOffset.MinValue;
            return;
        }

        _token = signInBody;
        _validUntil = _clock.GetUtcNow() + TokenLifetime;
    }

    private bool IsFresh_NoLock() =>
        _token.Length > 0 && _clock.GetUtcNow() < _validUntil;

    private void ShowStartupFailure(int statusCode, Exception? error)
    {
        if (error is not null)
        {
            _prompt.Show(JemsViewModel.FormatGetInfoError(error, StartupSignInFailedMessage));
            return;
        }

        if (statusCode > 0)
        {
            _prompt.Show($"{StartupSignInFailedMessage} HTTP {statusCode}.");
            return;
        }

        _prompt.Show(StartupSignInFailedMessage);
    }
}
