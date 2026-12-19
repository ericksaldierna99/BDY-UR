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
    public void Spin_result_without_screw_success_is_not_saved()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("S44226-07A02EA7E-E4");
        host.PublishBolt(1);
        host.PublishTightening(1.82, 720, 4.12);
        host.PublishRobotBits(0);

        Assert.Empty(log.Rows);
    }

    [Fact]
    public void Rising_gpbo2_saves_current_spin_on_the_current_screw()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("S44226-07A02EA7E-E4");
        host.PublishBolt(1);
        host.PublishTightening(1.82, 720, 4.12);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);

        var row = Assert.Single(log.Rows);
        Assert.Equal("S44226-07A02EA7E-E4", row.SerialNumber);
        Assert.Equal("1.82 Nm", row.Screws[0].TorqueText);
        Assert.Equal("720 °", row.Screws[0].AngleText);
        Assert.Equal("4.12 mm", row.Screws[0].DepthText);
        Assert.False(row.Screws[1].HasResult);
        Assert.Equal(0, host.StopCalls);
    }

    [Fact]
    public void Held_gpbo2_does_not_save_again()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(1);
        host.PublishTightening(1.80, 720, 4.10);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        host.PublishTightening(1.99, 800, 5.00);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);

        var row = Assert.Single(log.Rows);
        Assert.Equal("1.80 Nm", row.Screws[0].TorqueText);
        Assert.Equal("720 °", row.Screws[0].AngleText);
        Assert.Equal("4.10 mm", row.Screws[0].DepthText);
    }

    [Fact]
    public void Leftover_spin_does_not_save_the_next_screw_until_success_rises()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(1);
        host.PublishTightening(1.80, 720, 4.10);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        host.PublishRobotBits(0);
        host.PublishBolt(2);

        var row = Assert.Single(log.Rows);
        Assert.True(row.Screws[0].HasResult);
        Assert.False(row.Screws[1].HasResult);

        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        Assert.Equal("1.80 Nm", row.Screws[1].TorqueText);
    }

    [Fact]
    public void New_spin_on_the_next_screw_saves_on_its_own_success_edge()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(1);
        host.PublishTightening(1.80, 720, 4.10);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        host.PublishRobotBits(0);
        host.PublishBolt(2);
        host.PublishTightening(1.85, 724, 4.16);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);

        var row = Assert.Single(log.Rows);
        Assert.Equal("1.80 Nm", row.Screws[0].TorqueText);
        Assert.Equal("1.85 Nm", row.Screws[1].TorqueText);
    }

    [Fact]
    public void Serial_arriving_after_success_still_writes_the_pending_screw()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBolt(3);
        host.PublishTightening(1.81, 718, 4.10);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        Assert.Empty(log.Rows);

        host.PublishBarcode("SN-LATE");

        var row = Assert.Single(log.Rows);
        Assert.Equal("SN-LATE", row.SerialNumber);
        Assert.Equal("1.81 Nm", row.Screws[2].TorqueText);
    }

    [Fact]
    public void Success_before_spin_saves_when_spin_arrives()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(1);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        Assert.Empty(log.Rows);

        host.PublishTightening(1.77, 710, 4.05);

        var row = Assert.Single(log.Rows);
        Assert.Equal("1.77 Nm", row.Screws[0].TorqueText);
        Assert.Equal("710 °", row.Screws[0].AngleText);
        Assert.Equal("4.05 mm", row.Screws[0].DepthText);
    }

    [Fact]
    public void First_rtde_sample_with_success_already_true_does_not_save()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(1);
        host.PublishTightening(1.80, 720, 4.10);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);

        Assert.Empty(log.Rows);
    }

    [Fact]
    public void Rising_gpbo3_writes_zeros_and_stops()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-FAIL");
        host.PublishBolt(4);
        host.PublishTightening(1.90, 730, 4.20);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.FailedBit);

        var row = Assert.Single(log.Rows);
        Assert.Equal("SN-FAIL", row.SerialNumber);
        Assert.Equal("0.00 Nm", row.Screws[3].TorqueText);
        Assert.Equal("0 °", row.Screws[3].AngleText);
        Assert.Equal("0.00 mm", row.Screws[3].DepthText);
        Assert.Equal(0.0, row.Screws[3].TorqueNm);
        Assert.Equal(0.0, row.Screws[3].AngleDeg);
        Assert.Equal(0.0, row.Screws[3].DepthMm);
        Assert.False(row.Screws[0].HasResult);
        Assert.Equal(1, host.StopCalls);
    }

    [Fact]
    public void Held_gpbo3_does_not_stop_again()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-FAIL");
        host.PublishBolt(1);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.FailedBit);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.FailedBit);

        Assert.Equal(1, host.StopCalls);
        Assert.Equal("0.00 Nm", Assert.Single(log.Rows).Screws[0].TorqueText);
    }

    [Fact]
    public void Fail_does_not_keep_spin_values()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);
        var host = new FeedHost();
        recorder.Bind(host);

        host.PublishBarcode("SN-1");
        host.PublishBolt(2);
        host.PublishTightening(2.22, 888, 6.66);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.FailedBit);
        host.PublishTightening(2.50, 900, 7.00);

        var cell = Assert.Single(log.Rows).Screws[1];
        Assert.Equal("0.00 Nm", cell.TorqueText);
        Assert.Equal("0 °", cell.AngleText);
        Assert.Equal("0.00 mm", cell.DepthText);
        Assert.Equal(1, host.StopCalls);
    }

    [Fact]
    public void Bind_is_safe_when_host_has_no_barcode_or_tightening()
    {
        var log = new ScrewingLog();
        using var recorder = new ScrewingCycleRecorder(log);

        recorder.Bind(new FeedHost(includeTelemetry: false));

        Assert.Empty(log.Rows);
    }

    private sealed class FeedHost : IToolHost
    {
        private readonly Feed<PlcSnapshot> _plc = new();
        private readonly Feed<RobotSnapshot> _robot = new();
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

        public IObservable<RobotSnapshot> Robot => _robot;

        public IAlarmSink Alarms { get; } = new NullAlarms();

        public IBarcodeTelemetry? Barcode { get; }

        public ITighteningTelemetry? Tightening { get; }

        public int StopCalls { get; private set; }

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "test"));

        public Task StopStationAsync(CancellationToken cancellationToken = default)
        {
            StopCalls++;
            return Task.CompletedTask;
        }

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

        public void PublishRobotBits(uint bits, Freshness freshness = Freshness.Live)
        {
            var now = DateTimeOffset.UtcNow;
            var registers = freshness == Freshness.Unavailable
                ? TimedValue<uint>.Unavailable()
                : new TimedValue<uint>(bits, now, freshness);
            _robot.Publish(new RobotSnapshot(
                now,
                ChannelHealth.Disconnected(ChannelIds.RobotDashboard),
                freshness == Freshness.Unavailable
                    ? ChannelHealth.Disconnected(ChannelIds.RobotRtde)
                    : new ChannelHealth(ChannelIds.RobotRtde, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<TcpPose>.Unavailable(),
                TimedValue<JointPose>.Unavailable(),
                TimedValue<double>.Unavailable(),
                freshness == Freshness.Unavailable ? null : now,
                registers));
        }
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
