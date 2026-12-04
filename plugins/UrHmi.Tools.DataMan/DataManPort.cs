using System.Globalization;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// SerialPort.PortName mapping and Open() error text. Device Manager listing COM3
/// is not the same as this process successfully calling <c>SerialPort.Open()</c>.
/// .NET System.IO.Ports on Windows accepts COM1–COM9 as <c>COM3</c>; only COM10+
/// uses the <c>\\.\COMx</c> prefix.
/// </summary>
internal static class DataManPort
{
    public static string ToSerialPortName(string portName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(portName);
        var name = portName.Trim();
        if (name.StartsWith(@"\\.\", StringComparison.OrdinalIgnoreCase))
        {
            name = name[4..];
        }

        if (TryGetComNumber(name, out var number) && number >= 10)
        {
            return @"\\.\" + name.ToUpperInvariant();
        }

        return name.ToUpperInvariant();
    }

    public static string DescribeOpenFailure(string portName, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(portName);
        ArgumentNullException.ThrowIfNull(exception);
        var serialName = ToSerialPortName(portName);
        return exception switch
        {
            UnauthorizedAccessException =>
                $"{serialName} is in use or access was denied. Close DataMan Setup Tool or any other app holding the port. Device Manager listing {serialName} does not mean this process opened it.",
            FileNotFoundException or DirectoryNotFoundException =>
                $"{serialName} was not found for this process. Device Manager can still list it.",
            ArgumentException =>
                $"{serialName} is not a usable serial name: {exception.Message}",
            PlatformNotSupportedException =>
                $"Windows SerialPort implementation was not loaded for {serialName}: {exception.Message}",
            DllNotFoundException or TypeLoadException =>
                $"Serial native runtime is missing for {serialName}: {exception.Message}",
            IOException =>
                $"{serialName} open failed: {exception.Message}",
            InvalidOperationException =>
                $"{serialName} is not open in this process: {exception.Message}",
            _ => $"{serialName} open failed ({exception.GetType().Name}): {exception.Message}"
        };
    }

    private static bool TryGetComNumber(string portName, out int number)
    {
        number = 0;
        if (!portName.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
            || portName.Length < 4)
        {
            return false;
        }

        return int.TryParse(portName.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out number)
            && number > 0;
    }
}
