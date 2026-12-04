using System.Text;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// Typical DataMan RS-232: native trigger <c>T</c> + CR, payload until CR.
/// Stays in this plugin; HMI core does not send serial frames.
/// </summary>
internal static class DataManProtocol
{
    public const byte CarriageReturn = 0x0D;

    public static readonly byte[] NativeTrigger = [(byte)'T', CarriageReturn];

    public static readonly Encoding Text = Encoding.ASCII;

    public static string Normalize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload.Trim('\r', '\n', '\0', ' ', '\t');
    }
}
