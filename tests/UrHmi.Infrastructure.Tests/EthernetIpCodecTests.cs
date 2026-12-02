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
