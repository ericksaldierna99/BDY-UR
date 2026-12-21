namespace UrHmi.Domain.Plc;

/// <summary>
/// Stable HMI logical keys. CompactLogix CIP tag names live in JSON, not here.
/// </summary>
public static class PlcLogicalKeys
{
    public const string ButtonStart = "button.start";
    public const string ButtonStop = "button.stop";
    public const string ButtonReset = "button.reset";

    public const string ProcessRunning = "process.running";
    public const string ProcessFaulted = "process.faulted";
    public const string ProcessReady = "process.ready";
    public const string ProcessTracker = "process.tracker";
    public const string ProcessBolt = "process.bolt";

    public const string ScannerTrigger = "scanner.trigger";
    public const string ScannerUnitReady = "scanner.unitReady";
    public const string ScannerUnitNotReady = "scanner.unitNotReady";
}
