using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using UrHmi.Domain.Process;

namespace UrHmi.Tools.Jems;

/// <summary>
/// Sign In: GET + HTTP Basic Auth, no UserToken cookie.
/// Get info: GET with Cookie UserToken=&lt;parsed field from Sign In body&gt;.
/// Start Wip: POST with the same UserToken cookie and JSON body. No Basic Auth.
/// Auto Assemble Wip: POST with the same UserToken cookie and no request body. No Basic Auth.
/// Complete Wip: POST with the same UserToken cookie and JSON body
/// (wipId, isSingleWipMode, Screw_N_Torque/Angle measurements). No Basic Auth.
/// UseCookies is false so HttpClient does not strip that header. CookieContainer.Add is not used.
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
        var cookieValue = ParseUserTokenValue(userToken);
        if (string.IsNullOrEmpty(cookieValue))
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

    public async Task<JemsHttpResult> StartWipAsync(
        string startWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        var cookieValue = ParseUserTokenValue(userToken);
        if (string.IsNullOrEmpty(cookieValue))
        {
            throw new InvalidOperationException(JemsViewModel.MissingUserTokenMessage);
        }

        var url = JemsConfiguration.WithWipId(startWipUrl, wipId);
        var uri = new Uri(url, new UriCreationOptions
        {
            DangerousDisablePathAndQueryCanonicalization = true,
        });
        ClearUserTokenCookie(uri);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation("Cookie", FormatUserTokenCookie(userToken));
        request.Content = new StringContent(
            JemsConfiguration.BuildStartWipBody(wipId),
            Encoding.UTF8,
            "application/json");

        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<JemsHttpResult> AutoAssembleWipAsync(
        string autoAssembleWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        var cookieValue = ParseUserTokenValue(userToken);
        if (string.IsNullOrEmpty(cookieValue))
        {
            throw new InvalidOperationException(JemsViewModel.MissingUserTokenMessage);
        }

        var url = JemsConfiguration.WithWipId(autoAssembleWipUrl, wipId);
        var uri = new Uri(url, new UriCreationOptions
        {
            DangerousDisablePathAndQueryCanonicalization = true,
        });
        ClearUserTokenCookie(uri);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation("Cookie", FormatUserTokenCookie(userToken));

        return await SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<JemsHttpResult> CompleteWipAsync(
        string completeWipUrl,
        string wipId,
        string userToken,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        var cookieValue = ParseUserTokenValue(userToken);
        if (string.IsNullOrEmpty(cookieValue))
        {
            throw new InvalidOperationException(JemsViewModel.MissingUserTokenMessage);
        }

        var url = JemsConfiguration.WithWipId(completeWipUrl, wipId);
        var uri = new Uri(url, new UriCreationOptions
        {
            DangerousDisablePathAndQueryCanonicalization = true,
        });
        ClearUserTokenCookie(uri);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Headers.Remove("Authorization");
        request.Headers.Remove("Cookie");
        request.Headers.TryAddWithoutValidation("Cookie", FormatUserTokenCookie(userToken));
        request.Content = new StringContent(
            JemsConfiguration.BuildCompleteWipBody(wipId, screws, limits),
            Encoding.UTF8,
            "application/json");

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
    /// (stp012-stg.jemsms.corp.jabil.org for the cell getWipUrl). Value is the UserToken field
    /// from the Sign In body, not the whole form string. Do not CookieContainer.Add this cookie.
    /// </summary>
    internal static Cookie CreateUserTokenCookie(Uri requestUri, string signInBody)
    {
        ArgumentNullException.ThrowIfNull(requestUri);
        return new Cookie(
            UserTokenCookieName,
            ParseUserTokenValue(signInBody),
            UserTokenCookiePath,
            requestUri.Host);
    }

    /// <summary>
    /// Strip CR/LF. Do not EscapeDataString. Do not log the input.
    /// </summary>
    internal static string ToCookieValue(string signInBody)
    {
        ArgumentNullException.ThrowIfNull(signInBody);
        return signInBody.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>
    /// Cookie request header: UserToken=&lt;parsed value&gt;, unquoted. Do not wrap UserToken= in the value.
    /// </summary>
    internal static string FormatUserTokenCookie(string signInBody) =>
        UserTokenCookieName + "=" + ParseUserTokenValue(signInBody);

    /// <summary>
    /// Sign In Answer may be a form/Set-Cookie/JSON envelope <c>UserToken=...</c>.
    /// The cookie value is that field only (Postman Name=UserToken, Value starts at the token).
    /// </summary>
    internal static string ParseUserTokenValue(string signInBody)
    {
        ArgumentNullException.ThrowIfNull(signInBody);
        var text = ToCookieValue(signInBody).Trim();
        if (text.Length == 0)
        {
            return text;
        }

        if (TryReadJsonUserToken(text, out var fromJson))
        {
            return StripEnvelopePrefix(fromJson);
        }

        var field = ExtractUserTokenField(text);
        return StripCookieAttributes(StripEnvelopePrefix(StripSurroundingQuotes(field)));
    }

    private static bool TryReadJsonUserToken(string text, out string value)
    {
        value = string.Empty;
        if (text.Length == 0 || text[0] != '{')
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            foreach (var name in new[] { UserTokenCookieName, "userToken", "usertoken" })
            {
                if (document.RootElement.TryGetProperty(name, out var property)
                    && property.ValueKind == JsonValueKind.String)
                {
                    var raw = property.GetString() ?? string.Empty;
                    if (raw.Length > 0)
                    {
                        value = raw;
                        return true;
                    }
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private static string ExtractUserTokenField(string text)
    {
        var marker = UserTokenCookieName + "=";
        var index = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return text;
        }

        var rest = text[(index + marker.Length)..];
        var nextField = IndexOfNextFormField(rest);
        return nextField >= 0 ? rest[..nextField] : rest;
    }

    private static int IndexOfNextFormField(string rest)
    {
        for (var i = 0; i < rest.Length; i++)
        {
            if (rest[i] != '&')
            {
                continue;
            }

            var equals = rest.IndexOf('=', i + 1);
            if (equals <= i + 1)
            {
                continue;
            }

            var key = rest[(i + 1)..equals];
            if (key.Length > 0 && key.All(char.IsLetterOrDigit))
            {
                return i;
            }
        }

        return -1;
    }

    private static string StripCookieAttributes(string value)
    {
        ReadOnlySpan<string> attributes =
        [
            "; Path=",
            "; Domain=",
            "; Expires=",
            "; Max-Age=",
            "; SameSite=",
            "; Secure",
            "; HttpOnly",
            "; Partitioned",
        ];
        var cut = value.Length;
        foreach (var attribute in attributes)
        {
            var index = value.IndexOf(attribute, StringComparison.OrdinalIgnoreCase);
            if (index >= 0 && index < cut)
            {
                cut = index;
            }
        }

        return value[..cut].Trim();
    }

    private static string StripEnvelopePrefix(string value)
    {
        var marker = UserTokenCookieName + "=";
        while (value.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
        {
            value = value[marker.Length..];
        }

        return value;
    }

    private static string StripSurroundingQuotes(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1];
        }

        return value;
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
