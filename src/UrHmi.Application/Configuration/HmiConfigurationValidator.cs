using System.Net;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Configuration;

public sealed class HmiConfigurationValidator
{
    private static readonly HashSet<string> AllowedTransports = new(StringComparer.OrdinalIgnoreCase)
    {
        "simulator",
        "ethernetip",
        "modbus"
    };

    private static readonly HashSet<string> AllowedTagTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "BOOL",
        "SINT",
        "INT",
        "DINT",
        "REAL"
    };

    public IReadOnlyList<string> Validate(HmiConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var errors = new List<string>();

        ValidateOptionalIp(configuration.Robot.Ip, "robot.ip", errors);
        ValidatePort(configuration.Robot.Dashboard.Port, "robot.dashboard.port", errors);
        ValidatePositive(configuration.Robot.Dashboard.StaleTimeoutMs, "robot.dashboard.staleTimeoutMs", errors);
        ValidatePort(configuration.Robot.Rtde.Port, "robot.rtde.port", errors);
        ValidatePositive(configuration.Robot.Rtde.StaleTimeoutMs, "robot.rtde.staleTimeoutMs", errors);
        ValidatePort(configuration.Robot.UrScript.Port, "robot.urscript.port", errors);
        ValidatePort(configuration.Robot.UrScript.FallbackPort, "robot.urscript.fallbackPort", errors);
        if (string.IsNullOrWhiteSpace(configuration.Robot.Rtde.RecipeId))
        {
            errors.Add("robot.rtde.recipeId is required.");
        }

        ValidateOptionalIp(configuration.Plc.Ip, "plc.ip", errors);
        ValidatePort(configuration.Plc.Port, "plc.port", errors);
        ValidatePositive(configuration.Plc.StaleTimeoutMs, "plc.staleTimeoutMs", errors);
        ValidatePositive(configuration.Plc.PollIntervalMs, "plc.pollIntervalMs", errors);
        if (configuration.Plc.Slot is < 0 or > 30)
        {
            errors.Add("plc.slot must be between 0 and 30.");
        }

        if (!AllowedTransports.Contains(configuration.Plc.Transport))
        {
            errors.Add("plc.transport must be simulator, ethernetip, or modbus.");
        }

        ValidateTagMap(configuration.Plc.TagMap, errors);

        if (string.IsNullOrWhiteSpace(configuration.Ui.Theme))
        {
            errors.Add("ui.theme is required.");
        }

        ValidateTools(configuration.Tools, errors);
        ValidateScrewLimits(configuration.Process.ScrewLimits, errors);
        if (configuration.Process.HomeSlot is < 1 or > SavedJogPose.SlotCount)
        {
            errors.Add($"process.homeSlot must be between 1 and {SavedJogPose.SlotCount}.");
        }

        return errors;
    }

    private static void ValidateTools(ToolsConfiguration tools, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(tools.SelectedId))
        {
            return;
        }

        if (!tools.Enabled.Contains(tools.SelectedId, StringComparer.Ordinal))
        {
            errors.Add("tools.selectedId must be included in tools.enabled.");
        }
    }

    private static void ValidateScrewLimits(ScrewLimits limits, List<string> errors)
    {
        ValidateRange(limits.TorqueNmMin, limits.TorqueNmMax, "process.screwLimits.torqueNm", errors);
        ValidateRange(limits.AngleDegMin, limits.AngleDegMax, "process.screwLimits.angleDeg", errors);
        ValidateRange(limits.DepthMmMin, limits.DepthMmMax, "process.screwLimits.depthMm", errors);
    }

    private static void ValidateRange(double min, double max, string path, List<string> errors)
    {
        if (!double.IsFinite(min) || !double.IsFinite(max))
        {
            errors.Add($"{path} must be finite.");
            return;
        }

        if (min > max)
        {
            errors.Add($"{path} min must be less than or equal to max.");
        }
    }

    private static void ValidateOptionalIp(string ip, string path, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(ip))
        {
            return;
        }

        if (!IPAddress.TryParse(ip, out _))
        {
            errors.Add($"{path} is not a valid IP address.");
        }
    }

    private static void ValidatePort(int port, string path, List<string> errors)
    {
        if (port is < 1 or > 65535)
        {
            errors.Add($"{path} must be between 1 and 65535.");
        }
    }

    private static void ValidatePositive(int value, string path, List<string> errors)
    {
        if (value <= 0)
        {
            errors.Add($"{path} must be greater than 0.");
        }
    }

    private static void ValidateTagMap(PlcTagMap map, List<string> errors)
    {
        ArgumentNullException.ThrowIfNull(map);
        ValidateBindings(map.Reads, "plc.tagMap.reads", errors);
        ValidateBindings(map.Writes, "plc.tagMap.writes", errors);
    }

    private static void ValidateBindings(IReadOnlyList<PlcTagBinding> bindings, string path, List<string> errors)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < bindings.Count; i++)
        {
            var binding = bindings[i];
            var item = $"{path}[{i}]";
            if (string.IsNullOrWhiteSpace(binding.Key))
            {
                errors.Add($"{item}.key is required.");
            }
            else if (!keys.Add(binding.Key))
            {
                errors.Add($"{item}.key '{binding.Key}' is duplicated.");
            }

            if (string.IsNullOrWhiteSpace(binding.DataType) || !AllowedTagTypes.Contains(binding.DataType))
            {
                errors.Add($"{item}.type must be BOOL, SINT, INT, DINT, or REAL.");
            }

            if (binding.Elements <= 0)
            {
                errors.Add($"{item}.elements must be greater than 0.");
            }

            if (binding.PulseMs < 0)
            {
                errors.Add($"{item}.pulseMs must be 0 or greater.");
            }
        }
    }
}
