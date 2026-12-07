using System.Text.Json;
using UrHmi.Domain.Configuration;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManConfigStoreTests
{
    [Fact]
    public void Default_is_dm80_on_cell_telnet_host_port_23()
    {
        var configuration = DataManConfiguration.CreateDefault();

        Assert.Equal("DM80-D2A48A", configuration.ToolModel);
        Assert.Equal("192.168.111.6", configuration.Host);
        Assert.Equal(23, configuration.Port);
        Assert.Empty(configuration.Validate());
    }

    [Fact]
    public void Round_trip_does_not_store_secrets()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-dm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, DataManConfiguration.FileName);
            DataManConfigStore.Save(DataManConfiguration.CreateDefault(), path);
            var loaded = DataManConfigStore.LoadOrCreate(directory);
            var json = File.ReadAllText(path);

            Assert.Equal("192.168.111.6", loaded.Host);
            Assert.Equal(23, loaded.Port);
            Assert.Equal("DM80-D2A48A", loaded.ToolModel);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(json);
            Assert.False(DataManConfigStore.ContainsSensitiveProperty(document.RootElement, out _));
            Assert.False(SensitiveConfigurationKeys.IsSensitive("host"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void File_with_secrets_falls_back_to_defaults()
    {
        var directory = Path.Combine(Path.GetTempPath(), "urhmi-dm-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, DataManConfiguration.FileName);
            File.WriteAllText(path, """{"tcp":{"host":"10.0.0.9","port":23},"password":"nope"}""");

            var loaded = DataManConfigStore.LoadOrCreate(directory);

            Assert.Equal(DataManConfiguration.DefaultHost, loaded.Host);
            Assert.Equal(DataManConfiguration.DefaultPort, loaded.Port);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("192.168.111.6")]
    [InlineData("127.0.0.1")]
    [InlineData("dataman.cell")]
    public void Valid_hosts_are_accepted(string host)
    {
        Assert.True(DataManConfiguration.IsValidHost(host));
    }

    [Theory]
    [InlineData("COM3")]
    [InlineData("com12")]
    public void Com_ports_are_rejected_as_hosts(string host)
    {
        Assert.False(DataManConfiguration.IsValidHost(host));
    }
}
