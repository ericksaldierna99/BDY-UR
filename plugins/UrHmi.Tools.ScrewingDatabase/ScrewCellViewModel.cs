using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UrHmi.Tools.ScrewingDatabase;

public sealed partial class ScrewCellViewModel : ObservableObject
{
    [ObservableProperty]
    private string _torqueText = string.Empty;

    [ObservableProperty]
    private string _angleText = string.Empty;

    [ObservableProperty]
    private string _depthText = string.Empty;

    public bool HasResult { get; private set; }

    public double? TorqueNm { get; private set; }

    public double? AngleDeg { get; private set; }

    public double? DepthMm { get; private set; }

    public void Apply(double torqueNm, double angleDeg, double depthMm)
    {
        TorqueNm = torqueNm;
        AngleDeg = angleDeg;
        DepthMm = depthMm;
        HasResult = true;
        TorqueText = Format(torqueNm, "0.00") + " Nm";
        AngleText = Format(angleDeg, "0.##") + " °";
        DepthText = Format(depthMm, "0.00") + " mm";
    }

    private static string Format(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);
}
