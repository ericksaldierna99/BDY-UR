namespace UrHmi.Domain.Process;

/// <summary>
/// Latest serial number from the barcode tool plugin.
/// Core never names a concrete scanner type; plugins map into this record.
/// </summary>
public sealed record BarcodeSnapshot(
    ChannelHealth Channel,
    TimedValue<string> SerialNumber)
{
    public const string ChannelId = "barcode";

    public static BarcodeSnapshot Unavailable() =>
        new(ChannelHealth.Disconnected(ChannelId), TimedValue<string>.Unavailable());
}
