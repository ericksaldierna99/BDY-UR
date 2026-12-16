using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace UrHmi.Tools.Jems;

/// <summary>
/// Sign In: GET + HTTP Basic Auth, no UserToken cookie.
/// Other JEMS APIs: GET with Cookie UserToken=&lt;Sign In body&gt;. UseCookies is false so
/// HttpClient does not strip that header. CookieContainer.Add is not used: commas/semicolons throw.
/// TLS uses the default validator. Tests inject <see cref="HttpMessageHandler"/>; production does not skip certificates.
/// </summary>
public sealed class HttpJemsAuthClient : IJemsAuthClient, IDisposable
{
    internal const string UserTokenCookieName = "UserToken";
    internal const string UserTokenCookiePath = "/";

    private readonly HttpClient _http;
    private readonly CookieContainer _cookies;
    private readonly bool _ownsClient;

    public HttpJemsAuthClient(HttpMessageHandler? handler = null)
    {
        _cookies = new CookieContainer();
        if (handler is null)
        {
            _http = new HttpClient(CreateProductionHandler(_cookies), disposeHandler: true);
        }
        else if (handler is HttpClientHandler clientHandler)
        {
            DisableAutomaticCookies(clientHandler, _cookies);
            _http = new HttpClient(clientHandler, disposeHandler: true);
        }
        else
        {
            _http = new HttpClient(handler, disposeHandler: true);
        }

        _http.Timeout = TimeSpan.FromSeconds(15);
        _ownsClient = true;
    }

    internal HttpJemsAuthClient(HttpClient http)
    {
        _http = http;
        _cookies = new CookieContainer();
        _ownsClient = false;
    }

    internal CookieContainer Cookies => _cookies;

    public async Task<JemsHttpResult> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default)
    {
        var url = string.IsNullOrWhiteSpace(signInUrl)
            ? JemsConfiguration.DefaultSignInUrl
            : signInUrl.Trim();
        if (!JemsConfiguration.IsValidSignInUrl(url))
        {
            throw new ArgumentException("signInUrl must be an absolute http or https URL.", nameof(signInUrl));
        }

        var uri = new Uri(url, UriKind.Absolute);
        ClearUserTokenCookie(uri);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        var raw = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", raw);
        request.Headers.Remove("Cookie");

        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(userToken))
        {
            throw new InvalidOperationException(JemsViewModel.MissingUserTokenMessage);
        }

        var url = JemsConfiguration.WithSerialNumber(getWipUrl, serialNumber);
        var uri = new Uri(url, new UriCreationOptions
        {
            DangerousDisablePathAndQueryCanonicalization = true,
        });
        ClearUserTokenCookie(uri);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation("Cookie", FormatUserTokenCookie(userToken));

        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JemsHttpResult> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return new JemsHttpResult((int)response.StatusCode, body);
    }

    internal void SetUserTokenCookie(Uri requestUri, string signInBody)
    {
        ArgumentNullException.ThrowIfNull(requestUri);
        _ = signInBody;
        ClearUserTokenCookie(requestUri);
    }

    internal void ClearUserTokenCookie(Uri requestUri)
    {
        ArgumentNullException.ThrowIfNull(requestUri);
        foreach (Cookie existing in _cookies.GetCookies(CookieUri(requestUri)))
        {
            if (string.Equals(existing.Name, UserTokenCookieName, StringComparison.Ordinal))
            {
                existing.Expired = true;
            }
        }
    }

    /// <summary>
    /// Cookie name is exactly UserToken, path /, domain is the JEMS request host
    /// (stp012-stg.jemsms.corp.jabil.org for the cell getWipUrl). Value is the raw Sign In body.
    /// Do not CookieContainer.Add this cookie: commas and semicolons throw CookieException.
    /// </summary>
    internal static Cookie CreateUserTokenCookie(Uri requestUri, string signInBody)
    {
        ArgumentNullException.ThrowIfNull(requestUri);
        return new Cookie(
            UserTokenCookieName,
            ToCookieValue(signInBody),
            UserTokenCookiePath,
            requestUri.Host);
    }

    /// <summary>
    /// Strip CR/LF. Do not EscapeDataString — JEMS expects the Sign In body as-is. Do not log the input.
    /// </summary>
    internal static string ToCookieValue(string signInBody)
    {
        ArgumentNullException.ThrowIfNull(signInBody);
        return signInBody.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// Cookie request header. Quotes the value when it contains comma, semicolon, or quotes
    /// so HttpClient keeps a single Cookie header and does not strip it. The quoted text is the
    /// raw Sign In body, not percent-encoded.
    /// </summary>
    internal static string FormatUserTokenCookie(string signInBody) =>
        UserTokenCookieName + "=" + QuoteIfNeeded(ToCookieValue(signInBody));

    internal static string QuoteIfNeeded(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!NeedsQuote(value))
        {
            return value;
        }

        return "\"" + value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
    }

    private static bool NeedsQuote(string value)
    {
        foreach (var ch in value)
        {
            if (ch < 0x21 || ch > 0x7E || ch is '"' or ',' or ';' or '\\')
            {
                return true;
            }
        }

        return false;
    }

    private static Uri CookieUri(Uri requestUri) =>
        new(requestUri.GetLeftPart(UriPartial.Authority) + "/");

    private static HttpMessageHandler CreateProductionHandler(CookieContainer cookies)
    {
        var handler = new HttpClientHandler();
        DisableAutomaticCookies(handler, cookies);
        return handler;
    }

    private static void DisableAutomaticCookies(HttpClientHandler handler, CookieContainer cookies)
    {
        handler.UseCookies = false;
        handler.CookieContainer = cookies;
        handler.UseDefaultCredentials = false;
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
