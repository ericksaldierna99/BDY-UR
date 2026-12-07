using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace UrHmi.Tools.DataMan;

public sealed record DataManConfiguration(
    string ToolModel,
    string Host,
    int Port,
    int ReadTimeoutMs,
    int ConnectTimeoutMs)
{
    public const string DefaultToolModel = "DM80-D2A48A";
    public const string DefaultHost = "192.168.111.6";
    public const int DefaultPort = 23;
    public const int DefaultReadTimeoutMs = 2000;
    public const int DefaultConnectTimeoutMs = 2000;
    public const string FileName = "dataman.json";

    private static readonly Regex HostName = new(
        "^[A-Za-z0-9](?:[A-Za-z0-9.-]{0,251}[A-Za-z0-9])?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static DataManConfiguration CreateDefault() =>
        new(
            DefaultToolModel,
            DefaultHost,
            DefaultPort,
            DefaultReadTimeoutMs,
            DefaultConnectTimeoutMs);

    public static bool IsValidHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return true;
        }

        var trimmed = host.Trim();
        if (LooksLikeComPort(trimmed))
        {
            return false;
        }

        return IPAddress.TryParse(trimmed, out _) || HostName.IsMatch(trimmed);
    }

    public static bool IsValidPort(int port) => port is >= 1 and <= 65535;

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(ToolModel))
        {
            errors.Add("toolModel is required.");
        }

        if (!IsValidHost(Host))
        {
            errors.Add("tcp.host must be empty, an IP, or a host name — not a COM port.");
        }

        if (!IsValidPort(Port))
        {
            errors.Add("tcp.port must be between 1 and 65535.");
        }

        if (ReadTimeoutMs <= 0)
        {
            errors.Add("tcp.readTimeoutMs must be greater than 0.");
        }

        if (ConnectTimeoutMs <= 0)
        {
            errors.Add("tcp.connectTimeoutMs must be greater than 0.");
        }

        return errors;
    }

    public string EndpointDisplay =>
        string.IsNullOrWhiteSpace(Host)
            ? $"(not set):{Port.ToString(CultureInfo.InvariantCulture)}"
            : $"{Host.Trim()}:{Port.ToString(CultureInfo.InvariantCulture)}";

    private static bool LooksLikeComPort(string value) =>
        value.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
        && value.Length > 3
        && int.TryParse(value.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        && number > 0;
}
