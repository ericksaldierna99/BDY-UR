using System.Text.Json;
using UrHmi.Domain.Configuration;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManConfigStoreTests
{
    [Fact]
    public void Default_is_dm80_on_com3()
    {
        var configuration = DataManConfiguration.CreateDefault();

        Assert.Equal("DM80-D2A48A", configuration.ToolModel);
        Assert.Equal("COM3", configuration.PortName);
        Assert.Equal(115200, configuration.BaudRate);
        Assert.Equal(8, configuration.DataBits);
        Assert.Equal("None", configuration.Parity);
        Assert.Equal("One", configuration.StopBits);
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

            Assert.Equal("COM3", loaded.PortName);
            Assert.Equal("DM80-D2A48A", loaded.ToolModel);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
            using var document = JsonDocument.Parse(json);
            Assert.False(DataManConfigStore.ContainsSensitiveProperty(document.RootElement, out _));
            Assert.False(SensitiveConfigurationKeys.IsSensitive("portName"));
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
            File.WriteAllText(path, """{"serial":{"portName":"COM9"},"password":"nope"}""");

            var loaded = DataManConfigStore.LoadOrCreate(directory);

            Assert.Equal(DataManConfiguration.DefaultPortName, loaded.PortName);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("COM3")]
    [InlineData("com12")]
    public void Valid_com_ports_are_accepted(string port)
    {
        Assert.True(DataManConfiguration.IsValidPortName(port));
    }

    [Theory]
    [InlineData("")]
    [InlineData("COM")]
    [InlineData("COM0")]
    [InlineData("LPT1")]
    public void Invalid_com_ports_are_rejected(string port)
    {
        Assert.False(DataManConfiguration.IsValidPortName(port));
    }
}
