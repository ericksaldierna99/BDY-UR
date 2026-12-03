namespace UrHmi.Domain.Process;

/// <summary>
/// One global pass window for every PCB screw. Torque, angle, and depth
/// must all fall in range for a green overlay result.
/// </summary>
public sealed record ScrewLimits(
    double TorqueNmMin,
    double TorqueNmMax,
    double AngleDegMin,
    double AngleDegMax,
    double DepthMmMin,
    double DepthMmMax)
{
    public static ScrewLimits CreateDefault() =>
        new(
            TorqueNmMin: 0,
            TorqueNmMax: 10,
            AngleDegMin: 0,
            AngleDegMax: 360,
            DepthMmMin: 0,
            DepthMmMax: 20);

    public bool AllInRange(double torqueNm, double angleDeg, double depthMm) =>
        InRange(torqueNm, TorqueNmMin, TorqueNmMax)
        && InRange(angleDeg, AngleDegMin, AngleDegMax)
        && InRange(depthMm, DepthMmMin, DepthMmMax);

    private static bool InRange(double value, double min, double max) =>
        value >= min && value <= max;
}
