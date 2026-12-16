using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class StubJemsAuthClientTests
{
    [Fact]
    public async Task Stub_returns_a_local_token_without_a_base_url()
    {
        var client = new StubJemsAuthClient();

        var token = await client.SignInAsync("anyone", "unused");

        Assert.Equal(StubJemsAuthClient.Token, token);
        Assert.DoesNotContain("http", token, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(":", token, StringComparison.Ordinal);
    }
}
