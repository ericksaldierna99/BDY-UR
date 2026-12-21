using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;

namespace UrHmi.Domain.Configuration;

public sealed record HmiConfiguration(
    RobotConfiguration Robot,
    PlcConfiguration Plc,
    ToolsConfiguration Tools,
    UiConfiguration Ui,
    ProcessConfiguration Process,
    bool SafeMode = false)
{
    public const string DefaultRobotIp = "192.168.37.105";
    public const string DefaultPlcIp = "192.168.37.10";

    public static HmiConfiguration CreateDefault(bool safeMode = false) =>
        new(
            new RobotConfiguration(
                Ip: DefaultRobotIp,
                Dashboard: new DashboardChannelConfiguration(Port: 29999, StaleTimeoutMs: 2000),
                Rtde: new RtdeChannelConfiguration(Port: 30004, StaleTimeoutMs: 200, RecipeId: "default"),
                UrScript: new UrScriptChannelConfiguration(Port: 30002, FallbackPort: 30001)),
            new PlcConfiguration(
                Ip: DefaultPlcIp,
                Transport: "ethernetip",
                StaleTimeoutMs: 1000,
                Port: PlcConfiguration.DefaultPort,
                Slot: 0,
                PollIntervalMs: 250,
                Controller: PlcConfiguration.CompactLogixCatalog,
                TagMap: PlcTagMap.Placeholder),
            new ToolsConfiguration(SelectedId: null, Enabled: Array.Empty<string>()),
            new UiConfiguration(Theme: "industrial"),
            ProcessConfiguration.CreateDefault(),
            SafeMode: safeMode);
}

public sealed record ProcessConfiguration(
    ScrewLimits ScrewLimits,
    int HomeSlot,
    HomePose Home,
    bool SkipJems = false)
{
    public const int DefaultHomeSlot = 1;

    public static ProcessConfiguration CreateDefault() =>
        new(ScrewLimits.CreateDefault(), DefaultHomeSlot, HomePose.Empty);
}

public sealed record RobotConfiguration(
    string Ip,
    DashboardChannelConfiguration Dashboard,
    RtdeChannelConfiguration Rtde,
    UrScriptChannelConfiguration UrScript);

public sealed record DashboardChannelConfiguration(int Port, int StaleTimeoutMs);

public sealed record RtdeChannelConfiguration(int Port, int StaleTimeoutMs, string RecipeId);

public sealed record UrScriptChannelConfiguration(int Port, int FallbackPort);

public sealed record PlcConfiguration(
    string Ip,
    string Transport,
    int StaleTimeoutMs,
    int Port,
    int Slot,
    int PollIntervalMs,
    string Controller,
    PlcTagMap TagMap)
{
    public const int DefaultPort = 44818;
    public const string CompactLogixCatalog = "1769-L24ER-BB1B";
}

public sealed record ToolsConfiguration(string? SelectedId, IReadOnlyList<string> Enabled);

public sealed record UiConfiguration(string Theme);
