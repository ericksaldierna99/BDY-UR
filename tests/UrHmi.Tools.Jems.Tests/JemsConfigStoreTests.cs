using System.Text.Json;
using UrHmi.Domain.Configuration;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsConfigStoreTests
{
    [Fact]
    public void Default_user_and_password_are_empty()
    {
        var configuration = JemsConfiguration.CreateDefault();

        Assert.Equal(string.Empty, configuration.User);
        Assert.Equal(string.Empty, configuration.Password);
        Assert.Empty(configuration.Validate());
    }

    [Fact]
    public void Round_trip_keeps_empty_placeholders_and_does_not_store_a_token()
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
            Assert.Contains("\"user\"", json, StringComparison.Ordinal);
            Assert.Contains("\"password\"", json, StringComparison.Ordinal);
            Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("http", json, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(json);
            Assert.False(JemsConfigStore.ContainsRejectedSensitiveProperty(document.RootElement, out _));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("password"));
            Assert.True(SensitiveConfigurationKeys.IsSensitive("token"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_user_and_password_from_json()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-jems-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, JemsConfiguration.FileName);
            File.WriteAllText(path, """{"user":"cell-user","password":"local-only"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal("cell-user", loaded.User);
            Assert.Equal("local-only", loaded.Password);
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
            File.WriteAllText(path, """{"user":"cell-user","password":"","token":"nope"}""");

            var loaded = JemsConfigStore.LoadOrCreate(directory);

            Assert.Equal(string.Empty, loaded.User);
            Assert.Equal(string.Empty, loaded.Password);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
