using System.Text;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// DataMan Telnet (TCP 23): write <c>||&gt;TRIGGER OFF</c> then CR LF, read SN until CR.
/// Stays in this plugin; HMI core does not open sockets. Do not send native <c>T</c> or serial <c>+</c>/<c>-</c>.
/// </summary>
internal static class DataManProtocol
{
    public const byte CarriageReturn = 0x0D;

    public const byte LineFeed = 0x0A;

    public static readonly byte[] Trigger = "||>TRIGGER OFF\r\n"u8.ToArray();

    public static readonly Encoding Text = Encoding.ASCII;

    public static string Normalize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload.Trim('\r', '\n', '\0', ' ', '\t');
    }
}
