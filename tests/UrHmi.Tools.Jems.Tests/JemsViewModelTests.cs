using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsViewModelTests
{
    [Fact]
    public async Task Log_in_puts_the_response_body_in_answer()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient();
            using var sut = new JemsViewModel(
                new FakeHost(),
                new JemsConfiguration("cell-user", "local-only", JemsConfiguration.DefaultSignInUrl),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);

            Assert.Equal("recorded-body", sut.Answer);
            Assert.Equal("cell-user", auth.LastUser);
            Assert.Equal("local-only", auth.LastPassword);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, auth.LastSignInUrl);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Editing_user_and_password_writes_plugin_json_without_wiping_the_url()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                NullJemsAuthClient.Instance,
                directory);

            sut.User = "edited-user";
            sut.Password = "edited-password";

            var loaded = JemsConfigStore.LoadOrCreate(directory);
            Assert.Equal("edited-user", loaded.User);
            Assert.Equal("edited-password", loaded.Password);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
            Assert.Equal(string.Empty, sut.Answer);
            var json = File.ReadAllText(JemsConfigStore.ResolvePath(directory));
            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Log_in_reads_an_edited_sign_in_url_from_json()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient();
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            JemsConfigStore.Save(
                new JemsConfiguration(string.Empty, string.Empty, "https://jems.example.test/api/user/signin"),
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            Assert.Equal("https://jems.example.test/api/user/signin", auth.LastSignInUrl);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }
}

internal sealed class RecordingAuthClient : IJemsAuthClient
{
    public string? LastUser { get; private set; }

    public string? LastPassword { get; private set; }

    public string? LastSignInUrl { get; private set; }

    public Task<string> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default)
    {
        LastUser = user;
        LastPassword = password;
        LastSignInUrl = signInUrl;
        return Task.FromResult("recorded-body");
    }
}
