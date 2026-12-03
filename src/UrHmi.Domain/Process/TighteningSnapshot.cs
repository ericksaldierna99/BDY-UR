namespace UrHmi.Domain.Process;

/// <summary>
/// Latest torque / angle / depth from the active tool plugin.
/// Core never names a concrete tool type; plugins map into this record.
/// </summary>
public sealed record TighteningSnapshot(
    ChannelHealth Channel,
    TimedValue<double> TorqueNm,
    TimedValue<double> AngleDeg,
    TimedValue<double> DepthMm)
{
    public const string ChannelId = "tightening";

    public static TighteningSnapshot Unavailable() =>
        new(
            ChannelHealth.Disconnected(ChannelId),
            TimedValue<double>.Unavailable(),
            TimedValue<double>.Unavailable(),
            TimedValue<double>.Unavailable());
}
