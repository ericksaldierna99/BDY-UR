using System.Buffers.Binary;
using UrHmi.Infrastructure.Plc;

namespace UrHmi.Infrastructure.Tests;

public sealed class EthernetIpCodecTests
{
    [Fact]
    public void Register_session_header_is_little_endian_and_24_bytes_plus_payload()
    {
        var packet = EthernetIpCodec.PackRegisterSession(0x1122334455667788UL);
        var header = EthernetIpCodec.ParseHeader(packet);

        Assert.Equal(EthernetIpProtocol.RegisterSession, header.Command);
        Assert.Equal(4, header.Length);
        Assert.Equal(0u, header.SessionHandle);
        Assert.Equal(0x1122334455667788UL, header.SenderContext);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(24, 2)));
    }

    [Fact]
    public void Ansi_symbol_path_pads_odd_length_names()
    {
        var odd = EthernetIpCodec.PackAnsiSymbolPath("Start");
        var even = EthernetIpCodec.PackAnsiSymbolPath("Hmi_CmdStart");

        Assert.Equal(EthernetIpProtocol.SegmentAnsiSymbol, odd[0]);
        Assert.Equal(5, odd[1]);
        Assert.Equal(0, odd.Length % 2);
        Assert.Equal("Start", EthernetIpCodec.DecodeAnsiSymbol(odd));
        Assert.Equal(0, even.Length % 2);
        Assert.Equal("Hmi_CmdStart", EthernetIpCodec.DecodeAnsiSymbol(even));
    }

    [Fact]
    public void Write_tag_bool_is_one_byte_c1_not_a_dint()
    {
        var request = EthernetIpCodec.PackWriteTag(
            "Hmi_CmdStart",
            CipDataType.Bool,
            EthernetIpCodec.EncodeValue(CipDataType.Bool, true),
            1);

        Assert.Equal(EthernetIpProtocol.ServiceWriteTag, request[0]);
        Assert.Equal(7, request[1]);
        Assert.Equal("Hmi_CmdStart", EthernetIpCodec.DecodeAnsiSymbol(request.AsSpan(2, 14)));
        Assert.Equal(EthernetIpProtocol.TypeBool, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(16, 2)));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(18, 2)));
        Assert.Equal(0xFF, request[20]);
        Assert.Equal(21, request.Length);

        var dint = EthernetIpCodec.PackWriteTag(
            "Hmi_CmdStart",
            CipDataType.Dint,
            EthernetIpCodec.EncodeValue(CipDataType.Dint, 1),
            1);
        Assert.Equal(EthernetIpProtocol.TypeDint, BinaryPrimitives.ReadUInt16LittleEndian(dint.AsSpan(16, 2)));
        Assert.Equal(4, dint.Length - 20);
    }

    [Fact]
    public void Write_tag_bool_odd_symbol_is_padded_and_unconnected_send_routes_slot_0()
    {
        var write = EthernetIpCodec.PackWriteTag(
            "Start",
            CipDataType.Bool,
            EthernetIpCodec.EncodeValue(CipDataType.Bool, false),
            1);
        Assert.Equal(4, write[1]);
        Assert.Equal(15, write.Length);
        Assert.Equal(0x00, write[^1]);

        var wrapped = EthernetIpCodec.PackUnconnectedSend(write, slot: 0);
        var embeddedLength = BinaryPrimitives.ReadUInt16LittleEndian(wrapped.AsSpan(8, 2));
        Assert.Equal(write.Length, embeddedLength);
        Assert.Equal(write, wrapped.AsSpan(10, write.Length).ToArray());
        Assert.Equal(1, wrapped[^4]);
        Assert.Equal(0, wrapped[^3]);
        Assert.Equal(EthernetIpProtocol.BackplanePort, wrapped[^2]);
        Assert.Equal(0, wrapped[^1]);
        Assert.Equal(0, wrapped.Length % 2);
    }

    [Fact]
    public void Path_segment_error_is_tag_not_found()
    {
        var result = new CipServiceResult(
            EthernetIpProtocol.ServiceWriteTagReply,
            EthernetIpProtocol.StatusPathSegmentError,
            [],
            []);

        var message = CipStatus.DescribeWrite("Hmi_CmdStart", result);

        Assert.Contains("Hmi_CmdStart", message, StringComparison.Ordinal);
        Assert.Contains("not found", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0x04", message, StringComparison.Ordinal);
        Assert.DoesNotContain("failed with status", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Bool_dint_and_real_round_trip()
    {
        Assert.Equal(true, EthernetIpCodec.DecodeValue(CipDataType.Bool, EthernetIpCodec.EncodeValue(CipDataType.Bool, true)));
        Assert.Equal(false, EthernetIpCodec.DecodeValue(CipDataType.Bool, EthernetIpCodec.EncodeValue(CipDataType.Bool, false)));
        Assert.Equal(42, EthernetIpCodec.DecodeValue(CipDataType.Dint, EthernetIpCodec.EncodeValue(CipDataType.Dint, 42)));
        Assert.Equal(1.5f, EthernetIpCodec.DecodeValue(CipDataType.Real, EthernetIpCodec.EncodeValue(CipDataType.Real, 1.5f)));

        var framed = new byte[2 + 1];
        BinaryPrimitives.WriteUInt16LittleEndian(framed, EthernetIpProtocol.TypeBool);
        framed[2] = 0x00;
        Assert.Equal(false, EthernetIpCodec.DecodeReadTagData(framed, CipDataType.Bool));
    }

    [Fact]
    public void Read_tag_int_is_accepted_when_dint_is_expected()
    {
        var framed = new byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(framed, EthernetIpProtocol.TypeInt);
        BinaryPrimitives.WriteInt16LittleEndian(framed.AsSpan(2), 6);

        Assert.Equal(6, EthernetIpCodec.DecodeReadTagData(framed, CipDataType.Dint));
    }

    [Fact]
    public void Unconnected_send_wraps_read_tag_and_slot_route()
    {
        var read = EthernetIpCodec.PackReadTag("Hmi_StsRunning", 1);
        var wrapped = EthernetIpCodec.PackUnconnectedSend(read, slot: 0);

        Assert.Equal(EthernetIpProtocol.ServiceUnconnectedSend, wrapped[0]);
        Assert.Equal(EthernetIpProtocol.CipClassConnectionManager, wrapped[3]);
        Assert.Equal(read.Length, BinaryPrimitives.ReadUInt16LittleEndian(wrapped.AsSpan(8, 2)));
        Assert.Equal(EthernetIpProtocol.BackplanePort, wrapped[^2]);
        Assert.Equal(0, wrapped[^1]);
        Assert.Equal(read, wrapped.AsSpan(10, read.Length).ToArray());
    }

    [Fact]
    public void Send_rr_data_round_trips_cip_payload()
    {
        var cip = EthernetIpCodec.PackReadTag("Hmi_StsReady", 1);
        var packet = EthernetIpCodec.PackSendRrData(7, 9, cip);
        var header = EthernetIpCodec.ParseHeader(packet);

        Assert.Equal(EthernetIpProtocol.SendRrData, header.Command);
        Assert.Equal(7u, header.SessionHandle);
        var payload = packet.AsSpan(EthernetIpProtocol.EncapsulationHeaderSize);
        Assert.Equal(cip, EthernetIpCodec.ParseSendRrDataCip(payload));
    }
}
