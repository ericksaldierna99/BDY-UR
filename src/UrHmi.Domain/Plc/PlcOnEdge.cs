using System.Globalization;

namespace UrHmi.Domain.Plc;

/// <summary>
/// CompactLogix BOOL (and 0/1 DINT) rising edge. CIP BOOL reads as bool;
/// DINT triggers still work if a tag was mapped that way.
/// </summary>
public static class PlcOnEdge
{
    public static bool IsRising(object? previous, object? current) =>
        previous is not null && !IsOn(previous) && IsOn(current);

    public static bool IsOn(object? value) =>
        value switch
        {
            null => false,
            bool flag => flag,
            string text => bool.TryParse(text, out var flag) && flag
                || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                    && number != 0,
            IConvertible convertible => ConvertibleOn(convertible),
            _ => false
        };

    private static bool ConvertibleOn(IConvertible convertible)
    {
        try
        {
            return convertible.GetTypeCode() switch
            {
                TypeCode.Boolean => convertible.ToBoolean(CultureInfo.InvariantCulture),
                TypeCode.String => IsOn(convertible.ToString(CultureInfo.InvariantCulture)),
                TypeCode.Empty or TypeCode.DBNull => false,
                _ => convertible.ToInt64(CultureInfo.InvariantCulture) != 0
            };
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return false;
        }
    }
}
