using System.Text;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// Station DataMan RS-232 serial trigger (Setup Tool Custom Commands):
/// ON <c>+</c> + CR, payload until CR, then OFF <c>-</c> + CR.
/// Stays in this plugin; HMI core does not send serial frames.
/// </summary>
internal static class DataManProtocol
{
    public const byte CarriageReturn = 0x0D;

    public static readonly byte[] TriggerOn = [(byte)'+', CarriageReturn];

    public static readonly byte[] TriggerOff = [(byte)'-', CarriageReturn];

    public static readonly Encoding Text = Encoding.ASCII;

    public static string Normalize(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload.Trim('\r', '\n', '\0', ' ', '\t');
    }
}
