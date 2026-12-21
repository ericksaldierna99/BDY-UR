using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsUserSessionTests
{
    [Fact]
    public async Task Startup_sign_in_uses_jems_json_basic_auth_and_caches_ten_hours()
    {
        var auth = new RecordingAuthClient(new JemsHttpResult(200, """{"UserToken":"cached-token"}"""));
        var clock = new TestClock();
        var prompt = new RecordingPrompt();
        var session = new JemsUserSession(auth, DefaultConfig, prompt, clock);

        await session.SignInAtStartupAsync();
        var first = await session.GetTokenAsync();
        clock.UtcNow += TimeSpan.FromHours(9);
        var second = await session.GetTokenAsync();

        Assert.Equal(1, auth.SignInCalls);
        Assert.Equal("cell", auth.LastUser);
        Assert.Equal("pw", auth.LastPassword);
        Assert.Equal(JemsConfiguration.DefaultSignInUrl, auth.LastSignInUrl);
        Assert.Equal("""{"UserToken":"cached-token"}""", first);
        Assert.Equal(first, second);
        Assert.Empty(prompt.Messages);
    }

    [Fact]
    public async Task After_ten_hours_sign_in_runs_again()
    {
        var auth = new RecordingAuthClient(new JemsHttpResult(200, """{"UserToken":"cached-token"}"""));
        var clock = new TestClock();
        var session = new JemsUserSession(auth, DefaultConfig, NullJemsPrompt.Instance, clock);

        await session.GetTokenAsync();
        clock.UtcNow += JemsUserSession.TokenLifetime;
        await session.GetTokenAsync();

        Assert.Equal(2, auth.SignInCalls);
        Assert.Equal(TimeSpan.FromHours(10), JemsUserSession.TokenLifetime);
    }

    [Fact]
    public async Task Startup_failure_shows_messagebox_prompt()
    {
        var auth = new RecordingAuthClient(new JemsHttpResult(401, "nope"));
        var prompt = new RecordingPrompt();
        var session = new JemsUserSession(auth, DefaultConfig, prompt);

        var token = await session.SignInAtStartupAsync();

        Assert.Equal(string.Empty, token);
        Assert.Equal("JEMS Sign In failed. HTTP 401.", Assert.Single(prompt.Messages));
        Assert.DoesNotContain("pw", prompt.Messages[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Later_refresh_failure_does_not_popup()
    {
        var auth = new RecordingAuthClient(new JemsHttpResult(401, "nope"));
        var prompt = new RecordingPrompt();
        var session = new JemsUserSession(auth, DefaultConfig, prompt);

        var token = await session.GetTokenAsync();

        Assert.Equal(string.Empty, token);
        Assert.Empty(prompt.Messages);
    }

    [Fact]
    public async Task Get_info_reuses_cached_token_without_signing_in_again()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, """{"UserToken":"cached-token"}"""),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var session = new JemsUserSession(auth, DefaultConfig);
        await session.SignInAtStartupAsync();
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            using var sut = new JemsViewModel(
                new FakeHost(),
                DefaultConfig(),
                auth,
                configDirectory: null,
                prompt: null,
                session: session);

            sut.TestSn = "SN-1";
            await sut.GetInfoCommand.ExecuteAsync(null);

            Assert.Equal(1, auth.SignInCalls);
            Assert.Equal(1, auth.GetWipCalls);
            Assert.Equal("""{"UserToken":"cached-token"}""", auth.LastUserToken);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private static JemsConfiguration DefaultConfig() =>
        JemsConfiguration.CreateDefault() with { User = "cell", Password = "pw" };

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
