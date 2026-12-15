namespace UrHmi.Application.Process;

/// <summary>
/// CompactLogix <c>HMI_BOLT_TRACKER</c> (<c>process.bolt</c>) rising edge that should fire a barcode scan.
/// Only 0→1. Other values, including 1→2 and a startup sample already at 1, do not scan.
/// </summary>
public static class ProcessBoltScanEdge
{
    public static bool IsRisingToOne(int? previous, int? current) =>
        previous == 0 && current == 1;
}
