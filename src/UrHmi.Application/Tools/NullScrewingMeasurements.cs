using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class NullScrewingMeasurements : IScrewingMeasurements
{
    public static readonly NullScrewingMeasurements Instance = new();

    public IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber)
    {
        _ = serialNumber;
        return Empty;
    }

    internal static readonly IReadOnlyList<(double TorqueNm, double AngleDeg)> Empty =
        Enumerable.Repeat((0d, 0d), ScrewOverlayLayout.Count).ToArray();
}
