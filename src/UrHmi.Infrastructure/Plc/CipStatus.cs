using System.Buffers.Binary;

namespace UrHmi.Infrastructure.Plc;

internal static class CipStatus
{
    public static bool IsTagNotFound(byte status, ReadOnlySpan<byte> additionalStatus) =>
        status is EthernetIpProtocol.StatusPathSegmentError
            or EthernetIpProtocol.StatusPathDestinationUnknown
            or EthernetIpProtocol.StatusObjectDoesNotExist
        || (status == EthernetIpProtocol.StatusVendorSpecific
            && HasExtended(additionalStatus, EthernetIpProtocol.ExtSymbolDoesNotExist));

    public static string DescribeWrite(string cipTag, CipServiceResult result) =>
        Describe(cipTag, "write", result);

    public static string DescribeRead(string cipTag, CipServiceResult result) =>
        Describe(cipTag, "read", result);

    private static string Describe(string cipTag, string operation, CipServiceResult result)
    {
        if (IsTagNotFound(result.Status, result.AdditionalStatus))
        {
            return $"CIP tag '{cipTag}' not found (status 0x{result.Status:X2}). Create it on the CompactLogix or remap plc.tagMap.";
        }

        var extra = result.AdditionalStatus.Length >= 2
            ? $" ext 0x{BinaryPrimitives.ReadUInt16LittleEndian(result.AdditionalStatus):X4}"
            : string.Empty;
        return $"CIP {operation} of {cipTag} failed with status 0x{result.Status:X2}{extra}.";
    }

    private static bool HasExtended(ReadOnlySpan<byte> additionalStatus, ushort code) =>
        additionalStatus.Length >= 2
        && BinaryPrimitives.ReadUInt16LittleEndian(additionalStatus) == code;
}
