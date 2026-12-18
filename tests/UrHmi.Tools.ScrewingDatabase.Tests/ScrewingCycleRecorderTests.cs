using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.ScrewingDatabase;

namespace UrHmi.Tools.ScrewingDatabase.Tests;

public sealed class ScrewingCycleRecorderTests
{
    [Fact]
    public void Latches_spin_result_onto_current_bolt_and_dataman_sn()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("S44226-07A02EA7E-E4");
        host.PublishBolt(1);
        host.PublishTightening(1.82, 720, 4.12);

        var row = Assert.Single(log.Rows);
        Assert.Equal("S44226-07A02EA7E-E4", row.SerialNumber);
        Assert.Equal("1.82 Nm", row.Screws[0].TorqueText);
        Assert.Equal("720 °", row.Screws[0].AngleText);
        Assert.Equal("4.12 mm", row.Screws[0].DepthText);
        Assert.False(row.Screws[1].HasResult);
    }

    [Fact]
    public void Leftover_same_result_does_not_latch_the_next_screw()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);

        recorder.Apply(1, "SN-1", Sample(1.8, 720, 4.1));
        recorder.Apply(2, "SN-1", Sample(1.8, 720, 4.1));

        var row = Assert.Single(log.Rows);
        Assert.True(row.Screws[0].HasResult);
        Assert.False(row.Screws[1].HasResult);
    }

    [Fact]
    public void New_result_on_the_next_screw_latches_independently()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);

        recorder.Apply(1, "SN-1", Sample(1.8, 720, 4.1));
        recorder.Apply(2, "SN-1", Sample(1.8, 720, 4.1));
        recorder.Apply(2, "SN-1", Sample(1.85, 724, 4.16));

        var row = Assert.Single(log.Rows);
        Assert.Equal("1.80 Nm", row.Screws[0].TorqueText);
        Assert.Equal("1.85 Nm", row.Screws[1].TorqueText);
    }

    [Fact]
    public void Serial_arriving_after_a_latch_still_writes_the_pending_screw()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);

        recorder.Apply(3, null, Sample(1.81, 718, 4.10));
        Assert.Empty(log.Rows);

        recorder.Apply(3, "SN-LATE", TighteningSnapshot.Unavailable());

        var row = Assert.Single(log.Rows);
        Assert.Equal("SN-LATE", row.SerialNumber);
        Assert.Equal("1.81 Nm", row.Screws[2].TorqueText);
    }

    [Fact]
    public void Bind_is_safe_when_host_has_no_barcode_or_tightening()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);

        recorder.Bind(new FeedHost(includeTelemetry: false));

        Assert.Empty(log.Rows);
    }

    private static TighteningSnapshot Sample(double torque, double angle, double depth)
    {
        var now = DateTimeOffset.UtcNow;
        return new TighteningSnapshot(
            new ChannelHealth(TighteningSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<double>.Live(torque, now),
            TimedValue<double>.Live(angle, now),
            TimedValue<double>.Live(depth, now));
    }

    private sealed class FeedHost : IToolHost
    {
        private readonly Feed<PlcSnapshot> _plc = new();
        private readonly Feed<BarcodeSnapshot>? _barcode;
        private readonly Feed<TighteningSnapshot>? _tightening;

        public FeedHost(bool includeTelemetry = true)
        {
            if (includeTelemetry)
            {
                _barcode = new Feed<BarcodeSnapshot>();
                _tightening = new Feed<TighteningSnapshot>();
                Barcode = new FeedBarcode(_barcode);
                Tightening = new FeedTightening(_tightening);
            }
        }

        public IObservable<PlcSnapshot> Plc => _plc;

        public IObservable<RobotSnapshot> Robot { get; } = new Feed<RobotSnapshot>();

        public IAlarmSink Alarms { get; } = new NullAlarms();

        public IBarcodeTelemetry? Barcode { get; }

        public ITighteningTelemetry? Tightening { get; }

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "test"));

        public void PublishBolt(int bolt)
        {
            var now = DateTimeOffset.UtcNow;
            var tags = new Dictionary<string, PlcValue>
            {
                [PlcLogicalKeys.ProcessBolt] = new(PlcLogicalKeys.ProcessBolt, bolt, now, Freshness.Live)
            };
            _plc.Publish(new PlcSnapshot(
                now,
                new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
                null));
        }

        public void PublishBarcode(string serial)
        {
            var now = DateTimeOffset.UtcNow;
            _barcode!.Publish(new BarcodeSnapshot(
                new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Live(serial, now)));
        }

        public void PublishTightening(double torque, double angle, double depth) =>
            _tightening!.Publish(Sample(torque, angle, depth));
    }

    private sealed class FeedBarcode : IBarcodeTelemetry
    {
        private readonly Feed<BarcodeSnapshot> _feed;

        public FeedBarcode(Feed<BarcodeSnapshot> feed) => _feed = feed;

        public BarcodeSnapshot Current { get; private set; } = BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots => _feed;

        public string Host => string.Empty;

        public int Port => 23;

        public string Model => "DM80-D2A48A";

        public void ApplyEndpoint(string host, int port)
        {
        }

        public Task TriggerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Publish(BarcodeSnapshot snapshot)
        {
            Current = snapshot;
            _feed.Publish(snapshot);
        }
    }

    private sealed class FeedTightening : ITighteningTelemetry
    {
        private readonly Feed<TighteningSnapshot> _feed;

        public FeedTightening(Feed<TighteningSnapshot> feed) => _feed = feed;

        public TighteningSnapshot Current { get; private set; } = TighteningSnapshot.Unavailable();

        public IObservable<TighteningSnapshot> Snapshots => _feed;

        public void Publish(TighteningSnapshot snapshot)
        {
            Current = snapshot;
            _feed.Publish(snapshot);
        }
    }

    private sealed class Feed<T> : IObservable<T>
    {
        private readonly List<IObserver<T>> _observers = [];

        public IDisposable Subscribe(IObserver<T> observer)
        {
            _observers.Add(observer);
            return new Unsub(_observers, observer);
        }

        public void Publish(T value)
        {
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(value);
            }
        }

        private sealed class Unsub : IDisposable
        {
            private readonly List<IObserver<T>> _observers;
            private readonly IObserver<T> _observer;

            public Unsub(List<IObserver<T>> observers, IObserver<T> observer)
            {
                _observers = observers;
                _observer = observer;
            }

            public void Dispose() => _observers.Remove(_observer);
        }
    }

    private sealed class NullAlarms : IAlarmSink
    {
        public void Raise(AlarmRecord alarm)
        {
        }

        public void Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }
}
