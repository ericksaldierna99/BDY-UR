using System.Net;
using System.Net.Http.Headers;
using System.Text;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class HttpJemsAuthClientTests
{
    private const string SignInBody = """{"token":"session-from-signin"}""";

    [Fact]
    public async Task Get_uses_basic_auth_and_returns_the_response_body()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true}""", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        var result = await client.SignInAsync(
            "cell-user",
            "cell-pass",
            JemsConfiguration.DefaultSignInUrl);

        Assert.Equal(200, result.StatusCode);
        Assert.True(result.Succeeded);
        Assert.Equal("""{"ok":true}""", result.Body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Get, seen!.Method);
        Assert.Equal(JemsConfiguration.DefaultSignInUrl, seen.RequestUri?.ToString());
        Assert.Equal(new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("cell-user:cell-pass"))), seen.Headers.Authorization);
        Assert.False(seen.Headers.Contains("Cookie"));
    }

    [Fact]
    public async Task Non_success_still_returns_the_response_body()
    {
        var handler = new CallbackHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent("""{"error":"denied"}""", Encoding.UTF8, "application/json")
            }));

        using var client = new HttpJemsAuthClient(handler);
        var result = await client.SignInAsync("u", "p", "https://jems.example.test/api/user/signin");

        Assert.Equal(401, result.StatusCode);
        Assert.False(result.Succeeded);
        Assert.Equal("""{"error":"denied"}""", result.Body);
    }

    [Fact]
    public async Task GetWip_sends_usertoken_cookie_and_no_basic_auth()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"wip":1}""", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        var result = await client.GetWipInformationAsync(
            JemsConfiguration.DefaultGetWipUrl,
            "SN-100",
            SignInBody);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("""{"wip":1}""", result.Body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Get, seen!.Method);
        Assert.Null(seen.Headers.Authorization);
        Assert.Equal("UserToken=" + SignInBody, CookieHeader(seen));
        Assert.StartsWith("UserToken=", CookieHeader(seen), StringComparison.Ordinal);
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=SN-100",
            RequestUrl(seen));
    }

    [Fact]
    public async Task GetWip_replaces_existing_serial_and_url_encodes_testsn()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        const string url =
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=OLD";

        await client.GetWipInformationAsync(url, "SN 1/2", SignInBody);

        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=SN%201%2F2",
            RequestUrl(seen!));
        Assert.Null(seen!.Headers.Authorization);
        Assert.Equal("UserToken=" + SignInBody, CookieHeader(seen));
    }

    [Fact]
    public async Task GetWip_uses_current_sn_exactly_including_hyphens()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        await client.GetWipInformationAsync(
            JemsConfiguration.DefaultGetWipUrl,
            "S40726-07A02121C-AA",
            SignInBody);

        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=S40726-07A02121C-AA",
            RequestUrl(seen!));
        Assert.Null(seen!.Headers.Authorization);
        Assert.Equal("UserToken=" + SignInBody, CookieHeader(seen));
    }

    [Fact]
    public async Task GetWip_keeps_sitename_from_json_url()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        const string url =
            "https://example.test/api/Wips/GetWipInformationBySerialNumber?SiteName=Custom%20Site&SerialNumber=";

        await client.GetWipInformationAsync(url, "ABC", SignInBody);

        Assert.Equal(
            "https://example.test/api/Wips/GetWipInformationBySerialNumber?SiteName=Custom%20Site&SerialNumber=ABC",
            RequestUrl(seen!));
    }

    [Fact]
    public async Task GetWip_throws_when_usertoken_is_empty()
    {
        var sent = false;
        var handler = new CallbackHandler((_, _) =>
        {
            sent = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", string.Empty));

        Assert.Equal(JemsViewModel.MissingUserTokenMessage, ex.Message);
        Assert.False(sent);
    }

    [Fact]
    public void ToCookieValue_strips_crlf_and_keeps_the_signin_body()
    {
        Assert.Equal("""{"token":"session-from-signin"}""", HttpJemsAuthClient.ToCookieValue(SignInBody + "\r\n"));
        Assert.Equal("UserToken=" + SignInBody, HttpJemsAuthClient.FormatUserTokenCookie(SignInBody));
        Assert.StartsWith("UserToken=", HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), StringComparison.Ordinal);
    }

    [Fact]
    public void Production_handler_does_not_strip_the_usertoken_cookie_header()
    {
        var handler = new HttpClientHandler { UseCookies = true };
        using var client = new HttpJemsAuthClient(handler);
        Assert.False(handler.UseCookies);
    }

    private static string? CookieHeader(HttpRequestMessage request) =>
        request.Headers.TryGetValues("Cookie", out var values) ? string.Join("; ", values) : null;

    private static string? RequestUrl(HttpRequestMessage request) =>
        request.RequestUri?.OriginalString ?? request.RequestUri?.AbsoluteUri;

    private sealed class CallbackHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;

        public CallbackHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
            _send = send;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _send(request, cancellationToken);
    }
}
