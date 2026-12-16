using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace UrHmi.Tools.Jems;

/// <summary>
/// Sign In: GET + HTTP Basic Auth, no UserToken cookie.
/// Other JEMS APIs: GET with cookie name UserToken, domain = JEMS host, path /, value = Sign In body.
/// TLS uses the default validator. Tests inject <see cref="HttpMessageHandler"/>; production does not skip certificates.
/// </summary>
public sealed class HttpJemsAuthClient : IJemsAuthClient, IDisposable
{
    internal const string UserTokenCookieName = "UserToken";
    internal const string UserTokenCookiePath = "/";

    private readonly HttpClient _http;
    private readonly CookieContainer _cookies;
    private readonly bool _ownsClient;
    private readonly bool _writeCookieHeader;

    public HttpJemsAuthClient(HttpMessageHandler? handler = null)
    {
        _cookies = new CookieContainer();
        if (handler is null)
        {
            _http = new HttpClient(CreateProductionHandler(_cookies), disposeHandler: true);
            _writeCookieHeader = false;
        }
        else if (handler is HttpClientHandler clientHandler)
        {
            clientHandler.UseCookies = true;
            clientHandler.CookieContainer = _cookies;
            clientHandler.UseDefaultCredentials = false;
            _http = new HttpClient(clientHandler, disposeHandler: true);
            _writeCookieHeader = false;
        }
        else
        {
            _http = new HttpClient(handler, disposeHandler: true);
            _writeCookieHeader = true;
        }

        _http.Timeout = TimeSpan.FromSeconds(15);
        _ownsClient = true;
    }

    internal HttpJemsAuthClient(HttpClient http)
    {
        _http = http;
        _cookies = new CookieContainer();
        _ownsClient = false;
        _writeCookieHeader = true;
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
        SetUserTokenCookie(uri, userToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        if (_writeCookieHeader)
        {
            request.Headers.TryAddWithoutValidation("Cookie", FormatUserTokenCookie(userToken));
        }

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
        ClearUserTokenCookie(requestUri);
        _cookies.Add(CreateUserTokenCookie(requestUri, signInBody));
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
    /// (stp012-stg.jemsms.corp.jabil.org for the cell getWipUrl). Value is the Sign In body,
    /// Uri.EscapeDataString-encoded so CookieContainer accepts commas, semicolons, and quotes.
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
    /// Strip CR/LF then EscapeDataString so Cookie.Value is legal. Do not log the input.
    /// </summary>
    internal static string ToCookieValue(string signInBody)
    {
        ArgumentNullException.ThrowIfNull(signInBody);
        var trimmed = signInBody.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
        return Uri.EscapeDataString(trimmed);
    }

    internal static string FormatUserTokenCookie(string signInBody) =>
        UserTokenCookieName + "=" + ToCookieValue(signInBody);

    private static Uri CookieUri(Uri requestUri) =>
        new(requestUri.GetLeftPart(UriPartial.Authority) + "/");

    private static HttpMessageHandler CreateProductionHandler(CookieContainer cookies) =>
        new HttpClientHandler
        {
            UseCookies = true,
            CookieContainer = cookies,
            UseDefaultCredentials = false,
        };

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
