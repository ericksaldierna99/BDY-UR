using System.Text;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// DataMan Telnet (TCP 23): write <c>||&gt;TRIGGER ON</c> then CR LF.
/// Reply may be CR LF, LF, or unterminated; the reader stops on LF or timeout and strips command echo.
/// Stays in this plugin; HMI core does not open sockets. Do not send native <c>T</c> or serial <c>+</c>/<c>-</c>.
/// </summary>
internal static class DataManProtocol
{
    public const byte CarriageReturn = 0x0D;

    public const byte LineFeed = 0x0A;

    public static readonly byte[] Trigger = "||>TRIGGER ON\r\n"u8.ToArray();

    public static readonly Encoding Text = Encoding.ASCII;

    public static string Normalize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload.Trim('\r', '\n', '\0', ' ', '\t');
    }

    public static string ExtractSerial(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        foreach (var line in payload.Split(['\r', '\n'], StringSplitOptions.None))
        {
            var trimmed = StripLeadingEcho(Normalize(line));
            if (trimmed.Length == 0 || IsCommandEcho(trimmed))
            {
                continue;
            }

            return trimmed;
        }

        return string.Empty;
    }

    public static bool IsCommandEcho(string line)
    {
        var trimmed = StripLeadingEcho(Normalize(line));
        return trimmed.Length == 0
            || trimmed.Equals("TRIGGER ON", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("TRIGGER OFF", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("TRIGGER", StringComparison.OrdinalIgnoreCase);
    }

    private static string StripLeadingEcho(string value)
    {
        ReadOnlySpan<string> prefixes =
        [
            "||>TRIGGER ON",
            "||>TRIGGER OFF",
            "||>TRIGGER",
            "TRIGGER ON",
            "TRIGGER OFF"
        ];

        var remaining = value;
        foreach (var prefix in prefixes)
        {
            if (remaining.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                remaining = remaining[prefix.Length..].Trim('\r', '\n', '\0', ' ', '\t');
            }
        }

        if (remaining.StartsWith("||>", StringComparison.Ordinal))
        {
            remaining = remaining[3..].Trim('\r', '\n', '\0', ' ', '\t');
        }

        return remaining;
    }
}
