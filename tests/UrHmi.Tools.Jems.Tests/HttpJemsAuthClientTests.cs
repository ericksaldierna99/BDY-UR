using System.Net;
using System.Net.Http.Headers;
using System.Text;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class HttpJemsAuthClientTests
{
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
        var body = await client.SignInAsync(
            "cell-user",
            "cell-pass",
            JemsConfiguration.DefaultSignInUrl);

        Assert.Equal("""{"ok":true}""", body);
        Assert.NotNull(seen);
        Assert.Equal(HttpMethod.Get, seen!.Method);
        Assert.Equal(JemsConfiguration.DefaultSignInUrl, seen.RequestUri?.ToString());
        Assert.Equal(new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("cell-user:cell-pass"))), seen.Headers.Authorization);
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
        var body = await client.SignInAsync("u", "p", "https://jems.example.test/api/user/signin");

        Assert.Equal("""{"error":"denied"}""", body);
    }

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
