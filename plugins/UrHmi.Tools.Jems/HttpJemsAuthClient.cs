using System.Net.Http.Headers;
using System.Text;

namespace UrHmi.Tools.Jems;

/// <summary>
/// Sign In: GET + HTTP Basic Auth, no UserToken cookie.
/// Other JEMS APIs: GET with Cookie UserToken=&lt;Sign In response body&gt;, no Basic Auth.
/// TLS uses the default validator. Tests inject <see cref="HttpMessageHandler"/>; production does not skip certificates.
/// </summary>
public sealed class HttpJemsAuthClient : IJemsAuthClient, IDisposable
{
    internal const string UserTokenCookieName = "UserToken";

    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    public HttpJemsAuthClient(HttpMessageHandler? handler = null)
    {
        _http = handler is null
            ? new HttpClient(CreateProductionHandler(), disposeHandler: true)
            : new HttpClient(DisableCookieContainer(handler), disposeHandler: true);
        _http.Timeout = TimeSpan.FromSeconds(15);
        _ownsClient = true;
    }

    internal HttpJemsAuthClient(HttpClient http)
    {
        _http = http;
        _ownsClient = false;
    }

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

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        var raw = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", raw);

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
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation(
            "Cookie",
            UserTokenCookieName + "=" + ToCookieValue(userToken));

        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JemsHttpResult> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return new JemsHttpResult((int)response.StatusCode, body);
    }

    /// <summary>
    /// Cookie header cannot carry CR/LF. The Sign In body is otherwise used as-is (not logged).
    /// Cookie name is exactly UserToken — the API rejects other names.
    /// </summary>
    internal static string ToCookieValue(string signInBody)
    {
        ArgumentNullException.ThrowIfNull(signInBody);
        return signInBody.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
    }

    internal static string FormatUserTokenCookie(string signInBody) =>
        UserTokenCookieName + "=" + ToCookieValue(signInBody);

    /// <summary>
    /// Default HttpClient uses a cookie container and strips a manual Cookie header.
    /// Get info must send Cookie: UserToken=&lt;body&gt;, so cookie handling is off.
    /// </summary>
    private static HttpMessageHandler CreateProductionHandler()
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false,
            UseDefaultCredentials = false,
        };
        return handler;
    }

    private static HttpMessageHandler DisableCookieContainer(HttpMessageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (handler is HttpClientHandler clientHandler)
        {
            clientHandler.UseCookies = false;
        }

        return handler;
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
