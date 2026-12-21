using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManScannerTriggerTests
{
    [Fact]
    public async Task Hmi_trigger_scanner_false_to_true_fires_dataman()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed);
        var module = new DataManToolModule(_ => client);
        var host = new PublishingHost();
        module.AttachHost(host);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await WaitForAsync(() => client.TriggerCalls == 1);

        Assert.Equal(1, client.TriggerCalls);
    }

    [Fact]
    public async Task First_sample_already_true_does_not_scan()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed);
        var module = new DataManToolModule(_ => client);
        var host = new PublishingHost();
        module.AttachHost(host);

        host.PublishTrigger(true);
        await Task.Delay(50);

        Assert.Equal(0, client.TriggerCalls);
    }

    [Fact]
    public async Task Bolt_tracker_zero_to_one_does_not_scan()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed);
        var module = new DataManToolModule(_ => client);
        var host = new PublishingHost();
        module.AttachHost(host);

        host.PublishBolt(0);
        host.PublishBolt(1);
        await Task.Delay(50);

        Assert.Equal(0, client.TriggerCalls);
    }

    [Fact]
    public async Task Second_false_to_true_scans_again()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed);
        var module = new DataManToolModule(_ => client);
        var host = new PublishingHost();
        module.AttachHost(host);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await WaitForAsync(() => client.TriggerCalls == 2);

        Assert.Equal(2, client.TriggerCalls);
    }

    [Fact]
    public async Task Trigger_failure_does_not_throw_from_plc_callback()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed) { ThrowOnTrigger = true };
        var module = new DataManToolModule(_ => client);
        var host = new PublishingHost();
        module.AttachHost(host);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await WaitForAsync(() => client.TriggerCalls == 1);

        Assert.Equal(1, client.TriggerCalls);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }
    }

    private sealed class PublishingHost : IToolHost, IAlarmSink
    {
        private readonly SnapshotFeed<PlcSnapshot> _plc = new(PlcSnapshot.Empty(DateTimeOffset.UtcNow));

        public IObservable<PlcSnapshot> Plc => _plc;

        public IObservable<RobotSnapshot> Robot { get; } =
            new SnapshotFeed<RobotSnapshot>(RobotSnapshot.Empty(DateTimeOffset.UtcNow));

        public IAlarmSink Alarms => this;

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));

        public void PublishTrigger(bool on) =>
            PublishTag(PlcLogicalKeys.ScannerTrigger, on);

        public void PublishBolt(int bolt) =>
            PublishTag(PlcLogicalKeys.ProcessBolt, bolt);

        private void PublishTag(string key, object value)
        {
            var now = DateTimeOffset.UtcNow;
            _plc.Publish(new PlcSnapshot(
                now,
                new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(
                    new Dictionary<string, PlcValue>
                    {
                        [key] = new(key, value, now, Freshness.Live)
                    },
                    now),
                LastWrite: null));
        }

        void IAlarmSink.Raise(AlarmRecord alarm)
        {
        }

        void IAlarmSink.Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }
}
