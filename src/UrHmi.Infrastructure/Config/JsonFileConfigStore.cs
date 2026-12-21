using System.Text.Json;
using Microsoft.Extensions.Logging;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Infrastructure.Config;

public sealed class JsonFileConfigStore : IConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _path;
    private readonly ILogger<JsonFileConfigStore> _logger;

    public JsonFileConfigStore(string path, ILogger<JsonFileConfigStore> logger)
    {
        _path = path;
        _logger = logger;
    }

    public async Task<HmiConfiguration> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_path))
        {
            var created = HmiConfiguration.CreateDefault();
            await SaveAsync(created, cancellationToken).ConfigureAwait(false);
            return created;
        }

        try
        {
            await using var stream = File.OpenRead(_path);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (ContainsSensitiveProperty(document.RootElement, out var sensitiveName))
            {
                _logger.LogWarning(
                    "Configuration file {Path} contains sensitive key '{Key}'. Starting in safe mode with defaults. Secrets must not live in JSON.",
                    _path,
                    sensitiveName);
                return HmiConfiguration.CreateDefault(safeMode: true);
            }

            var loaded = document.RootElement.Deserialize<HmiJsonDocument>(JsonOptions);
            if (loaded is null)
            {
                _logger.LogWarning("Configuration file {Path} was empty. Starting in safe mode.", _path);
                return HmiConfiguration.CreateDefault(safeMode: true);
            }

            return loaded.ToDomain();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Configuration file {Path} is invalid. Starting in safe mode.", _path);
            return HmiConfiguration.CreateDefault(safeMode: true);
        }
    }

    public async Task SaveAsync(HmiConfiguration configuration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var payload = HmiJsonDocument.FromDomain(configuration);
        var json = JsonSerializer.Serialize(payload, JsonOptions);

        using (var probe = JsonDocument.Parse(json))
        {
            if (ContainsSensitiveProperty(probe.RootElement, out var sensitiveName))
            {
                throw new InvalidOperationException(
                    $"Refusing to persist configuration because it contains sensitive key '{sensitiveName}'.");
            }
        }

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = _path + ".tmp";
        await File.WriteAllTextAsync(temp, json, cancellationToken).ConfigureAwait(false);
        File.Move(temp, _path, overwrite: true);
    }

    internal static bool ContainsSensitiveProperty(JsonElement element, out string? name)
    {
        name = null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (SensitiveConfigurationKeys.IsSensitive(property.Name))
                    {
                        name = property.Name;
                        return true;
                    }

                    if (ContainsSensitiveProperty(property.Value, out name))
                    {
                        return true;
                    }
                }

                return false;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsSensitiveProperty(item, out name))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private sealed class HmiJsonDocument
    {
        public RobotJson Robot { get; init; } = new();
        public PlcJson Plc { get; init; } = new();
        public ToolsJson Tools { get; init; } = new();
        public UiJson Ui { get; init; } = new();
        public ProcessJson? Process { get; init; }

        public HmiConfiguration ToDomain() =>
            new(
                new RobotConfiguration(
                    Robot.Ip ?? string.Empty,
                    new DashboardChannelConfiguration(Robot.Dashboard.Port, Robot.Dashboard.StaleTimeoutMs),
                    new RtdeChannelConfiguration(Robot.Rtde.Port, Robot.Rtde.StaleTimeoutMs, Robot.Rtde.RecipeId),
                    new UrScriptChannelConfiguration(Robot.UrScript.Port, Robot.UrScript.FallbackPort)),
                new PlcConfiguration(
                    Plc.Ip ?? string.Empty,
                    Plc.Transport,
                    Plc.StaleTimeoutMs,
                    Plc.Port,
                    Plc.Slot,
                    Plc.PollIntervalMs,
                    string.IsNullOrWhiteSpace(Plc.Controller)
                        ? PlcConfiguration.CompactLogixCatalog
                        : Plc.Controller,
                    (Plc.TagMap ?? new PlcTagMapJson()).ToDomain()),
                new ToolsConfiguration(Tools.SelectedId, Tools.Enabled ?? Array.Empty<string>()),
                new UiConfiguration(Ui.Theme),
                (Process ?? new ProcessJson()).ToDomain());

        public static HmiJsonDocument FromDomain(HmiConfiguration configuration) =>
            new()
            {
                Robot = new RobotJson
                {
                    Ip = configuration.Robot.Ip,
                    Dashboard = new DashboardJson
                    {
                        Port = configuration.Robot.Dashboard.Port,
                        StaleTimeoutMs = configuration.Robot.Dashboard.StaleTimeoutMs
                    },
                    Rtde = new RtdeJson
                    {
                        Port = configuration.Robot.Rtde.Port,
                        StaleTimeoutMs = configuration.Robot.Rtde.StaleTimeoutMs,
                        RecipeId = configuration.Robot.Rtde.RecipeId
                    },
                    UrScript = new UrScriptJson
                    {
                        Port = configuration.Robot.UrScript.Port,
                        FallbackPort = configuration.Robot.UrScript.FallbackPort
                    }
                },
                Plc = new PlcJson
                {
                    Ip = configuration.Plc.Ip,
                    Transport = configuration.Plc.Transport,
                    StaleTimeoutMs = configuration.Plc.StaleTimeoutMs,
                    Port = configuration.Plc.Port,
                    Slot = configuration.Plc.Slot,
                    PollIntervalMs = configuration.Plc.PollIntervalMs,
                    Controller = configuration.Plc.Controller,
                    TagMap = PlcTagMapJson.FromDomain(configuration.Plc.TagMap)
                },
                Tools = new ToolsJson
                {
                    SelectedId = configuration.Tools.SelectedId,
                    Enabled = configuration.Tools.Enabled.ToArray()
                },
                Ui = new UiJson { Theme = configuration.Ui.Theme },
                Process = ProcessJson.FromDomain(configuration.Process)
            };
    }

    private sealed class RobotJson
    {
        public string? Ip { get; init; }
        public DashboardJson Dashboard { get; init; } = new();
        public RtdeJson Rtde { get; init; } = new();
        public UrScriptJson UrScript { get; init; } = new();
    }

    private sealed class DashboardJson
    {
        public int Port { get; init; } = 29999;
        public int StaleTimeoutMs { get; init; } = 2000;
    }

    private sealed class RtdeJson
    {
        public int Port { get; init; } = 30004;
        public int StaleTimeoutMs { get; init; } = 200;
        public string RecipeId { get; init; } = "default";
    }

    private sealed class UrScriptJson
    {
        public int Port { get; init; } = 30002;
        public int FallbackPort { get; init; } = 30001;
    }

    private sealed class PlcJson
    {
        public string? Ip { get; init; }
        public string Transport { get; init; } = "ethernetip";
        public int StaleTimeoutMs { get; init; } = 1000;
        public int Port { get; init; } = PlcConfiguration.DefaultPort;
        public int Slot { get; init; }
        public int PollIntervalMs { get; init; } = 250;
        public string Controller { get; init; } = PlcConfiguration.CompactLogixCatalog;
        public PlcTagMapJson TagMap { get; init; } = new();
    }

    private sealed class PlcTagMapJson
    {
        public PlcTagBindingJson[] Reads { get; init; } = [];
        public PlcTagBindingJson[] Writes { get; init; } = [];

        public PlcTagMap ToDomain()
        {
            var reads = Reads.Select(ToBinding).ToArray();
            var writes = Writes.Select(ToBinding).ToArray();
            if (reads.Length == 0 && writes.Length == 0)
            {
                return PlcTagMap.Placeholder;
            }

            return new PlcTagMap(reads, writes);
        }

        public static PlcTagMapJson FromDomain(PlcTagMap map) =>
            new()
            {
                Reads = map.Reads.Select(FromBinding).ToArray(),
                Writes = map.Writes.Select(FromBinding).ToArray()
            };

        private static PlcTagBinding ToBinding(PlcTagBindingJson json) =>
            new(
                json.Key ?? string.Empty,
                json.CipTag ?? string.Empty,
                json.Type ?? string.Empty,
                json.Elements <= 0 ? 1 : json.Elements,
                json.PulseMs);

        private static PlcTagBindingJson FromBinding(PlcTagBinding binding) =>
            new()
            {
                Key = binding.Key,
                CipTag = binding.CipTag,
                Type = binding.DataType,
                Elements = binding.Elements,
                PulseMs = binding.PulseMs
            };
    }

    private sealed class PlcTagBindingJson
    {
        public string? Key { get; init; }
        public string? CipTag { get; init; }
        public string? Type { get; init; }
        public int Elements { get; init; } = 1;
        public int PulseMs { get; init; }
    }

    private sealed class ToolsJson
    {
        public string? SelectedId { get; init; }
        public string[]? Enabled { get; init; }
    }

    private sealed class UiJson
    {
        public string Theme { get; init; } = "industrial";
    }

    private sealed class ProcessJson
    {
        public ScrewLimitsJson ScrewLimits { get; init; } = new();

        public int HomeSlot { get; init; } = ProcessConfiguration.DefaultHomeSlot;
        public HomeJson Home { get; init; } = new();

        public bool SkipJems { get; init; }

        public ProcessConfiguration ToDomain() =>
            new(
                ScrewLimits.ToDomain(),
                HomeSlot <= 0 ? ProcessConfiguration.DefaultHomeSlot : HomeSlot,
                (Home ?? new HomeJson()).ToDomain(),
                SkipJems);

        public static ProcessJson FromDomain(ProcessConfiguration process) =>
            new()
            {
                ScrewLimits = ScrewLimitsJson.FromDomain(process.ScrewLimits),
                HomeSlot = process.HomeSlot,
                Home = HomeJson.FromDomain(process.Home),
                SkipJems = process.SkipJems
            };
    }

    private sealed class HomeJson
    {
        public double[]? Joints { get; init; }
        public double[]? Tcp { get; init; }

        public HomePose ToDomain() =>
            new(JointPose.FromVector6(Joints ?? []), TcpPose.FromVector6(Tcp ?? []));

        public static HomeJson FromDomain(HomePose home) =>
            new()
            {
                Joints = home.Joints?.ToRadians().ToArray(),
                Tcp = home.Tcp?.ToVector().ToArray()
            };
    }

    private sealed class ScrewLimitsJson
    {
        public double TorqueNmMin { get; init; } = 0;
        public double TorqueNmMax { get; init; } = 10;
        public double AngleDegMin { get; init; } = 0;
        public double AngleDegMax { get; init; } = 360;
        public double DepthMmMin { get; init; } = 0;
        public double DepthMmMax { get; init; } = 20;

        public ScrewLimits ToDomain() =>
            new(TorqueNmMin, TorqueNmMax, AngleDegMin, AngleDegMax, DepthMmMin, DepthMmMax);

        public static ScrewLimitsJson FromDomain(ScrewLimits limits) =>
            new()
            {
                TorqueNmMin = limits.TorqueNmMin,
                TorqueNmMax = limits.TorqueNmMax,
                AngleDegMin = limits.AngleDegMin,
                AngleDegMax = limits.AngleDegMax,
                DepthMmMin = limits.DepthMmMin,
                DepthMmMax = limits.DepthMmMax
            };
    }
}
