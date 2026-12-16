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
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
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
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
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
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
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
    public void ToCookieValue_encodes_comma_semicolon_and_strips_crlf()
    {
        const string raw = "abc,def;ghi=jkl%3D";
        const string host = "stp012-stg.jemsms.corp.jabil.org";
        var rejected = new CookieContainer();
        Assert.Throws<CookieException>(() =>
            rejected.Add(new Cookie("UserToken", raw, "/", host)));
        var encoded = HttpJemsAuthClient.ToCookieValue(raw + "\r\n");
        Assert.Equal(Uri.EscapeDataString(raw), encoded);
        Assert.DoesNotContain(",", encoded, StringComparison.Ordinal);
        Assert.DoesNotContain(";", encoded, StringComparison.Ordinal);
        var accepted = new CookieContainer();
        accepted.Add(new Cookie("UserToken", encoded, "/", host));
        var stored = Assert.Single(accepted.GetCookies(new Uri("https://" + host + "/")).Cast<Cookie>());
        Assert.Equal(encoded, stored.Value);
        Assert.StartsWith("UserToken=", HttpJemsAuthClient.FormatUserTokenCookie(raw), StringComparison.Ordinal);
        Assert.Equal("UserToken=" + encoded, HttpJemsAuthClient.FormatUserTokenCookie(raw));
    }

    [Fact]
    public async Task GetWip_accepts_signin_body_with_comma_and_semicolon()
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
        const string raw = "abc,def;ghi=jkl%3D";
        await client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", raw);

        var cookie = HttpJemsAuthClient.CreateUserTokenCookie(new Uri(JemsConfiguration.DefaultGetWipUrl), raw);
        Assert.Equal("UserToken", cookie.Name);
        Assert.Equal("/", cookie.Path);
        Assert.Equal("stp012-stg.jemsms.corp.jabil.org", cookie.Domain.TrimStart('.'));
        Assert.Equal(Uri.EscapeDataString(raw), cookie.Value);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(raw), CookieHeader(seen!));
        Assert.Null(seen!.Headers.Authorization);
        var stored = Assert.Single(
            client.Cookies.GetCookies(new Uri("https://stp012-stg.jemsms.corp.jabil.org/")).Cast<Cookie>(),
            c => !c.Expired);
        Assert.Equal("UserToken", stored.Name);
        Assert.Equal(Uri.EscapeDataString(raw), stored.Value);
    }

    [Fact]
    public void UserToken_cookie_is_named_usertoken_on_jems_host_and_root_path()
    {
        var uri = new Uri(JemsConfiguration.DefaultGetWipUrl);
        const string body = "signin-response-body-not-a-real-token";
        var cookie = HttpJemsAuthClient.CreateUserTokenCookie(uri, body);

        Assert.Equal("UserToken", cookie.Name);
        Assert.Equal(body, cookie.Value);
        Assert.Equal("/", cookie.Path);
        Assert.Equal("stp012-stg.jemsms.corp.jabil.org", cookie.Domain.TrimStart('.'));
    }

    [Fact]
    public async Task GetWip_stores_usertoken_cookie_for_the_jems_host()
    {
        var handler = new CallbackHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            }));

        using var client = new HttpJemsAuthClient(handler);
        const string first = "signin-body-one";
        const string second = "signin-body-two";
        await client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", first);

        var uri = new Uri("https://stp012-stg.jemsms.corp.jabil.org/");
        var cookie = Assert.Single(client.Cookies.GetCookies(uri).Cast<Cookie>(), c => !c.Expired);
        Assert.Equal("UserToken", cookie.Name);
        Assert.Equal(first, cookie.Value);
        Assert.Equal("/", cookie.Path);
        Assert.Equal("stp012-stg.jemsms.corp.jabil.org", cookie.Domain.TrimStart('.'));

        await client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", second);
        var updated = Assert.Single(client.Cookies.GetCookies(uri).Cast<Cookie>(), c => !c.Expired);
        Assert.Equal("UserToken", updated.Name);
        Assert.Equal(second, updated.Value);
        Assert.DoesNotContain(first, updated.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignIn_does_not_send_or_keep_a_usertoken_cookie()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("signin-body-one", Encoding.UTF8, "text/plain")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        client.SetUserTokenCookie(new Uri(JemsConfiguration.DefaultSignInUrl), "leftover");
        await client.SignInAsync("u", "p", JemsConfiguration.DefaultSignInUrl);

        Assert.False(seen!.Headers.Contains("Cookie"));
        var leftover = client.Cookies.GetCookies(new Uri(JemsConfiguration.DefaultSignInUrl))
            .Cast<Cookie>()
            .Where(c => string.Equals(c.Name, "UserToken", StringComparison.Ordinal) && !c.Expired);
        Assert.Empty(leftover);
    }

    [Fact]
    public void Production_handler_uses_cookie_container()
    {
        var handler = new HttpClientHandler { UseCookies = false };
        using var client = new HttpJemsAuthClient(handler);
        Assert.True(handler.UseCookies);
        Assert.Same(client.Cookies, handler.CookieContainer);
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
