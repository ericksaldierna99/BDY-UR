namespace UrHmi.Tools.Abstractions;

/// <summary>
/// Saved Screwing Database torque/angle for one DataMan SN, screws 1–17.
/// Missing cells are 0. Depth is not part of Complete Wip.
/// </summary>
public interface IScrewingMeasurements
{
    IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber);
}
