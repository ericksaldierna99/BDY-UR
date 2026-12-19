using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Infrastructure.Plc;

namespace UrHmi.Infrastructure.Tests;

public sealed class EthernetIpPlcChannelTests
{
    [Fact]
    public async Task Reads_process_status_and_writes_button_pulse_over_cip()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["Hmi_StsRunning"] = true;
        plc.Tags["Hmi_StsFaulted"] = false;
        plc.Tags["Hmi_StsReady"] = true;
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        var snapshots = new List<PlcSnapshot>();
        using var sub = channel.Snapshots.Subscribe(new Collector(snapshots));

        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        await channel.ReadProcessAsync();
        var write = await channel.WriteAsync(new PlcWriteRequest(
            "btn-start",
            new Dictionary<string, object?> { [PlcLogicalKeys.ButtonStart] = true }));
        await channel.DisconnectAsync();
        listener.Stop();
        await server;

        Assert.Equal(LinkState.Disconnected, channel.Health.Link);
        Assert.Equal(WriteOutcome.Accepted, write.Outcome);
        var snapshot = Assert.Single(snapshots);
        Assert.Equal(true, snapshot.Tags.Value![PlcLogicalKeys.ProcessRunning].Value);
        Assert.Equal(false, snapshot.Tags.Value[PlcLogicalKeys.ProcessFaulted].Value);
        Assert.Equal(true, snapshot.Tags.Value[PlcLogicalKeys.ProcessReady].Value);
        Assert.Equal(Freshness.Live, snapshot.Tags.Value[PlcLogicalKeys.ProcessRunning].Freshness);
        Assert.Equal(false, plc.Tags["Hmi_CmdStart"]);
        Assert.True(plc.StartPulseCount >= 1);
    }

    [Fact]
    public async Task Reads_dint_tracker_and_accepts_int_cip_type()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["ROBOT_HMI_TRACKER"] = (short)5;
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        var snapshots = new List<PlcSnapshot>();
        using var sub = channel.Snapshots.Subscribe(new Collector(snapshots));

        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        await channel.ReadProcessAsync();
        await channel.DisconnectAsync();
        listener.Stop();
        await server;

        var snapshot = Assert.Single(snapshots);
        Assert.Equal(5, snapshot.Tags.Value![PlcLogicalKeys.ProcessTracker].Value);
        Assert.Equal(Freshness.Live, snapshot.Tags.Value[PlcLogicalKeys.ProcessTracker].Freshness);
        Assert.Equal(LinkState.Disconnected, channel.Health.Link);
    }

    [Fact]
    public async Task Reads_dint_bolt_tracker()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["HMI_BOLT_TRACKER"] = 7;
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        var snapshots = new List<PlcSnapshot>();
        using var sub = channel.Snapshots.Subscribe(new Collector(snapshots));

        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        await channel.ReadProcessAsync();
        await channel.DisconnectAsync();
        listener.Stop();
        await server;

        var snapshot = Assert.Single(snapshots);
        Assert.Equal(7, snapshot.Tags.Value![PlcLogicalKeys.ProcessBolt].Value);
        Assert.Equal(Freshness.Live, snapshot.Tags.Value[PlcLogicalKeys.ProcessBolt].Freshness);
    }

    [Fact]
    public async Task Reads_bool_scanner_trigger_and_pulses_unit_ready()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["HMI_TriggerScanner"] = true;
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        var snapshots = new List<PlcSnapshot>();
        using var sub = channel.Snapshots.Subscribe(new Collector(snapshots));

        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        await channel.ReadProcessAsync();
        var write = await channel.WriteAsync(new PlcWriteRequest(
            "unit-ready",
            new Dictionary<string, object?> { [PlcLogicalKeys.ScannerUnitReady] = true }));
        await channel.DisconnectAsync();
        listener.Stop();
        await server;

        Assert.Equal(WriteOutcome.Accepted, write.Outcome);
        var snapshot = Assert.Single(snapshots);
        Assert.Equal(true, snapshot.Tags.Value![PlcLogicalKeys.ScannerTrigger].Value);
        Assert.Equal(Freshness.Live, snapshot.Tags.Value[PlcLogicalKeys.ScannerTrigger].Freshness);
        Assert.Equal(false, plc.Tags["HMI_UnitReady"]);
        Assert.True(plc.UnitReadyPulseCount >= 1);
    }

    [Fact]
    public async Task Missing_cip_tag_is_unavailable_and_does_not_drop_the_session()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["Hmi_StsRunning"] = true;
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        await channel.ReadProcessAsync();
        Assert.Equal(LinkState.Connected, channel.Health.Link);
        await channel.DisconnectAsync();
        listener.Stop();
        await server;
    }

    [Fact]
    public async Task Missing_bool_write_tag_is_not_found_and_keeps_the_session()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var plc = new CompactLogixTestPlc();
        plc.Tags["Hmi_StsRunning"] = false;
        plc.MissingWrites.Add("Hmi_CmdStart");
        var server = ServeAsync(listener, plc);

        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);
        await channel.ConnectAsync(IPAddress.Loopback.ToString(), port);
        var write = await channel.WriteAsync(new PlcWriteRequest(
            "btn-start",
            new Dictionary<string, object?> { [PlcLogicalKeys.ButtonStart] = true }));
        await channel.ReadProcessAsync();
        var health = channel.Health;
        await channel.DisconnectAsync();
        listener.Stop();
        await server;

        Assert.Equal(WriteOutcome.Rejected, write.Outcome);
        Assert.Contains("Hmi_CmdStart", write.Message, StringComparison.Ordinal);
        Assert.Contains("not found", write.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(LinkState.Connected, health.Link);
        Assert.Equal(write.Message, health.LastError);
    }

    [Fact]
    public async Task Unknown_logical_write_is_rejected()
    {
        await using var channel = new EthernetIpPlcChannel(
            WithLoopbackMap(),
            NullLogger<EthernetIpPlcChannel>.Instance);

        var result = await channel.WriteAsync(new PlcWriteRequest(
            "x",
            new Dictionary<string, object?> { ["button.unknown"] = true }));

        Assert.Equal(WriteOutcome.Rejected, result.Outcome);
        Assert.Contains("write map", result.Message, StringComparison.Ordinal);
    }

    private static HmiConfiguration WithLoopbackMap()
    {
        var defaults = HmiConfiguration.CreateDefault();
        var writes = defaults.Plc.TagMap.Writes
            .Select(binding => binding.Key == PlcLogicalKeys.ScannerUnitReady
                ? binding with { PulseMs = 20 }
                : binding)
            .ToArray();
        return defaults with
        {
            Plc = defaults.Plc with
            {
                Ip = "127.0.0.1",
                Transport = "ethernetip",
                Slot = 0,
                TagMap = new PlcTagMap(defaults.Plc.TagMap.Reads, writes)
            }
        };
    }

    private static async Task ServeAsync(TcpListener listener, CompactLogixTestPlc plc)
    {
        using var tcp = await listener.AcceptTcpClientAsync();
        await using var stream = tcp.GetStream();
        uint session = 0;
        try
        {
            while (true)
            {
                var headerBuffer = await ReadExactAsync(stream, EthernetIpProtocol.EncapsulationHeaderSize);
                if (headerBuffer is null)
                {
                    return;
                }

                var header = EthernetIpCodec.ParseHeader(headerBuffer);
                var payload = header.Length == 0
                    ? []
                    : await ReadExactAsync(stream, header.Length) ?? [];
                if (header.Command == EthernetIpProtocol.RegisterSession)
                {
                    session = 1;
                    var reply = EthernetIpCodec.PackRegisterSession(header.SenderContext);
                    EthernetIpCodec.PackHeader(header with { SessionHandle = session, Length = 4 })
                        .CopyTo(reply, 0);
                    BinaryPrimitives.WriteUInt32LittleEndian(reply.AsSpan(4, 4), session);
                    await stream.WriteAsync(reply);
                    continue;
                }

                if (header.Command == EthernetIpProtocol.UnRegisterSession)
                {
                    return;
                }

                if (header.Command != EthernetIpProtocol.SendRrData)
                {
                    continue;
                }

                var cip = EthernetIpCodec.ParseSendRrDataCip(payload);
                var inner = Unwrap(cip);
                var response = Handle(inner, plc);
                var wrapped = WrapUnconnectedReply(response);
                var packet = EthernetIpCodec.PackSendRrData(session, header.SenderContext, wrapped);
                await stream.WriteAsync(packet);
            }
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static byte[] Unwrap(byte[] cip)
    {
        if (cip.Length < 10 || cip[0] != EthernetIpProtocol.ServiceUnconnectedSend)
        {
            return cip;
        }

        var size = BinaryPrimitives.ReadUInt16LittleEndian(cip.AsSpan(8, 2));
        return cip.AsSpan(10, size).ToArray();
    }

    private static byte[] Handle(byte[] request, CompactLogixTestPlc plc)
    {
        var service = request[0];
        var pathSize = request[1] * 2;
        var tag = EthernetIpCodec.DecodeAnsiSymbol(request.AsSpan(2, pathSize));
        if (service == EthernetIpProtocol.ServiceReadTag)
        {
            if (!plc.Tags.TryGetValue(tag, out var value))
            {
                return Reply(EthernetIpProtocol.ServiceReadTagReply, EthernetIpProtocol.StatusPathDestinationUnknown, []);
            }

            var type = CipTypeOf(value);
            var encoded = EthernetIpCodec.EncodeValue(type, value);
            var data = new byte[2 + encoded.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(data, CipDataTypes.ToCipCode(type));
            encoded.CopyTo(data, 2);
            return Reply(EthernetIpProtocol.ServiceReadTagReply, EthernetIpProtocol.StatusSuccess, data);
        }

        if (service == EthernetIpProtocol.ServiceWriteTag)
        {
            if (plc.MissingWrites.Contains(tag))
            {
                return Reply(
                    EthernetIpProtocol.ServiceWriteTagReply,
                    EthernetIpProtocol.StatusPathSegmentError,
                    []);
            }

            var type = CipDataTypes.FromCipCode(BinaryPrimitives.ReadUInt16LittleEndian(request.AsSpan(2 + pathSize, 2)));
            Assert.Equal(CipDataTypes.ElementSize(type), request.Length - (2 + pathSize + 4));
            var payload = request.AsSpan(2 + pathSize + 4);
            var decoded = EthernetIpCodec.DecodeValue(type, payload);
            plc.Tags[tag] = decoded;
            if (tag == "Hmi_CmdStart" && decoded is true)
            {
                plc.StartPulseCount++;
            }

            if (tag == "HMI_UnitReady" && decoded is true)
            {
                plc.UnitReadyPulseCount++;
            }

            return Reply(EthernetIpProtocol.ServiceWriteTagReply, EthernetIpProtocol.StatusSuccess, []);
        }

        return Reply((byte)(service | 0x80), 0x08, []);
    }

    private static CipDataType CipTypeOf(object? value) => value switch
    {
        bool => CipDataType.Bool,
        short => CipDataType.Int,
        int => CipDataType.Dint,
        float => CipDataType.Real,
        _ => CipDataType.Bool
    };

    private static byte[] WrapUnconnectedReply(byte[] inner)
    {
        var reply = new byte[4 + inner.Length];
        reply[0] = EthernetIpProtocol.ServiceUnconnectedSendReply;
        reply[2] = EthernetIpProtocol.StatusSuccess;
        inner.CopyTo(reply, 4);
        return reply;
    }

    private static byte[] Reply(byte service, byte status, byte[] data)
    {
        var reply = new byte[4 + data.Length];
        reply[0] = service;
        reply[2] = status;
        data.CopyTo(reply, 4);
        return reply;
    }

    private static async Task<byte[]?> ReadExactAsync(NetworkStream stream, int count)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset));
            if (read == 0)
            {
                return offset == 0 ? null : throw new EndOfStreamException();
            }

            offset += read;
        }

        return buffer;
    }

    private sealed class CompactLogixTestPlc
    {
        public Dictionary<string, object?> Tags { get; } = new(StringComparer.Ordinal);
        public HashSet<string> MissingWrites { get; } = new(StringComparer.Ordinal);
        public int StartPulseCount { get; set; }

        public int UnitReadyPulseCount { get; set; }
    }

    private sealed class Collector : IObserver<PlcSnapshot>
    {
        private readonly List<PlcSnapshot> _items;

        public Collector(List<PlcSnapshot> items) => _items = items;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(PlcSnapshot value) => _items.Add(value);
    }
}
