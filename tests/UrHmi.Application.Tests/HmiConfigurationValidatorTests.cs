using UrHmi.Application.Configuration;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;

namespace UrHmi.Application.Tests;

public sealed class HmiConfigurationValidatorTests
{
    private readonly HmiConfigurationValidator _validator = new();

    [Fact]
    public void Default_configuration_is_valid()
    {
        var config = HmiConfiguration.CreateDefault();
        var errors = _validator.Validate(config);

        Assert.Empty(errors);
        Assert.Equal(HmiConfiguration.DefaultRobotIp, config.Robot.Ip);
        Assert.False(config.Process.SkipJems);
    }

    [Fact]
    public void Invalid_ip_and_interval_are_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Robot = HmiConfiguration.CreateDefault().Robot with
            {
                Ip = "not-an-ip",
                Dashboard = new DashboardChannelConfiguration(29999, 0)
            }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("robot.ip", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("staleTimeoutMs", StringComparison.Ordinal));
    }

    [Fact]
    public void Default_plc_uses_compactlogix_ethernetip_at_lab_ip()
    {
        var config = HmiConfiguration.CreateDefault();

        Assert.Equal("ethernetip", config.Plc.Transport);
        Assert.Equal(HmiConfiguration.DefaultPlcIp, config.Plc.Ip);
        Assert.Equal("192.168.37.10", config.Plc.Ip);
        Assert.Equal("1769-L24ER-BB1B", config.Plc.Controller);
        Assert.Equal(44818, config.Plc.Port);
        Assert.Equal(0, config.Plc.Slot);
        Assert.Empty(_validator.Validate(config));
    }

    [Fact]
    public void Unknown_plc_tag_type_is_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Plc = HmiConfiguration.CreateDefault().Plc with
            {
                TagMap = new PlcTagMap(
                    [new PlcTagBinding("process.running", "Hmi_StsRunning", "STRING")],
                    HmiConfiguration.CreateDefault().Plc.TagMap.Writes)
            }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("type", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Unknown_plc_transport_is_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Plc = HmiConfiguration.CreateDefault().Plc with { Transport = "profinet" }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("plc.transport", StringComparison.Ordinal));
    }

    [Fact]
    public void Selected_tool_must_be_enabled()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Tools = new ToolsConfiguration("alpha", ["other"])
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("tools.selectedId", StringComparison.Ordinal));
    }

    [Fact]
    public void Selected_tool_in_enabled_list_is_valid()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Tools = new ToolsConfiguration("cell-tool", ["cell-tool"])
        };

        Assert.Empty(_validator.Validate(config));
    }

    [Fact]
    public void Inverted_screw_limits_are_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Process = HmiConfiguration.CreateDefault().Process with
            {
                ScrewLimits = ScrewLimits.CreateDefault() with { TorqueNmMin = 12, TorqueNmMax = 1 }
            }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("process.screwLimits.torqueNm", StringComparison.Ordinal));
    }

    [Fact]
    public void Home_slot_outside_saved_pose_range_is_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Process = HmiConfiguration.CreateDefault().Process with { HomeSlot = 0 }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("process.homeSlot", StringComparison.Ordinal));
    }

    [Fact]
    public void Invalid_urscript_ports_are_rejected()
    {
        var config = HmiConfiguration.CreateDefault() with
        {
            Robot = HmiConfiguration.CreateDefault().Robot with
            {
                UrScript = new UrScriptChannelConfiguration(0, 70000)
            }
        };

        var errors = _validator.Validate(config);

        Assert.Contains(errors, e => e.Contains("robot.urscript.port", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("robot.urscript.fallbackPort", StringComparison.Ordinal));
    }
}
