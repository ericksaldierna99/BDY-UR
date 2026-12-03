using UrHmi.Domain.Robot;

namespace UrHmi.Domain.Process;

/// <summary>
/// Fallback Home pose when jog Position <see cref="ProcessConfiguration.HomeSlot"/> is empty.
/// Joints are preferred (movej); otherwise TCP (movel).
/// </summary>
public sealed record HomePose(JointPose? Joints, TcpPose? Tcp)
{
    public static HomePose Empty { get; } = new(null, null);

    public bool HasPose => Joints is not null || Tcp is not null;
}
