using System.Text.Json;
using UrHmi.Domain.Configuration;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsConfigStoreTests
{
    [Fact]
    public void Default_is_empty_credentials_and_the_cell_sign_in_url()
    {
        var configuration = JemsConfiguration.CreateDefault();

        Assert.Equal(string.Empty, configuration.User);
        Assert.Equal(string.Empty, configuration.Password);
        Assert.Equal(JemsConfiguration.DefaultSignInUrl, configuration.SignInUrl);
        Assert.Empty(configuration.Validate());
    }

    [Fact]
    public void Round_trip_keeps_empty_credentials_and_the_sign_in_url()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            JemsConfigStore.Save(JemsConfiguration.CreateDefault(), path);
            var loaded = JemsConfigStore.LoadOrCreate(directory);
            var json = File.ReadAllText(path);

            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
            Assert.Contains("\"user\"", json, StringComparison.Ordinal);
            Assert.Contains("\"password\"", json, StringComparison.Ordinal);
            Assert.Contains("\"signInUrl\"", json, StringComparison.Ordinal);
            Assert.Contains(JemsConfiguration.DefaultSignInUrl, json, StringComparison.Ordinal);
            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(json);
            Assert.False(JemsConfigStore.ContainsRejectedSensitiveProperty(document.RootElement, out _));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("password"));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("token"));
            Assert.False(SensitiveConfigurationKeys.IsSensitive("signInUrl"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_user_password_and_sign_in_url_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"cell-user","password":"local-only","signInUrl":"https://jems.example.test/api/user/signin"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("cell-user", loaded.User);
            Assert.Equal("local-only", loaded.Password);
            Assert.Equal("https://jems.example.test/api/user/signin", loaded.SignInUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void File_with_token_falls_back_to_defaults()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(
                path,
                """{"user":"cell-user","password":"","signInUrl":"https://jems.example.test/api/user/signin","token":"nope"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Missing_or_invalid_sign_in_url_uses_the_default()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(path, """{"user":"cell-user","password":"","signInUrl":"not-a-url"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("cell-user", loaded.User);
            Assert.Equal(JemsConfiguration.DefaultSignInUrl, loaded.SignInUrl);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
