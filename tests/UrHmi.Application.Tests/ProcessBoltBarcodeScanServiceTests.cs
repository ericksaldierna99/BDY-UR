using Microsoft.Extensions.Logging.Abstractions;
using UrHmi.Application.Observables;
using UrHmi.Application.Process;
using UrHmi.Application.Telemetry;
using UrHmi.Application.Tools;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tests;

public sealed class ProcessBoltBarcodeScanServiceTests
{
    [Theory]
    [InlineData(null, 1, false)]
    [InlineData(0, 1, true)]
    [InlineData(0, 0, false)]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, false)]
    [InlineData(2, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 2, false)]
    public void Only_zero_to_one_edge_scans(int? previous, int? current, bool expected)
    {
        Assert.Equal(expected, ProcessBoltScanEdge.IsRisingToOne(previous, current));
    }

    [Fact]
    public async Task Zero_to_one_on_hmi_bolt_tracker_fires_barcode_trigger()
    {
        var plc = new FeedPlc();
        var barcode = new CountingBarcode();
        using var sut = new ProcessBoltBarcodeScanService(
            plc,
            barcode,
            NullLogger<ProcessBoltBarcodeScanService>.Instance);

        await sut.StartAsync(CancellationToken.None);
        plc.Publish(Bolt(0));
        plc.Publish(Bolt(1));
        await WaitForAsync(() => barcode.TriggerCalls == 1);

        Assert.Equal(1, barcode.TriggerCalls);
    }

    [Fact]
    public async Task Other_bolt_values_do_not_scan()
    {
        var plc = new FeedPlc();
        var barcode = new CountingBarcode();
        using var sut = new ProcessBoltBarcodeScanService(
            plc,
            barcode,
            NullLogger<ProcessBoltBarcodeScanService>.Instance);

        await sut.StartAsync(CancellationToken.None);
        plc.Publish(Bolt(1));
        plc.Publish(Bolt(2));
        plc.Publish(Bolt(3));
        plc.Publish(Bolt(1));
        await Task.Delay(50);

        Assert.Equal(0, barcode.TriggerCalls);
    }

    [Fact]
    public async Task Second_zero_to_one_after_cycle_reset_scans_again()
    {
        var plc = new FeedPlc();
        var barcode = new CountingBarcode();
        using var sut = new ProcessBoltBarcodeScanService(
            plc,
            barcode,
            NullLogger<ProcessBoltBarcodeScanService>.Instance);

        await sut.StartAsync(CancellationToken.None);
        plc.Publish(Bolt(0));
        plc.Publish(Bolt(1));
        plc.Publish(Bolt(2));
        plc.Publish(Bolt(0));
        plc.Publish(Bolt(1));
        await WaitForAsync(() => barcode.TriggerCalls == 2);

        Assert.Equal(2, barcode.TriggerCalls);
    }

    [Fact]
    public async Task Trigger_failure_does_not_throw_from_plc_callback()
    {
        var plc = new FeedPlc();
        var barcode = new CountingBarcode { ThrowOnTrigger = true };
        using var sut = new ProcessBoltBarcodeScanService(
            plc,
            barcode,
            NullLogger<ProcessBoltBarcodeScanService>.Instance);

        await sut.StartAsync(CancellationToken.None);
        plc.Publish(Bolt(0));
        plc.Publish(Bolt(1));
        await WaitForAsync(() => barcode.TriggerCalls == 1);

        Assert.Equal(1, barcode.TriggerCalls);
    }

    private static PlcSnapshot Bolt(int value)
    {
        var now = DateTimeOffset.UtcNow;
        return new PlcSnapshot(
            now,
            new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(
                new Dictionary<string, PlcValue>
                {
                    [PlcLogicalKeys.ProcessBolt] = new(PlcLogicalKeys.ProcessBolt, value, now, Freshness.Live)
                },
                now),
            LastWrite: null);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    private sealed class FeedPlc : IPlcTelemetry
    {
        private readonly SnapshotBroadcaster<PlcSnapshot> _feed = new(PlcSnapshot.Empty(DateTimeOffset.UtcNow));

        public PlcSnapshot Current => _feed.Current;

        public IObservable<PlcSnapshot> Snapshots => _feed;

        public void Publish(PlcSnapshot snapshot) => _feed.Publish(snapshot);

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));
    }

    private sealed class CountingBarcode : IBarcodeTelemetry
    {
        public int TriggerCalls { get; private set; }

        public bool ThrowOnTrigger { get; init; }

        public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots => NullBarcodeTelemetry.Instance.Snapshots;

        public string Host => "192.168.111.6";

        public int Port => 23;

        public string Model => "DM80-D2A48A";

        public void ApplyEndpoint(string host, int port)
        {
        }

        public Task TriggerAsync(CancellationToken cancellationToken = default)
        {
            TriggerCalls++;
            if (ThrowOnTrigger)
            {
                return Task.FromException(new InvalidOperationException("scanner down"));
            }

            return Task.CompletedTask;
        }
    }
}
