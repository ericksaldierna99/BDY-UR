namespace UrHmi.Infrastructure.Plc;

internal static class EthernetIpProtocol
{
    public const int EncapsulationHeaderSize = 24;
    public const int DefaultPort = 44818;

    public const ushort RegisterSession = 0x0065;
    public const ushort UnRegisterSession = 0x0066;
    public const ushort SendRrData = 0x006F;

    public const ushort NullAddressItem = 0x0000;
    public const ushort UnconnectedDataItem = 0x00B2;

    public const byte ServiceReadTag = 0x4C;
    public const byte ServiceWriteTag = 0x4D;
    public const byte ServiceUnconnectedSend = 0x52;
    public const byte ServiceReadTagReply = 0xCC;
    public const byte ServiceWriteTagReply = 0xCD;
    public const byte ServiceUnconnectedSendReply = 0xD2;

    public const byte CipClassConnectionManager = 0x06;
    public const byte SegmentClass = 0x20;
    public const byte SegmentInstance = 0x24;
    public const byte SegmentAnsiSymbol = 0x91;
    public const byte BackplanePort = 0x01;

    public const byte StatusSuccess = 0x00;
    public const byte StatusPathSegmentError = 0x04;
    public const byte StatusPathDestinationUnknown = 0x05;
    public const byte StatusPartialTransfer = 0x06;
    public const byte StatusNotEnoughData = 0x13;
    public const byte StatusTooMuchData = 0x15;
    public const byte StatusObjectDoesNotExist = 0x16;
    public const byte StatusVendorSpecific = 0xFF;

    public const ushort ExtSymbolDoesNotExist = 0x2105;

    public const ushort TypeBool = 0xC1;
    public const ushort TypeSint = 0xC2;
    public const ushort TypeInt = 0xC3;
    public const ushort TypeDint = 0xC4;
    public const ushort TypeReal = 0xCA;
}
