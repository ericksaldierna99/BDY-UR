namespace UrHmi.Domain.Process;

/// <summary>
/// Pixel positions on the 1024×477 PCB photo for screws 1–17.
/// Left/Top are ellipse origins for a 44×44 marker.
/// </summary>
public static class ScrewOverlayLayout
{
    public const int Count = 17;
    public const double DesignWidth = 1024;
    public const double DesignHeight = 477;
    public const double Diameter = 44;

    private static readonly (double X, double Y)[] Centers =
    [
        (223.5, 178.4),
        (329.6, 239.5),
        (439.8, 178.4),
        (550.9, 239.3),
        (329.8, 178.6),
        (224.4, 239.6),
        (551.2, 178.5),
        (439.7, 239.6),
        (624.6, 267.2),
        (812.6, 182.0),
        (624.6, 222.5),
        (624.4, 178.5),
        (697.6, 178.5),
        (750.8, 178.5),
        (329.1, 134.1),
        (813.1, 246.7),
        (813.1, 133.1)
    ];

    public static (double Left, double Top) TopLeft(int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, Count);
        var (x, y) = Centers[number - 1];
        var radius = Diameter / 2;
        return (x - radius, y - radius);
    }
}
