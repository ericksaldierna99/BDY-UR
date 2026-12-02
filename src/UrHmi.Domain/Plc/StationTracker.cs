using System.Globalization;

namespace UrHmi.Domain.Plc;

/// <summary>
/// CompactLogix <c>ROBOT_HMI_TRACKER</c> codes shown on Dashboard Station status.
/// </summary>
public static class StationTracker
{
    public const string Hint =
        "Ready to start · Waiting on unit · Taking Image · Picking Bolt · Moving to Bolt · Driving · Cycle Complete";

    public static string Format(object? value)
    {
        if (!TryInt(value, out var code))
        {
            return "—";
        }

        return code switch
        {
            0 => "Ready to start",
            1 => "Waiting on unit",
            2 => "Taking Image",
            3 => "Picking Bolt",
            4 => "Moving to Bolt",
            5 => "Driving",
            6 => "Cycle Complete",
            _ => code.ToString(CultureInfo.InvariantCulture)
        };
    }

    public static bool TryInt(object? value, out int code)
    {
        switch (value)
        {
            case int n:
                code = n;
                return true;
            case short n:
                code = n;
                return true;
            case long n when n is >= int.MinValue and <= int.MaxValue:
                code = (int)n;
                return true;
            case sbyte n:
                code = n;
                return true;
            case byte n:
                code = n;
                return true;
            case string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed):
                code = parsed;
                return true;
            case bool:
                code = 0;
                return false;
            case null:
                code = 0;
                return false;
            default:
                try
                {
                    code = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    return true;
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
                {
                    code = 0;
                    return false;
                }
        }
    }
}
