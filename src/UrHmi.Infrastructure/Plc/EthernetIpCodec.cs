using System.Buffers.Binary;
using System.Text;

namespace UrHmi.Infrastructure.Plc;

internal readonly record struct EncapsulationHeader(
    ushort Command,
    ushort Length,
    uint SessionHandle,
    uint Status,
    ulong SenderContext,
    uint Options);

internal readonly record struct CipServiceResult(
    byte Service,
    byte Status,
    byte[] AdditionalStatus,
    byte[] Data);

internal static class EthernetIpCodec
{
    public static byte[] PackHeader(EncapsulationHeader header)
    {
        var buffer = new byte[EthernetIpProtocol.EncapsulationHeaderSize];
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(0, 2), header.Command);
        BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(2, 2), header.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4, 4), header.SessionHandle);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(8, 4), header.Status);
        BinaryPrimitives.WriteUInt64LittleEndian(buffer.AsSpan(12, 8), header.SenderContext);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(20, 4), header.Options);
        return buffer;
    }

    public static EncapsulationHeader ParseHeader(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length < EthernetIpProtocol.EncapsulationHeaderSize)
        {
            throw new InvalidOperationException("EtherNet/IP encapsulation header is truncated.");
        }

        return new EncapsulationHeader(
            BinaryPrimitives.ReadUInt16LittleEndian(buffer[..2]),
            BinaryPrimitives.ReadUInt16LittleEndian(buffer.Slice(2, 2)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(4, 4)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(8, 4)),
            BinaryPrimitives.ReadUInt64LittleEndian(buffer.Slice(12, 8)),
            BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(20, 4)));
    }

    public static byte[] PackRegisterSession(ulong senderContext)
    {
        var header = new EncapsulationHeader(
            EthernetIpProtocol.RegisterSession,
            Length: 4,
            SessionHandle: 0,
            Status: 0,
            senderContext,
            Options: 0);
        var packet = new byte[EthernetIpProtocol.EncapsulationHeaderSize + 4];
        PackHeader(header).CopyTo(packet, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(24, 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(26, 2), 0);
        return packet;
    }

    public static byte[] PackUnRegisterSession(uint sessionHandle, ulong senderContext)
    {
        return PackHeader(new EncapsulationHeader(
            EthernetIpProtocol.UnRegisterSession,
            Length: 0,
            sessionHandle,
            Status: 0,
            senderContext,
            Options: 0));
    }

    public static byte[] PackSendRrData(uint sessionHandle, ulong senderContext, ReadOnlySpan<byte> cipMessage)
    {
        var itemBytes = 16 + cipMessage.Length;
        var packet = new byte[EthernetIpProtocol.EncapsulationHeaderSize + itemBytes];
        PackHeader(new EncapsulationHeader(
            EthernetIpProtocol.SendRrData,
            (ushort)itemBytes,
            sessionHandle,
            Status: 0,
            senderContext,
            Options: 0)).CopyTo(packet, 0);

        var payload = packet.AsSpan(EthernetIpProtocol.EncapsulationHeaderSize);
        BinaryPrimitives.WriteUInt32LittleEndian(payload[..4], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(4, 2), 5);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(6, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(8, 2), EthernetIpProtocol.NullAddressItem);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(10, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(12, 2), EthernetIpProtocol.UnconnectedDataItem);
        BinaryPrimitives.WriteUInt16LittleEndian(payload.Slice(14, 2), (ushort)cipMessage.Length);
        cipMessage.CopyTo(payload[16..]);
        return packet;
    }

    public static byte[] ParseSendRrDataCip(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 8)
        {
            throw new InvalidOperationException("SendRRData payload is truncated.");
        }

        var offset = 6;
        var itemCount = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, 2));
        offset += 2;
        for (var i = 0; i < itemCount; i++)
        {
            if (offset + 4 > payload.Length)
            {
                throw new InvalidOperationException("SendRRData item header is truncated.");
            }

            var type = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset, 2));
            var length = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(offset + 2, 2));
            offset += 4;
            if (offset + length > payload.Length)
            {
                throw new InvalidOperationException("SendRRData item data is truncated.");
            }

            if (type == EthernetIpProtocol.UnconnectedDataItem)
            {
                return payload.Slice(offset, length).ToArray();
            }

            offset += length;
        }

        throw new InvalidOperationException("SendRRData response has no unconnected CIP data item.");
    }

    public static byte[] PackAnsiSymbolPath(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        var name = Encoding.ASCII.GetBytes(tag);
        var padded = name.Length % 2 == 1;
        var path = new byte[2 + name.Length + (padded ? 1 : 0)];
        path[0] = EthernetIpProtocol.SegmentAnsiSymbol;
        path[1] = (byte)name.Length;
        name.CopyTo(path, 2);
        return path;
    }

    public static byte[] PackReadTag(string tag, ushort elementCount)
    {
        var path = PackAnsiSymbolPath(tag);
        if (path.Length % 2 != 0)
        {
            throw new InvalidOperationException("CIP ANSI path must be word-aligned.");
        }

        var request = new byte[2 + path.Length + 2];
        request[0] = EthernetIpProtocol.ServiceReadTag;
        request[1] = (byte)(path.Length / 2);
        path.CopyTo(request, 2);
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(2 + path.Length, 2), elementCount);
        return request;
    }

    public static byte[] PackWriteTag(string tag, CipDataType type, ReadOnlySpan<byte> data, ushort elementCount)
    {
        var path = PackAnsiSymbolPath(tag);
        if (path.Length % 2 != 0)
        {
            throw new InvalidOperationException("CIP ANSI path must be word-aligned.");
        }

        var expected = CipDataTypes.ElementSize(type) * Math.Max((int)elementCount, 1);
        if (data.Length != expected)
        {
            throw new InvalidOperationException(
                $"CIP Write Tag {type} payload is {data.Length} byte(s); expected {expected} (BOOL is 1 byte, not a DINT).");
        }

        var request = new byte[2 + path.Length + 4 + data.Length];
        request[0] = EthernetIpProtocol.ServiceWriteTag;
        request[1] = (byte)(path.Length / 2);
        path.CopyTo(request, 2);
        var cursor = 2 + path.Length;
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(cursor, 2), CipDataTypes.ToCipCode(type));
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(cursor + 2, 2), elementCount);
        data.CopyTo(request.AsSpan(cursor + 4));
        return request;
    }

    public static byte[] PackUnconnectedSend(ReadOnlySpan<byte> embedded, byte slot)
    {
        var pad = embedded.Length % 2 == 1;
        var request = new byte[10 + embedded.Length + (pad ? 1 : 0) + 4];
        request[0] = EthernetIpProtocol.ServiceUnconnectedSend;
        request[1] = 2;
        request[2] = EthernetIpProtocol.SegmentClass;
        request[3] = EthernetIpProtocol.CipClassConnectionManager;
        request[4] = EthernetIpProtocol.SegmentInstance;
        request[5] = 1;
        request[6] = 0x07;
        request[7] = 0xE9;
        BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(8, 2), (ushort)embedded.Length);
        embedded.CopyTo(request.AsSpan(10));
        var routeOffset = 10 + embedded.Length + (pad ? 1 : 0);
        request[routeOffset] = 1;
        request[routeOffset + 1] = 0;
        request[routeOffset + 2] = EthernetIpProtocol.BackplanePort;
        request[routeOffset + 3] = slot;
        return request;
    }

    public static CipServiceResult ParseCipService(ReadOnlySpan<byte> message)
    {
        if (message.Length < 4)
        {
            throw new InvalidOperationException("CIP service response is truncated.");
        }

        var service = message[0];
        var status = message[2];
        var additionalWords = message[3];
        var additionalBytes = additionalWords * 2;
        if (message.Length < 4 + additionalBytes)
        {
            throw new InvalidOperationException("CIP additional status is truncated.");
        }

        var additional = message.Slice(4, additionalBytes).ToArray();
        var data = message[(4 + additionalBytes)..].ToArray();
        return new CipServiceResult(service, status, additional, data);
    }

    public static CipServiceResult UnwrapUnconnectedSend(CipServiceResult outer)
    {
        if (outer.Service != EthernetIpProtocol.ServiceUnconnectedSendReply)
        {
            return outer;
        }

        if (outer.Status != EthernetIpProtocol.StatusSuccess)
        {
            throw new InvalidOperationException($"CIP Unconnected Send failed with status 0x{outer.Status:X2}.");
        }

        return ParseCipService(outer.Data);
    }

    public static object DecodeReadTagData(ReadOnlySpan<byte> data, CipDataType expectedType)
    {
        if (data.Length < 2)
        {
            throw new InvalidOperationException("CIP Read Tag response has no type.");
        }

        var typeCode = BinaryPrimitives.ReadUInt16LittleEndian(data);
        var actual = CipDataTypes.FromCipCode(typeCode);
        if (actual != expectedType)
        {
            if (IsInteger(actual) && IsInteger(expectedType))
            {
                return Convert.ToInt32(DecodeValue(actual, data[2..]), System.Globalization.CultureInfo.InvariantCulture);
            }

            throw new InvalidOperationException($"CIP Read Tag returned type {actual} instead of {expectedType}.");
        }

        return DecodeValue(expectedType, data[2..]);
    }

    public static object DecodeValue(CipDataType type, ReadOnlySpan<byte> data)
    {
        var size = CipDataTypes.ElementSize(type);
        if (data.Length < size)
        {
            throw new InvalidOperationException($"CIP {type} payload is truncated.");
        }

        return type switch
        {
            CipDataType.Bool => data[0] != 0,
            CipDataType.Sint => (sbyte)data[0],
            CipDataType.Int => BinaryPrimitives.ReadInt16LittleEndian(data),
            CipDataType.Dint => BinaryPrimitives.ReadInt32LittleEndian(data),
            CipDataType.Real => BinaryPrimitives.ReadSingleLittleEndian(data),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported CIP type.")
        };
    }

    public static byte[] EncodeValue(CipDataType type, object? value)
    {
        return type switch
        {
            CipDataType.Bool => [(byte)(ToBool(value) ? 0xFF : 0x00)],
            CipDataType.Sint => [(byte)Convert.ToSByte(value, System.Globalization.CultureInfo.InvariantCulture)],
            CipDataType.Int => EncodeInt16(Convert.ToInt16(value, System.Globalization.CultureInfo.InvariantCulture)),
            CipDataType.Dint => EncodeInt32(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)),
            CipDataType.Real => EncodeSingle(Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture)),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported CIP type.")
        };
    }

    public static string DecodeAnsiSymbol(ReadOnlySpan<byte> path)
    {
        if (path.Length < 2 || path[0] != EthernetIpProtocol.SegmentAnsiSymbol)
        {
            throw new InvalidOperationException("CIP path is not an ANSI extended symbol.");
        }

        var length = path[1];
        if (path.Length < 2 + length)
        {
            throw new InvalidOperationException("CIP ANSI symbol is truncated.");
        }

        return Encoding.ASCII.GetString(path.Slice(2, length));
    }

    private static bool IsInteger(CipDataType type) =>
        type is CipDataType.Sint or CipDataType.Int or CipDataType.Dint;

    private static bool ToBool(object? value) => value switch
    {
        bool flag => flag,
        byte n => n != 0,
        sbyte n => n != 0,
        int n => n != 0,
        short n => n != 0,
        string text when bool.TryParse(text, out var parsed) => parsed,
        string text when int.TryParse(text, out var number) => number != 0,
        _ => Convert.ToBoolean(value, System.Globalization.CultureInfo.InvariantCulture)
    };

    private static byte[] EncodeInt16(short value)
    {
        var buffer = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(buffer, value);
        return buffer;
    }

    private static byte[] EncodeInt32(int value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        return buffer;
    }

    private static byte[] EncodeSingle(float value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(buffer, value);
        return buffer;
    }
}
