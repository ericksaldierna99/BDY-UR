namespace UrHmi.Domain.Plc;

public sealed record PlcTagMap(
    IReadOnlyList<PlcTagBinding> Reads,
    IReadOnlyList<PlcTagBinding> Writes)
{
    public const int ScannerUnitReadyPulseMs = 3000;

    public static PlcTagMap Placeholder { get; } = new(
        Reads:
        [
            new PlcTagBinding(PlcLogicalKeys.ProcessRunning, "Hmi_StsRunning", "BOOL"),
            new PlcTagBinding(PlcLogicalKeys.ProcessFaulted, "Hmi_StsFaulted", "BOOL"),
            new PlcTagBinding(PlcLogicalKeys.ProcessReady, "Hmi_StsReady", "BOOL"),
            new PlcTagBinding(PlcLogicalKeys.ProcessTracker, "ROBOT_HMI_TRACKER", "DINT"),
            new PlcTagBinding(PlcLogicalKeys.ProcessBolt, "HMI_BOLT_TRACKER", "DINT"),
            new PlcTagBinding(PlcLogicalKeys.ScannerTrigger, "HMI_TriggerScanner", "BOOL")
        ],
        Writes:
        [
            new PlcTagBinding(PlcLogicalKeys.ButtonStart, "Hmi_CmdStart", "BOOL", PulseMs: 200),
            new PlcTagBinding(PlcLogicalKeys.ButtonStop, "Hmi_CmdStop", "BOOL", PulseMs: 200),
            new PlcTagBinding(PlcLogicalKeys.ButtonReset, "Hmi_CmdReset", "BOOL", PulseMs: 200),
            new PlcTagBinding(PlcLogicalKeys.ScannerUnitReady, "HMI_UnitReady", "BOOL", PulseMs: ScannerUnitReadyPulseMs),
            new PlcTagBinding(PlcLogicalKeys.ScannerUnitNotReady, "HMI_UnitNotReady", "BOOL", PulseMs: 200)
        ]);

    public static PlcTagMap Empty { get; } = new([], []);

    public PlcTagBinding? FindRead(string key) =>
        Reads.FirstOrDefault(binding => string.Equals(binding.Key, key, StringComparison.Ordinal));

    public PlcTagBinding? FindWrite(string key) =>
        Writes.FirstOrDefault(binding => string.Equals(binding.Key, key, StringComparison.Ordinal));
}
