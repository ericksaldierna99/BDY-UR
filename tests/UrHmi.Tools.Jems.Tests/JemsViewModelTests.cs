using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsViewModelTests
{
    [Fact]
    public async Task Sign_in_fills_the_login_token_from_the_auth_stub()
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
                new JemsConfiguration("cell-user", "local-only"),
                auth,
                directory);

            await sut.SignInCommand.ExecuteAsync(null);

            Assert.Equal("recorded-token", sut.LoginToken);
            Assert.Equal("cell-user", auth.LastUser);
            Assert.Equal("local-only", auth.LastPassword);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Editing_user_and_password_writes_plugin_json()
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
            Assert.Equal(string.Empty, sut.LoginToken);
            var json = File.ReadAllText(JemsConfigStore.ResolvePath(directory));
            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

internal sealed class RecordingAuthClient : IJemsAuthClient
{
    public string? LastUser { get; private set; }

    public string? LastPassword { get; private set; }

    public Task<string> SignInAsync(string user, string password, CancellationToken cancellationToken = default)
    {
        LastUser = user;
        LastPassword = password;
        return Task.FromResult("recorded-token");
    }
}
