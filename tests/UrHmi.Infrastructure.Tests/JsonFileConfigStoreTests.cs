using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UrHmi.Domain.Configuration;
using UrHmi.Infrastructure.Config;

namespace UrHmi.Infrastructure.Tests;

public sealed class JsonFileConfigStoreTests
{
    [Fact]
    public async Task Save_and_load_round_trip_without_secrets()
    {
        var path = Path.Combine(Path.GetTempPath(), $"urhmi-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonFileConfigStore(path, NullLogger<JsonFileConfigStore>.Instance);
            var original = HmiConfiguration.CreateDefault() with
            {
                Robot = HmiConfiguration.CreateDefault().Robot with { Ip = "192.168.1.10" }
            };

            await store.SaveAsync(original);
            var loaded = await store.LoadAsync();

            Assert.Equal("192.168.1.10", loaded.Robot.Ip);
            Assert.Equal(29999, loaded.Robot.Dashboard.Port);
            Assert.Equal(30004, loaded.Robot.Rtde.Port);
            Assert.Equal(30002, loaded.Robot.UrScript.Port);
            Assert.Equal(30001, loaded.Robot.UrScript.FallbackPort);
            Assert.Equal(HmiConfiguration.DefaultPlcIp, loaded.Plc.Ip);
            Assert.Equal("ethernetip", loaded.Plc.Transport);
            Assert.Equal(44818, loaded.Plc.Port);
            Assert.Equal("1769-L24ER-BB1B", loaded.Plc.Controller);
            Assert.Contains(loaded.Plc.TagMap.Reads, tag => tag.Key == "process.running");
            Assert.Contains(
                loaded.Plc.TagMap.Reads,
                tag => tag.Key == "process.tracker" && tag.CipTag == "ROBOT_HMI_TRACKER" && tag.DataType == "DINT");
            Assert.Contains(
                loaded.Plc.TagMap.Reads,
                tag => tag.Key == "process.bolt" && tag.CipTag == "HMI_BOLT_TRACKER" && tag.DataType == "DINT");
            Assert.Contains(
                loaded.Plc.TagMap.Reads,
                tag => tag.Key == "scanner.trigger" && tag.CipTag == "HMI_TriggerScanner" && tag.DataType == "BOOL");
            Assert.Contains(
                loaded.Plc.TagMap.Writes,
                tag => tag.Key == "scanner.unitReady" && tag.CipTag == "HMI_UnitReady" && tag.DataType == "BOOL" && tag.PulseMs == 3000);
            Assert.Contains(
                loaded.Plc.TagMap.Writes,
                tag => tag.Key == "scanner.unitNotReady" && tag.CipTag == "HMI_UnitNotReady" && tag.DataType == "BOOL" && tag.PulseMs == 200);
            Assert.Equal(0, loaded.Process.ScrewLimits.TorqueNmMin);
            Assert.Equal(10, loaded.Process.ScrewLimits.TorqueNmMax);
            Assert.False(loaded.Process.SkipJems);
            Assert.Contains(loaded.Plc.TagMap.Writes, tag => tag.Key == "button.start");
            Assert.False(loaded.SafeMode);

            var json = await File.ReadAllTextAsync(path);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task Skip_jems_round_trips_and_defaults_off()
    {
        var path = Path.Combine(Path.GetTempPath(), $"urhmi-{Guid.NewGuid():N}.json");
        try
        {
            var store = new JsonFileConfigStore(path, NullLogger<JsonFileConfigStore>.Instance);
            var original = HmiConfiguration.CreateDefault() with
            {
                Process = HmiConfiguration.CreateDefault().Process with { SkipJems = true }
            };

            await store.SaveAsync(original);
            var loaded = await store.LoadAsync();

            Assert.True(loaded.Process.SkipJems);
            Assert.Contains("\"skipJems\": true", await File.ReadAllTextAsync(path), StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Sensitive_json_keys_are_detected()
    {
        using var document = JsonDocument.Parse("""{"robot":{"ip":"10.0.0.1"},"password":"nope"}""");

        var found = JsonFileConfigStore.ContainsSensitiveProperty(document.RootElement, out var name);

        Assert.True(found);
        Assert.Equal("password", name);
    }

    [Fact]
    public async Task Load_enters_safe_mode_when_file_contains_secrets()
    {
        var path = Path.Combine(Path.GetTempPath(), $"urhmi-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, """{"robot":{"ip":""},"password":"secret"}""");
            var store = new JsonFileConfigStore(path, NullLogger<JsonFileConfigStore>.Instance);

            var loaded = await store.LoadAsync();

            Assert.True(loaded.SafeMode);
            Assert.Equal(HmiConfiguration.DefaultRobotIp, loaded.Robot.Ip);
            Assert.Equal(HmiConfiguration.DefaultPlcIp, loaded.Plc.Ip);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
