namespace UrHmi.Domain.Configuration;

public sealed record HmiConfiguration(
    RobotConfiguration Robot,
    PlcConfiguration Plc,
    ToolsConfiguration Tools,
    UiConfiguration Ui,
    bool SafeMode = false)
{
    public const string DefaultRobotIp = "192.168.37.105";

    public const string DefaultToolsHost = "192.168.37.9";

    public static HmiConfiguration CreateDefault(bool safeMode = false) =>
        new(
            new RobotConfiguration(
                Ip: DefaultRobotIp,
                Dashboard: new DashboardChannelConfiguration(Port: 29999, StaleTimeoutMs: 2000),
                Rtde: new RtdeChannelConfiguration(Port: 30004, StaleTimeoutMs: 200, RecipeId: "default"),
                UrScript: new UrScriptChannelConfiguration(Port: 30002, FallbackPort: 30001)),
            new PlcConfiguration(
                Ip: string.Empty,
                Transport: "simulator",
                StaleTimeoutMs: 1000),
            new ToolsConfiguration(SelectedId: null, Enabled: Array.Empty<string>(), Host: DefaultToolsHost),
            new UiConfiguration(Theme: "industrial"),
            SafeMode: safeMode);
}

public sealed record RobotConfiguration(
    string Ip,
    DashboardChannelConfiguration Dashboard,
    RtdeChannelConfiguration Rtde,
    UrScriptChannelConfiguration UrScript);

public sealed record DashboardChannelConfiguration(int Port, int StaleTimeoutMs);

public sealed record RtdeChannelConfiguration(int Port, int StaleTimeoutMs, string RecipeId);

public sealed record UrScriptChannelConfiguration(int Port, int FallbackPort);

public sealed record PlcConfiguration(string Ip, string Transport, int StaleTimeoutMs);

public sealed record ToolsConfiguration(string? SelectedId, IReadOnlyList<string> Enabled, string Host = "");

public sealed record UiConfiguration(string Theme);
