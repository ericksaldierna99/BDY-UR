using System.Net;
using System.Text.Json;
using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;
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
            Assert.Equal("recorded-body", sut.UserToken);
            Assert.Equal("cell-user", auth.LastUser);
            Assert.Equal("local-only", auth.LastPassword);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, auth.LastSignInUrl);
            Assert.False(File.Exists(JemsConfigStore.ResolvePath(directory)));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void View_model_does_not_write_user_or_password_back_to_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = JemsConfigStore.ResolvePath(directory);
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                NullJemsAuthClient.Instance,
                directory);

            sut.User = "edited-user";
            sut.Password = "edited-password";
            sut.TestSn = "SN-99";

            Assert.False(File.Exists(path));
            Assert.Equal(string.Empty, sut.UserToken);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Log_in_reloads_user_password_and_url_from_json()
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
                new JemsConfiguration(
                    "json-user",
                    "json-password",
                    "https://jems.example.test/api/user/signin",
                    "https://jems.example.test/wip?SiteName=X&SerialNumber="),
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            Assert.Equal("json-user", sut.User);
            Assert.Equal("json-password", sut.Password);
            Assert.Equal("json-user", auth.LastUser);
            Assert.Equal("json-password", auth.LastPassword);
            Assert.Equal("https://jems.example.test/api/user/signin", auth.LastSignInUrl);
            Assert.Equal("https://jems.example.test/wip?SiteName=X&SerialNumber=", sut.GetWipUrl);
            Assert.DoesNotContain("recorded-body", File.ReadAllText(JemsConfigStore.ResolvePath(directory)), StringComparison.Ordinal);
            Assert.DoesNotContain("UserToken", File.ReadAllText(JemsConfigStore.ResolvePath(directory)), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Log_in_does_not_keep_usertoken_when_signin_fails()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(new JemsHttpResult(401, """{"error":"nope"}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);

            Assert.Equal("""{"error":"nope"}""", sut.Answer);
            Assert.Equal(string.Empty, sut.UserToken);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_shows_message_when_usertoken_is_empty()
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

            sut.TestSn = "SN-1";
            await sut.GetInfoCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingUserTokenMessage, sut.GetInfoAnswer);
            Assert.Equal(string.Empty, sut.WipId);
            Assert.Equal(0, auth.GetWipCalls);
            Assert.True(sut.GetInfoCommand.CanExecute(null));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_overwrites_wipid_from_nested_json_and_clears_when_missing()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var withId = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"unit":{"WipId":"WIP-77","InQueueRouteStepName":"SCREW ASSY 10"}}"""));
            using (var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                withId,
                directory))
            {
                await sut.LogInCommand.ExecuteAsync(null);
                await sut.RunGetInfoAsync("SN");
                Assert.Equal("WIP-77", sut.WipId);
            }

            var numeric = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"WipId":9001}"""));
            using (var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                numeric,
                directory))
            {
                await sut.LogInCommand.ExecuteAsync(null);
                await sut.RunGetInfoAsync("SN");
                Assert.Equal("9001", sut.WipId);
            }

            var missing = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
            using (var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                missing,
                directory))
            {
                sut.WipId = "stale";
                await sut.LogInCommand.ExecuteAsync(null);
                await sut.RunGetInfoAsync("SN");
                Assert.Equal(string.Empty, sut.WipId);
            }

            var failed = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(500, """{"WipId":"should-not-keep"}"""));
            using (var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                failed,
                directory))
            {
                sut.WipId = "stale";
                await sut.LogInCommand.ExecuteAsync(null);
                await sut.RunGetInfoAsync("SN");
                Assert.Equal(string.Empty, sut.WipId);
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_sends_usertoken_not_basic_auth()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"wip":true}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                new JemsConfiguration(
                    "alice",
                    "from-json",
                    "https://jems.example.test/signin",
                    "https://jems.example.test/wip?SiteName=X&SerialNumber="),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.TestSn = "SN-99";
            await sut.GetInfoCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.PrettyPrintGetInfoBody("""{"wip":true}"""), sut.GetInfoAnswer);
            Assert.Equal(1, auth.GetWipCalls);
            Assert.Equal("https://jems.example.test/wip?SiteName=X&SerialNumber=", auth.LastGetWipUrl);
            Assert.Equal("SN-99", auth.LastSerialNumber);
            Assert.Equal("token-body", auth.LastUserToken);
            Assert.Null(auth.LastGetWipUser);
            Assert.Null(auth.LastGetWipPassword);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_uses_getwipurl_from_json_not_ui()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "tok"),
                getWip: new JemsHttpResult(200, "ok"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            JemsConfigStore.Save(
                new JemsConfiguration(
                    string.Empty,
                    string.Empty,
                    "https://jems.example.test/signin",
                    "https://from-json.test/wip?SerialNumber="),
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            JemsConfigStore.Save(
                new JemsConfiguration(
                    string.Empty,
                    string.Empty,
                    "https://jems.example.test/signin",
                    "https://reloaded.test/wip?SerialNumber="),
                JemsConfigStore.ResolvePath(directory));

            await sut.GetInfoCommand.ExecuteAsync(null);

            Assert.Equal("ok", sut.GetInfoAnswer);
            Assert.Equal("https://reloaded.test/wip?SerialNumber=", auth.LastGetWipUrl);
            Assert.DoesNotContain("testSn", File.ReadAllText(JemsConfigStore.ResolvePath(directory)), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task StartWip_shows_error_when_wipid_is_empty_and_does_not_call()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(signIn: new JemsHttpResult(200, "token-body"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            Assert.True(sut.StartWipCommand.CanExecute(null));
            await sut.StartWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingWipIdMessage, sut.StartWipAnswer);
            Assert.Equal(0, auth.StartWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task StartWip_shows_message_when_usertoken_is_empty()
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

            sut.WipId = "7249423";
            await sut.StartWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingUserTokenMessage, sut.StartWipAnswer);
            Assert.Equal(0, auth.StartWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task StartWip_posts_wipid_cookie_and_pretty_prints()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                startWip: new JemsHttpResult(200, """{"started":true}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.StartWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.PrettyPrintGetInfoBody("""{"started":true}"""), sut.StartWipAnswer);
            Assert.Equal(1, auth.StartWipCalls);
            Assert.Equal(JemsConfiguration.DefaultStartWipUrl, auth.LastStartWipUrl);
            Assert.Equal("7249423", auth.LastStartWipId);
            Assert.Equal("token-body", auth.LastStartWipUserToken);
            Assert.Equal(0, auth.GetWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task StartWip_uses_startwipurl_from_json_not_ui()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "tok"),
                startWip: new JemsHttpResult(200, "ok"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    StartWipUrl = "https://from-json.test/api/Wips/{WipId}/start"
                },
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    StartWipUrl = "https://reloaded.test/api/Wips/{WipId}/start"
                },
                JemsConfigStore.ResolvePath(directory));

            sut.WipId = "42";
            await sut.StartWipCommand.ExecuteAsync(null);

            Assert.Equal("ok", sut.StartWipAnswer);
            Assert.Equal("https://reloaded.test/api/Wips/{WipId}/start", auth.LastStartWipUrl);
            using (var persisted = JsonDocument.Parse(File.ReadAllText(JemsConfigStore.ResolvePath(directory))))
            {
                Assert.False(persisted.RootElement.TryGetProperty("wipId", out _));
                Assert.False(persisted.RootElement.TryGetProperty("WipId", out _));
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task StartWip_error_does_not_dump_the_usertoken_value()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            const string secret = "abc,def;UserToken=not-a-real-token";
            var auth = new CookieThrowingAuthClient(secret);
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.StartWipCommand.ExecuteAsync(null);

            Assert.Contains("The UserToken cookie could not be sent.", sut.StartWipAnswer, StringComparison.Ordinal);
            Assert.Contains("/Wips/7249423/start", sut.StartWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, sut.StartWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain("not-a-real-token", sut.StartWipAnswer, StringComparison.Ordinal);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AutoAssembleWip_shows_error_when_wipid_is_empty_and_does_not_call()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(signIn: new JemsHttpResult(200, "token-body"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            Assert.True(sut.AutoAssembleWipCommand.CanExecute(null));
            await sut.AutoAssembleWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingWipIdMessage, sut.AutoAssembleWipAnswer);
            Assert.Equal(0, auth.AutoAssembleWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AutoAssembleWip_shows_message_when_usertoken_is_empty()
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

            sut.WipId = "7249423";
            await sut.AutoAssembleWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingUserTokenMessage, sut.AutoAssembleWipAnswer);
            Assert.Equal(0, auth.AutoAssembleWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AutoAssembleWip_posts_cookie_no_body_and_pretty_prints()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                autoAssembleWip: new JemsHttpResult(200, """{"assembled":true}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.AutoAssembleWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.PrettyPrintGetInfoBody("""{"assembled":true}"""), sut.AutoAssembleWipAnswer);
            Assert.Equal(1, auth.AutoAssembleWipCalls);
            Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, auth.LastAutoAssembleWipUrl);
            Assert.Equal("7249423", auth.LastAutoAssembleWipId);
            Assert.Equal("token-body", auth.LastAutoAssembleWipUserToken);
            Assert.Equal(0, auth.StartWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AutoAssembleWip_uses_url_from_json_not_ui()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "tok"),
                autoAssembleWip: new JemsHttpResult(200, "ok"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    AutoAssembleWipUrl = "https://from-json.test/api/Wips/{WipId}/autoAssemble"
                },
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    AutoAssembleWipUrl = "https://reloaded.test/api/Wips/{WipId}/autoAssemble"
                },
                JemsConfigStore.ResolvePath(directory));

            sut.WipId = "42";
            await sut.AutoAssembleWipCommand.ExecuteAsync(null);

            Assert.Equal("ok", sut.AutoAssembleWipAnswer);
            Assert.Equal("https://reloaded.test/api/Wips/{WipId}/autoAssemble", auth.LastAutoAssembleWipUrl);
            using (var persisted = JsonDocument.Parse(File.ReadAllText(JemsConfigStore.ResolvePath(directory))))
            {
                Assert.False(persisted.RootElement.TryGetProperty("wipId", out _));
                Assert.False(persisted.RootElement.TryGetProperty("WipId", out _));
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AutoAssembleWip_error_does_not_dump_the_usertoken_value()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            const string secret = "abc,def;UserToken=not-a-real-token";
            var auth = new CookieThrowingAuthClient(secret);
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.AutoAssembleWipCommand.ExecuteAsync(null);

            Assert.Contains("The UserToken cookie could not be sent.", sut.AutoAssembleWipAnswer, StringComparison.Ordinal);
            Assert.Contains("/Wips/7249423/autoAssemble", sut.AutoAssembleWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, sut.AutoAssembleWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain("not-a-real-token", sut.AutoAssembleWipAnswer, StringComparison.Ordinal);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_shows_error_when_wipid_is_empty_and_does_not_call()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(signIn: new JemsHttpResult(200, "token-body"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            Assert.True(sut.CompleteWipCommand.CanExecute(null));
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingWipIdMessage, sut.CompleteWipAnswer);
            Assert.Equal(0, auth.CompleteWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_shows_message_when_usertoken_is_empty()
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

            sut.WipId = "7249423";
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.MissingUserTokenMessage, sut.CompleteWipAnswer);
            Assert.Equal(0, auth.CompleteWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_posts_wipid_cookie_and_pretty_prints()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                completeWip: new JemsHttpResult(200, """{"completed":true}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Equal(JemsViewModel.PrettyPrintGetInfoBody("""{"completed":true}"""), sut.CompleteWipAnswer);
            Assert.Equal(1, auth.CompleteWipCalls);
            Assert.Equal(JemsConfiguration.DefaultCompleteWipUrl, auth.LastCompleteWipUrl);
            Assert.Equal("7249423", auth.LastCompleteWipId);
            Assert.Equal("token-body", auth.LastCompleteWipUserToken);
            Assert.Equal(ScrewLimits.CreateDefault(), auth.LastCompleteLimits);
            Assert.Equal(0, auth.StartWipCalls);
            Assert.Equal(0, auth.AutoAssembleWipCalls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_sends_screwing_torque_angle_for_the_get_info_serial()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                completeWip: new JemsHttpResult(200, """{"completed":true}"""));
            var screws = new (double TorqueNm, double AngleDeg)[17];
            screws[0] = (5.40, 83.1);
            screws[16] = (4.68, 217.2);
            var host = new FakeHost { Screwing = new StubScrewing("S40726-07A08C4D2-F1", screws) };
            using var sut = new JemsViewModel(
                host,
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.TestSn = "S40726-07A08C4D2-F1";
            sut.WipId = "7249423";
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Equal(1, auth.CompleteWipCalls);
            Assert.Equal(screws, auth.LastCompleteScrews);
            Assert.Equal(ScrewLimits.CreateDefault(), auth.LastCompleteLimits);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_uses_url_from_json_not_ui()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "tok"),
                completeWip: new JemsHttpResult(200, "ok"));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    CompleteWipUrl = "https://from-json.test/api/Wips/{WipId}/complete"
                },
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with
                {
                    SignInUrl = "https://jems.example.test/signin",
                    CompleteWipUrl = "https://reloaded.test/api/Wips/{WipId}/complete"
                },
                JemsConfigStore.ResolvePath(directory));

            sut.WipId = "42";
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Equal("ok", sut.CompleteWipAnswer);
            Assert.Equal("https://reloaded.test/api/Wips/{WipId}/complete", auth.LastCompleteWipUrl);
            using (var persisted = JsonDocument.Parse(File.ReadAllText(JemsConfigStore.ResolvePath(directory))))
            {
                Assert.False(persisted.RootElement.TryGetProperty("wipId", out _));
                Assert.False(persisted.RootElement.TryGetProperty("WipId", out _));
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task CompleteWip_error_does_not_dump_the_usertoken_value()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            const string secret = "abc,def;UserToken=not-a-real-token";
            var auth = new CookieThrowingAuthClient(secret);
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.WipId = "7249423";
            await sut.CompleteWipCommand.ExecuteAsync(null);

            Assert.Contains("The UserToken cookie could not be sent.", sut.CompleteWipAnswer, StringComparison.Ordinal);
            Assert.Contains("/Wips/7249423/complete", sut.CompleteWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, sut.CompleteWipAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain("not-a-real-token", sut.CompleteWipAnswer, StringComparison.Ordinal);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Remaining_wip_placeholder_commands_are_enabled_and_do_not_call_jems()
    {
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

            Assert.True(sut.AbortWipCommand.CanExecute(null));
            sut.AbortWipCommand.Execute(null);

            Assert.Equal(string.Empty, sut.AbortWipAnswer);
            Assert.Equal(0, auth.GetWipCalls);
            Assert.Equal(0, auth.StartWipCalls);
            Assert.Equal(0, auth.AutoAssembleWipCalls);
            Assert.Equal(0, auth.CompleteWipCalls);
            Assert.Null(auth.LastSignInUrl);
            Assert.Null(auth.LastGetWipUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_command_fires_when_busy_and_shows_empty_http_body()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, string.Empty));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.IsBusy = true;
            Assert.True(sut.GetInfoCommand.CanExecute(null));
            sut.TestSn = "SN-2";
            await sut.RunGetInfoAsync();

            Assert.StartsWith("HTTP 200: empty response.", sut.GetInfoAnswer, StringComparison.Ordinal);
            Assert.Contains("SerialNumber=SN-2", sut.GetInfoAnswer, StringComparison.Ordinal);
            Assert.Equal(1, auth.GetWipCalls);
            Assert.Equal("SN-2", auth.LastSerialNumber);
            Assert.Equal("token-body", auth.LastUserToken);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_reads_sn_at_click_time_not_a_frozen_url()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"wip":true}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            sut.TestSn = "FIRST";
            await sut.RunGetInfoAsync("S40726-07A02121C-AA");

            Assert.Equal("S40726-07A02121C-AA", auth.LastSerialNumber);
            Assert.Equal("S40726-07A02121C-AA", sut.TestSn);
            Assert.Equal(JemsConfiguration.DefaultGetWipUrl, auth.LastGetWipUrl);
            Assert.Equal(JemsViewModel.PrettyPrintGetInfoBody("""{"wip":true}"""), sut.GetInfoAnswer);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FormatGetInfoError_hides_cookie_value_and_keeps_the_url()
    {
        const string secret = "abc,def;ghi=not-a-real-token";
        const string url =
            "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=SN";
        var dump = CookieThrowingAuthClient.CookieExceptionFor(secret);

        var text = JemsViewModel.FormatGetInfoError(dump, url);

        Assert.Equal("The UserToken cookie could not be sent." + Environment.NewLine + url, text);
        Assert.DoesNotContain(secret, text, StringComparison.Ordinal);
        Assert.DoesNotContain("not-a-real-token", text, StringComparison.Ordinal);
        Assert.DoesNotContain("UserToken=" + secret, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetInfo_error_does_not_dump_the_usertoken_value()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            const string secret = "abc,def;UserToken=not-a-real-token";
            var auth = new CookieThrowingAuthClient(secret);
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory);

            await sut.LogInCommand.ExecuteAsync(null);
            await sut.RunGetInfoAsync("SN");

            Assert.Contains("The UserToken cookie could not be sent.", sut.GetInfoAnswer, StringComparison.Ordinal);
            Assert.Contains("SerialNumber=SN", sut.GetInfoAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, sut.GetInfoAnswer, StringComparison.Ordinal);
            Assert.DoesNotContain("not-a-real-token", sut.GetInfoAnswer, StringComparison.Ordinal);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void PrettyPrintGetInfoBody_indents_json_and_keeps_raw()
    {
        var pretty = JemsViewModel.PrettyPrintGetInfoBody("""{"wip":true}""");
        Assert.Contains("\n", pretty, StringComparison.Ordinal);
        Assert.Contains("wip", pretty, StringComparison.Ordinal);
        Assert.Equal("not-json", JemsViewModel.PrettyPrintGetInfoBody("not-json"));
        Assert.True(JemsViewModel.TryFindWipId("""{"unit":{"WipId":"WIP-1"}}""", out var nested));
        Assert.Equal("WIP-1", nested);
        Assert.True(JemsViewModel.TryFindWipId("""{"WipId":42}""", out var number));
        Assert.Equal("42", number);
        Assert.False(JemsViewModel.TryFindWipId("""{"wip":true}""", out _));
        Assert.False(JemsViewModel.TryFindWipId("not-json", out _));
    }

    [Fact]
    public void ClassifyGetInfoPopup_ready_not_ready_and_failed()
    {
        const string route = "SCREW ASSY 10";
        const string nested = """{"unit":{"InQueueRouteStepName":" SCREW ASSY 10 "}}""";
        Assert.Equal(
            JemsViewModel.ReadyPopup,
            JemsViewModel.ClassifyGetInfoPopup(true, "SN", """{"InQueueRouteStepName":"SCREW ASSY 10"}""", route));
        Assert.Equal(JemsViewModel.ReadyPopup, JemsViewModel.ClassifyGetInfoPopup(true, "SN", nested, route));
        Assert.Equal(
            JemsViewModel.NotReadyPopup,
            JemsViewModel.ClassifyGetInfoPopup(true, "SN", """{"InQueueRouteStepName":"OTHER"}""", route));
        Assert.Equal(
            JemsViewModel.FailedPopup,
            JemsViewModel.ClassifyGetInfoPopup(false, "SN", """{"InQueueRouteStepName":"SCREW ASSY 10"}""", route));
        Assert.Equal(
            JemsViewModel.FailedPopup,
            JemsViewModel.ClassifyGetInfoPopup(true, "", """{"InQueueRouteStepName":"SCREW ASSY 10"}""", route));
        Assert.Equal(JemsViewModel.FailedPopup, JemsViewModel.ClassifyGetInfoPopup(true, "SN", "", route));
        Assert.Equal(JemsViewModel.FailedPopup, JemsViewModel.ClassifyGetInfoPopup(true, "SN", "not-json", route));
        Assert.Equal(JemsViewModel.FailedPopup, JemsViewModel.ClassifyGetInfoPopup(true, "SN", """{"wip":true}""", route));
        Assert.Equal("Unit ready to be processed in this station", JemsViewModel.ReadyPopup);
        Assert.Equal("Unit not ready for this station", JemsViewModel.NotReadyPopup);
        Assert.Equal("Unit Not Ready for this station", JemsViewModel.StationNotReadyPopup);
        Assert.Equal("Failed at getting Information", JemsViewModel.FailedPopup);
        Assert.Equal("Scan timed out.", JemsViewModel.ScanTimeoutPopup);
        Assert.Equal("Get info timed out.", JemsViewModel.GetInfoTimeoutPopup);
        Assert.Equal("RouteStep timed out.", JemsViewModel.RouteStepTimeoutPopup);
    }

    [Fact]
    public async Task GetInfo_popup_ready_when_inqueue_matches_routestep()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var prompt = new RecordingPrompt();
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"unit":{"InQueueRouteStepName":"SCREW ASSY 10"}}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory,
                prompt);

            await sut.LogInCommand.ExecuteAsync(null);
            await sut.RunGetInfoAsync("SN");

            Assert.Equal(JemsViewModel.ReadyPopup, Assert.Single(prompt.Messages));
            Assert.Contains("InQueueRouteStepName", sut.GetInfoAnswer, StringComparison.Ordinal);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_popup_not_ready_when_inqueue_differs_from_json_routestep()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var prompt = new RecordingPrompt();
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"OTHER STATION"}"""));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory,
                prompt);

            JemsConfigStore.Save(
                JemsConfiguration.CreateDefault() with { RouteStep = "SCREW ASSY 10" },
                JemsConfigStore.ResolvePath(directory));

            await sut.LogInCommand.ExecuteAsync(null);
            await sut.RunGetInfoAsync("SN");

            Assert.Equal(JemsViewModel.NotReadyPopup, Assert.Single(prompt.Messages));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task GetInfo_popup_failed_on_http_error_empty_or_missing_field()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-vm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var prompt = new RecordingPrompt();
            var auth = new RecordingAuthClient(
                signIn: new JemsHttpResult(200, "token-body"),
                getWip: new JemsHttpResult(500, string.Empty));
            using var sut = new JemsViewModel(
                new FakeHost(),
                JemsConfiguration.CreateDefault(),
                auth,
                directory,
                prompt);

            await sut.LogInCommand.ExecuteAsync(null);
            await sut.RunGetInfoAsync("SN");

            Assert.Equal(JemsViewModel.FailedPopup, Assert.Single(prompt.Messages));
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            Directory.Delete(directory, recursive: true);
        }
    }
}

internal sealed class RecordingPrompt : IJemsPrompt
{
    private readonly TaskCompletionSource<bool> _shown = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public List<string> Messages { get; } = [];

    public void Show(string message)
    {
        Messages.Add(message);
        _shown.TrySetResult(true);
    }

    public Task WaitAsync() => _shown.Task.WaitAsync(TimeSpan.FromSeconds(2));
}

internal sealed class RecordingAuthClient : IJemsAuthClient
{
    private readonly JemsHttpResult _signIn;
    private readonly JemsHttpResult _getWip;
    private readonly JemsHttpResult _startWip;
    private readonly JemsHttpResult _autoAssembleWip;
    private readonly JemsHttpResult _completeWip;

    public RecordingAuthClient()
        : this(new JemsHttpResult(200, "recorded-body"))
    {
    }

    public RecordingAuthClient(
        JemsHttpResult signIn,
        JemsHttpResult? getWip = null,
        JemsHttpResult? startWip = null,
        JemsHttpResult? autoAssembleWip = null,
        JemsHttpResult? completeWip = null)
    {
        _signIn = signIn;
        _getWip = getWip ?? new JemsHttpResult(200, string.Empty);
        _startWip = startWip ?? new JemsHttpResult(200, string.Empty);
        _autoAssembleWip = autoAssembleWip ?? new JemsHttpResult(200, string.Empty);
        _completeWip = completeWip ?? new JemsHttpResult(200, string.Empty);
    }

    public string? LastUser { get; private set; }

    public string? LastPassword { get; private set; }

    public int SignInCalls { get; private set; }

    public string? LastSignInUrl { get; private set; }

    public string? LastGetWipUrl { get; private set; }

    public string? LastSerialNumber { get; private set; }

    public string? LastUserToken { get; private set; }

    public string? LastGetWipUser { get; private set; }

    public string? LastGetWipPassword { get; private set; }

    public int GetWipCalls { get; private set; }

    public TimeSpan GetWipDelay { get; set; }

    public string? LastStartWipUrl { get; private set; }

    public string? LastStartWipId { get; private set; }

    public string? LastStartWipUserToken { get; private set; }

    public int StartWipCalls { get; private set; }

    public string? LastAutoAssembleWipUrl { get; private set; }

    public string? LastAutoAssembleWipId { get; private set; }

    public string? LastAutoAssembleWipUserToken { get; private set; }

    public int AutoAssembleWipCalls { get; private set; }

    public string? LastCompleteWipUrl { get; private set; }

    public string? LastCompleteWipId { get; private set; }

    public string? LastCompleteWipUserToken { get; private set; }

    public int CompleteWipCalls { get; private set; }

    public Task<JemsHttpResult> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default)
    {
        SignInCalls++;
        LastUser = user;
        LastPassword = password;
        LastSignInUrl = signInUrl;
        return Task.FromResult(_signIn);
    }

    public Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        GetWipCalls++;
        LastGetWipUrl = getWipUrl;
        LastSerialNumber = serialNumber;
        LastUserToken = userToken;
        LastGetWipUser = null;
        LastGetWipPassword = null;
        if (GetWipDelay > TimeSpan.Zero)
        {
            return DelayGetWipAsync(cancellationToken);
        }

        return Task.FromResult(_getWip);
    }

    private async Task<JemsHttpResult> DelayGetWipAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(GetWipDelay, cancellationToken).ConfigureAwait(false);
        return _getWip;
    }

    public Task<JemsHttpResult> StartWipAsync(
        string startWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        StartWipCalls++;
        LastStartWipUrl = startWipUrl;
        LastStartWipId = wipId;
        LastStartWipUserToken = userToken;
        return Task.FromResult(_startWip);
    }

    public Task<JemsHttpResult> AutoAssembleWipAsync(
        string autoAssembleWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        AutoAssembleWipCalls++;
        LastAutoAssembleWipUrl = autoAssembleWipUrl;
        LastAutoAssembleWipId = wipId;
        LastAutoAssembleWipUserToken = userToken;
        return Task.FromResult(_autoAssembleWip);
    }

    public Task<JemsHttpResult> CompleteWipAsync(
        string completeWipUrl,
        string wipId,
        string userToken,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        CompleteWipCalls++;
        LastCompleteWipUrl = completeWipUrl;
        LastCompleteWipId = wipId;
        LastCompleteWipUserToken = userToken;
        LastCompleteScrews = screws;
        LastCompleteLimits = limits;
        return Task.FromResult(_completeWip);
    }

    public IReadOnlyList<(double TorqueNm, double AngleDeg)>? LastCompleteScrews { get; private set; }

    public ScrewLimits? LastCompleteLimits { get; private set; }
}

internal sealed class CookieThrowingAuthClient : IJemsAuthClient
{
    private readonly string _secret;

    public CookieThrowingAuthClient(string secret) => _secret = secret;

    public Task<JemsHttpResult> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new JemsHttpResult(200, "ok"));

    public Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default) =>
        Task.FromException<JemsHttpResult>(CookieExceptionFor(_secret));

    public Task<JemsHttpResult> StartWipAsync(
        string startWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default) =>
        Task.FromException<JemsHttpResult>(CookieExceptionFor(_secret));

    public Task<JemsHttpResult> AutoAssembleWipAsync(
        string autoAssembleWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default) =>
        Task.FromException<JemsHttpResult>(CookieExceptionFor(_secret));

    public Task<JemsHttpResult> CompleteWipAsync(
        string completeWipUrl,
        string wipId,
        string userToken,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null,
        CancellationToken cancellationToken = default) =>
        Task.FromException<JemsHttpResult>(CookieExceptionFor(_secret));

    internal static CookieException CookieExceptionFor(string value)
    {
        try
        {
            new CookieContainer().Add(new Cookie("UserToken", value, "/", "stp012-stg.jemsms.corp.jabil.org"));
        }
        catch (CookieException ex)
        {
            return ex;
        }

        throw new InvalidOperationException("CookieContainer accepted a value that should be invalid.");
    }
}

internal sealed class StubScrewing : IScrewingMeasurements
{
    private readonly string _serial;
    private readonly IReadOnlyList<(double TorqueNm, double AngleDeg)> _screws;

    public StubScrewing(string serial, IReadOnlyList<(double TorqueNm, double AngleDeg)> screws)
    {
        _serial = serial;
        _screws = screws;
    }

    public IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber) =>
        string.Equals(serialNumber, _serial, StringComparison.Ordinal) ? _screws : [];
}
