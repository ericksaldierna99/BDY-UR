using System.Text.RegularExpressions;

namespace UrHmi.Tools.DataMan;

public sealed record DataManConfiguration(
    string ToolModel,
    string PortName,
    int BaudRate,
    int DataBits,
    string Parity,
    string StopBits,
    int ReadTimeoutMs)
{
    public const string DefaultToolModel = "DM80-D2A48A";
    public const string DefaultPortName = "COM3";
    public const int DefaultBaudRate = 115200;
    public const int DefaultDataBits = 8;
    public const string DefaultParity = "None";
    public const string DefaultStopBits = "One";
    public const int DefaultReadTimeoutMs = 2000;
    public const string FileName = "dataman.json";

    private static readonly Regex ComPort = new(
        "^COM[1-9][0-9]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static DataManConfiguration CreateDefault() =>
        new(
            DefaultToolModel,
            DefaultPortName,
            DefaultBaudRate,
            DefaultDataBits,
            DefaultParity,
            DefaultStopBits,
            DefaultReadTimeoutMs);

    public static bool IsValidPortName(string? portName) =>
        !string.IsNullOrWhiteSpace(portName) && ComPort.IsMatch(portName.Trim());

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(ToolModel))
        {
            errors.Add("toolModel is required.");
        }

        if (!IsValidPortName(PortName))
        {
            errors.Add("serial.portName must be a COM port such as COM3.");
        }

        if (BaudRate is < 1200 or > 921600)
        {
            errors.Add("serial.baudRate is out of range.");
        }

        if (DataBits is < 7 or > 8)
        {
            errors.Add("serial.dataBits must be 7 or 8.");
        }

        if (string.IsNullOrWhiteSpace(Parity))
        {
            errors.Add("serial.parity is required.");
        }

        if (string.IsNullOrWhiteSpace(StopBits))
        {
            errors.Add("serial.stopBits is required.");
        }

        if (ReadTimeoutMs <= 0)
        {
            errors.Add("serial.readTimeoutMs must be greater than 0.");
        }

        return errors;
    }
}
