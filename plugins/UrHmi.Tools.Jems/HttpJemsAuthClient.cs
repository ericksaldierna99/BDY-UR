using System.Net.Http.Headers;
using System.Text;

namespace UrHmi.Tools.Jems;

/// <summary>
/// GET sign-in with HTTP Basic Auth. TLS uses the default validator.
/// Tests inject <see cref="HttpMessageHandler"/>; production does not skip certificates.
/// </summary>
public sealed class HttpJemsAuthClient : IJemsAuthClient, IDisposable
{
    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    public HttpJemsAuthClient(HttpMessageHandler? handler = null)
    {
        _http = handler is null
            ? new HttpClient()
            : new HttpClient(handler, disposeHandler: true);
        _http.Timeout = TimeSpan.FromSeconds(15);
        _ownsClient = true;
    }

    internal HttpJemsAuthClient(HttpClient http)
    {
        _http = http;
        _ownsClient = false;
    }

    public async Task<string> SignInAsync(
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

        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
