namespace UrHmi.Infrastructure.Plc;

internal enum CipDataType
{
    Bool,
    Sint,
    Int,
    Dint,
    Real
}

internal static class CipDataTypes
{
    public static bool TryParse(string? name, out CipDataType type)
    {
        switch ((name ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "BOOL":
                type = CipDataType.Bool;
                return true;
            case "SINT":
                type = CipDataType.Sint;
                return true;
            case "INT":
                type = CipDataType.Int;
                return true;
            case "DINT":
                type = CipDataType.Dint;
                return true;
            case "REAL":
                type = CipDataType.Real;
                return true;
            default:
                type = default;
                return false;
        }
    }

    public static ushort ToCipCode(CipDataType type) => type switch
    {
        CipDataType.Bool => EthernetIpProtocol.TypeBool,
        CipDataType.Sint => EthernetIpProtocol.TypeSint,
        CipDataType.Int => EthernetIpProtocol.TypeInt,
        CipDataType.Dint => EthernetIpProtocol.TypeDint,
        CipDataType.Real => EthernetIpProtocol.TypeReal,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported CIP type.")
    };

    public static CipDataType FromCipCode(ushort code) => code switch
    {
        EthernetIpProtocol.TypeBool => CipDataType.Bool,
        EthernetIpProtocol.TypeSint => CipDataType.Sint,
        EthernetIpProtocol.TypeInt => CipDataType.Int,
        EthernetIpProtocol.TypeDint => CipDataType.Dint,
        EthernetIpProtocol.TypeReal => CipDataType.Real,
        _ => throw new InvalidOperationException($"Unsupported CIP type code 0x{code:X4}.")
    };

    public static int ElementSize(CipDataType type) => type switch
    {
        CipDataType.Bool or CipDataType.Sint => 1,
        CipDataType.Int => 2,
        CipDataType.Dint or CipDataType.Real => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported CIP type.")
    };
}
