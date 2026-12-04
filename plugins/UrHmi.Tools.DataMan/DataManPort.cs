namespace UrHmi.Tools.DataMan;

/// <summary>
/// Win32 serial device path and Open() error mapping. Device Manager listing COM3
/// is not the same as this process successfully calling <c>SerialPort.Open()</c>.
/// </summary>
internal static class DataManPort
{
    public static string ToDevicePath(string portName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(portName);
        var name = portName.Trim();
        if (name.StartsWith(@"\\.\", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("/dev/", StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        return @"\\.\" + name;
    }

    public static string DescribeOpenFailure(string portName, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(portName);
        ArgumentNullException.ThrowIfNull(exception);
        var path = ToDevicePath(portName);
        return exception switch
        {
            UnauthorizedAccessException =>
                $"{portName} is in use or access was denied ({path}). Close DataMan Setup Tool or any other app holding the port. Device Manager listing {portName} does not mean this process opened it.",
            FileNotFoundException or DirectoryNotFoundException =>
                $"{portName} was not found for this process ({path}). Device Manager can still list it.",
            ArgumentException =>
                $"{portName} ({path}) is not a usable serial name: {exception.Message}",
            PlatformNotSupportedException =>
                $"Windows SerialPort implementation was not loaded for {portName}: {exception.Message}",
            DllNotFoundException or TypeLoadException =>
                $"Serial native runtime is missing for {portName}: {exception.Message}",
            IOException =>
                $"{portName} ({path}) open failed: {exception.Message}",
            InvalidOperationException =>
                $"{portName} ({path}) is not open in this process: {exception.Message}",
            _ => $"{portName} ({path}) open failed ({exception.GetType().Name}): {exception.Message}"
        };
    }
}
