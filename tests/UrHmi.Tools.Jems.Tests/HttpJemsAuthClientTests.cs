using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using UrHmi.Domain.Process;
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
    public async Task StartWip_posts_json_cookie_and_no_basic_auth()
    {
        HttpRequestMessage? seen = null;
        string? body = null;
        string? mediaType = null;
        var handler = new CallbackHandler(async (request, _) =>
        {
            seen = request;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"started":true}""", Encoding.UTF8, "application/json")
            };
        });

        using var client = new HttpJemsAuthClient(handler);
        var result = await client.StartWipAsync(
            JemsConfiguration.DefaultStartWipUrl,
            "7249423",
            SignInBody);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("""{"started":true}""", result.Body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Post, seen!.Method);
        Assert.Null(seen.Headers.Authorization);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/start",
            RequestUrl(seen));
        Assert.Equal("""{"wipId":7249423,"resourceName":"screw"}""", body);
        Assert.Equal("application/json", mediaType);
    }

    [Fact]
    public async Task StartWip_sends_string_wipid_when_not_digits()
    {
        HttpRequestMessage? seen = null;
        string? body = null;
        var handler = new CallbackHandler(async (request, _) =>
        {
            seen = request;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
        });

        using var client = new HttpJemsAuthClient(handler);
        await client.StartWipAsync(
            "https://jems.example.test/api/Wips/{WipId}/start",
            "WIP-77",
            SignInBody);

        Assert.Equal("https://jems.example.test/api/Wips/WIP-77/start", RequestUrl(seen!));
        Assert.Equal("""{"wipId":"WIP-77","resourceName":"screw"}""", body);
        Assert.Null(seen!.Headers.Authorization);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
    }

    [Fact]
    public async Task AutoAssembleWip_posts_cookie_and_no_body()
    {
        HttpRequestMessage? seen = null;
        var handler = new CallbackHandler((request, _) =>
        {
            seen = request;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"assembled":true}""", Encoding.UTF8, "application/json")
            });
        });

        using var client = new HttpJemsAuthClient(handler);
        var result = await client.AutoAssembleWipAsync(
            JemsConfiguration.DefaultAutoAssembleWipUrl,
            "7249423",
            SignInBody);

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("""{"assembled":true}""", result.Body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Post, seen!.Method);
        Assert.Null(seen.Headers.Authorization);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/autoAssemble",
            RequestUrl(seen));
        Assert.Null(seen.Content);
    }

    [Fact]
    public async Task CompleteWip_posts_json_cookie_and_no_basic_auth()
    {
        HttpRequestMessage? seen = null;
        string? body = null;
        string? mediaType = null;
        var handler = new CallbackHandler(async (request, _) =>
        {
            seen = request;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            mediaType = request.Content?.Headers.ContentType?.MediaType;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"completed":true}""", Encoding.UTF8, "application/json")
            };
        });

        using var client = new HttpJemsAuthClient(handler);
        var screws = new (double TorqueNm, double AngleDeg)[17];
        screws[0] = (1.82, 720);
        var result = await client.CompleteWipAsync(
            JemsConfiguration.DefaultCompleteWipUrl,
            "7249423",
            SignInBody,
            screws,
            ScrewLimits.CreateDefault());

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("""{"completed":true}""", result.Body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Post, seen!.Method);
        Assert.Null(seen.Headers.Authorization);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
        Assert.Equal(
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/7249423/complete",
            RequestUrl(seen));
        using (var document = JsonDocument.Parse(body!))
        {
            Assert.Equal(7249423, document.RootElement.GetProperty("wipId").GetInt64());
            Assert.True(document.RootElement.GetProperty("isSingleWipMode").GetBoolean());
            var measurements = document.RootElement.GetProperty("measurements");
            Assert.Equal(34, measurements.GetArrayLength());
            Assert.Equal("Screw_1_Torque", measurements[0].GetProperty("measurementLabel").GetString());
            Assert.Equal("1.82", measurements[0].GetProperty("measurementData").GetString());
            Assert.Equal("Screw_1_Angle", measurements[1].GetProperty("measurementLabel").GetString());
            Assert.Equal("720", measurements[1].GetProperty("measurementData").GetString());
        }

        Assert.DoesNotContain("resourceName", body!, StringComparison.Ordinal);
        Assert.DoesNotContain("depth", body!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("application/json", mediaType);
    }

    [Fact]
    public async Task CompleteWip_sends_string_wipid_when_not_digits()
    {
        HttpRequestMessage? seen = null;
        string? body = null;
        var handler = new CallbackHandler(async (request, _) =>
        {
            seen = request;
            body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json")
            };
        });

        using var client = new HttpJemsAuthClient(handler);
        await client.CompleteWipAsync(
            "https://jems.example.test/api/Wips/{WipId}/complete",
            "WIP-77",
            SignInBody);

        Assert.Equal("https://jems.example.test/api/Wips/WIP-77/complete", RequestUrl(seen!));
        using (var document = JsonDocument.Parse(body!))
        {
            Assert.Equal("WIP-77", document.RootElement.GetProperty("wipId").GetString());
            Assert.True(document.RootElement.GetProperty("isSingleWipMode").GetBoolean());
        }
        Assert.Null(seen!.Headers.Authorization);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(SignInBody), CookieHeader(seen));
    }

    [Fact]
    public async Task CompleteWip_throws_when_usertoken_is_empty()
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
            () => client.CompleteWipAsync(JemsConfiguration.DefaultCompleteWipUrl, "1", string.Empty));

        Assert.Equal(JemsViewModel.MissingUserTokenMessage, ex.Message);
        Assert.False(sent);
    }

    [Fact]
    public async Task AutoAssembleWip_throws_when_usertoken_is_empty()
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
            () => client.AutoAssembleWipAsync(JemsConfiguration.DefaultAutoAssembleWipUrl, "1", string.Empty));

        Assert.Equal(JemsViewModel.MissingUserTokenMessage, ex.Message);
        Assert.False(sent);
    }

    [Fact]
    public async Task StartWip_throws_when_usertoken_is_empty()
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
            () => client.StartWipAsync(JemsConfiguration.DefaultStartWipUrl, "1", string.Empty));

        Assert.Equal(JemsViewModel.MissingUserTokenMessage, ex.Message);
        Assert.False(sent);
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
    public void ToCookieValue_keeps_comma_semicolon_and_strips_crlf()
    {
        const string raw = "abc,def;ghi=jkl%3D";
        const string host = "stp012-stg.jemsms.corp.jabil.org";
        Assert.Throws<CookieException>(() =>
            new CookieContainer().Add(new Cookie("UserToken", raw, "/", host)));

        var value = HttpJemsAuthClient.ToCookieValue(raw + "\r\n");
        Assert.Equal(raw, value);
        Assert.Contains(",", value, StringComparison.Ordinal);
        Assert.Contains(";", value, StringComparison.Ordinal);
        Assert.DoesNotContain("%2C", value, StringComparison.Ordinal);
        Assert.DoesNotContain("%3B", value, StringComparison.Ordinal);

        var header = HttpJemsAuthClient.FormatUserTokenCookie(raw);
        Assert.Equal("UserToken=" + raw, header);
        Assert.DoesNotContain("\"", header, StringComparison.Ordinal);
        Assert.DoesNotContain(Uri.EscapeDataString(raw), header, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetWip_sends_raw_comma_semicolon_on_cookie_header()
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
        var thrown = await Record.ExceptionAsync(
            () => client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", raw));

        Assert.Null(thrown);
        var header = CookieHeader(seen!);
        Assert.Equal("UserToken=" + raw, header);
        Assert.DoesNotContain("\"", header, StringComparison.Ordinal);
        Assert.Contains(",", header, StringComparison.Ordinal);
        Assert.Contains(";", header, StringComparison.Ordinal);
        Assert.DoesNotContain("%2C", header, StringComparison.Ordinal);
        Assert.DoesNotContain("%3B", header, StringComparison.Ordinal);
        Assert.Null(seen!.Headers.Authorization);

        var cookie = HttpJemsAuthClient.CreateUserTokenCookie(new Uri(JemsConfiguration.DefaultGetWipUrl), raw);
        Assert.Equal("UserToken", cookie.Name);
        Assert.Equal("/", cookie.Path);
        Assert.Equal("stp012-stg.jemsms.corp.jabil.org", cookie.Domain.TrimStart('.'));
        Assert.Equal(raw, cookie.Value);
    }

    [Fact]
    public void ParseUserTokenValue_reads_form_set_cookie_and_json_without_wrapping_the_name()
    {
        const string raw = "abc,def;ghi=jkl%3D";
        Assert.Equal(raw, HttpJemsAuthClient.ParseUserTokenValue("UserToken=" + raw));
        Assert.Equal(raw, HttpJemsAuthClient.ParseUserTokenValue("UserToken=" + raw + "&Site=X"));
        Assert.Equal(
            "abc,def",
            HttpJemsAuthClient.ParseUserTokenValue(
                "UserToken=abc,def; Path=/; Domain=stp012-stg.jemsms.corp.jabil.org"));
        Assert.Equal(raw, HttpJemsAuthClient.ParseUserTokenValue("""{"UserToken":"abc,def;ghi=jkl%3D"}"""));
        Assert.Equal(raw, HttpJemsAuthClient.ParseUserTokenValue("UserToken=" + "UserToken=" + raw));
        Assert.Equal("UserToken=" + raw, HttpJemsAuthClient.FormatUserTokenCookie("UserToken=" + raw));
        Assert.DoesNotContain(
            "UserToken=UserToken=",
            HttpJemsAuthClient.FormatUserTokenCookie("UserToken=" + raw),
            StringComparison.Ordinal);
        Assert.DoesNotContain("\"", HttpJemsAuthClient.FormatUserTokenCookie("UserToken=" + raw), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetWip_sends_parsed_usertoken_field_not_the_form_envelope()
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
        var thrown = await Record.ExceptionAsync(
            () => client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", "UserToken=" + raw));

        Assert.Null(thrown);
        var header = CookieHeader(seen!);
        Assert.Equal("UserToken=" + raw, header);
        Assert.DoesNotContain("UserToken=UserToken=", header, StringComparison.Ordinal);
        Assert.DoesNotContain("\"", header, StringComparison.Ordinal);
        Assert.Null(seen!.Headers.Authorization);
        Assert.Equal(raw, HttpJemsAuthClient.CreateUserTokenCookie(
            new Uri(JemsConfiguration.DefaultGetWipUrl),
            "UserToken=" + raw).Value);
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
    public async Task GetWip_replaces_the_cookie_header_with_the_current_signin_body()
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
        const string first = "signin-body-one";
        const string second = "signin-body-two";
        await client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", first);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(first), CookieHeader(seen!));

        await client.GetWipInformationAsync(JemsConfiguration.DefaultGetWipUrl, "SN", second);
        Assert.Equal(HttpJemsAuthClient.FormatUserTokenCookie(second), CookieHeader(seen!));
        Assert.DoesNotContain(first, CookieHeader(seen!), StringComparison.Ordinal);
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
    public void Production_handler_does_not_let_httpclient_strip_the_cookie_header()
    {
        var handler = new HttpClientHandler { UseCookies = true };
        using var client = new HttpJemsAuthClient(handler);
        Assert.False(handler.UseCookies);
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
