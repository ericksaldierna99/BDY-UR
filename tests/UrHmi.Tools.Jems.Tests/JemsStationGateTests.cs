using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsStationGateTests
{
    [Fact]
    public async Task Ready_route_step_pulses_hmi_unit_ready()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":7249423}"""),
            startWip: new JemsHttpResult(200, """{"started":true}"""),
            autoAssembleWip: new JemsHttpResult(200, """{"assembled":true}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-READY");
        await host.WaitForWriteAsync();
        await IdleAsync(sut);

        Assert.Equal(1, auth.GetWipCalls);
        Assert.Equal("SN-READY", auth.LastSerialNumber);
        Assert.Equal("token", auth.LastUserToken);
        Assert.Null(auth.LastGetWipUser);
        Assert.Null(auth.LastGetWipPassword);
        Assert.Equal(1, auth.StartWipCalls);
        Assert.Equal(JemsConfiguration.DefaultStartWipUrl, auth.LastStartWipUrl);
        Assert.Equal("7249423", auth.LastStartWipId);
        Assert.Equal("token", auth.LastStartWipUserToken);
        Assert.Equal(1, auth.AutoAssembleWipCalls);
        Assert.Equal(JemsConfiguration.DefaultAutoAssembleWipUrl, auth.LastAutoAssembleWipUrl);
        Assert.Equal("7249423", auth.LastAutoAssembleWipId);
        Assert.Equal("token", auth.LastAutoAssembleWipUserToken);
        Assert.Equal(0, auth.CompleteWipCalls);
        Assert.Equal(PlcLogicalKeys.ScannerUnitReady, Assert.Single(host.Writes).Tags.Keys.Single());
        Assert.Equal(true, host.Writes[0].Tags[PlcLogicalKeys.ScannerUnitReady]);
        Assert.Equal(0, host.StopCalls);
    }

    [Fact]
    public async Task Skip_jems_pulses_unit_ready_without_get_info_start_or_complete()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":7249423}"""),
            startWip: new JemsHttpResult(200, """{"started":true}"""),
            autoAssembleWip: new JemsHttpResult(200, """{"assembled":true}"""),
            completeWip: new JemsHttpResult(200, """{"completed":true}"""));
        var host = new GateHost { SkipJems = true };
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-SKIP");
        await host.WaitForWriteAsync();
        await IdleAsync(sut);

        Assert.Equal(PlcLogicalKeys.ScannerUnitReady, Assert.Single(host.Writes).Tags.Keys.Single());
        Assert.Equal(true, host.Writes[0].Tags[PlcLogicalKeys.ScannerUnitReady]);
        Assert.Equal(0, auth.GetWipCalls);
        Assert.Equal(0, auth.StartWipCalls);
        Assert.Equal(0, auth.AutoAssembleWipCalls);
        Assert.Equal(0, auth.CompleteWipCalls);
        Assert.Equal(0, host.StopCalls);

        host.PublishBolt(17);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        await Task.Delay(30);
        Assert.Equal(0, auth.CompleteWipCalls);
    }

    [Fact]
    public async Task Screw_17_success_posts_complete_wip_for_the_cycle_serial()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":7249423}"""),
            startWip: new JemsHttpResult(200, """{"started":true}"""),
            autoAssembleWip: new JemsHttpResult(200, """{"assembled":true}"""),
            completeWip: new JemsHttpResult(200, """{"completed":true}"""));
        var screws = new (double TorqueNm, double AngleDeg)[17];
        screws[16] = (4.68, 217.2);
        var host = new GateHost { Screwing = new StubScrewing("SN-READY", screws) };
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-READY");
        await IdleAsync(sut);
        Assert.Equal(0, auth.CompleteWipCalls);

        host.PublishBolt(16);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        await Task.Delay(30);
        Assert.Equal(0, auth.CompleteWipCalls);

        host.PublishRobotBits(0);
        host.PublishBolt(17);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        await WaitForCompleteAsync(auth);

        Assert.Equal(1, auth.CompleteWipCalls);
        Assert.Equal("7249423", auth.LastCompleteWipId);
        Assert.Equal(JemsConfiguration.DefaultCompleteWipUrl, auth.LastCompleteWipUrl);
        Assert.Equal("token", auth.LastCompleteWipUserToken);
        Assert.Equal(screws, auth.LastCompleteScrews);
        Assert.Equal(ScrewLimits.CreateDefault(), auth.LastCompleteLimits);
    }

    [Fact]
    public async Task Screw_fail_does_not_complete_wip()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":7249423}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-READY");
        await IdleAsync(sut);
        host.PublishBolt(17);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.FailedBit);
        await Task.Delay(30);

        Assert.Equal(0, auth.CompleteWipCalls);
        host.PublishRobotBits(0);
        host.PublishRobotBits(1u << ScrewOverlayGpbo.SuccessBit);
        await Task.Delay(30);
        Assert.Equal(0, auth.CompleteWipCalls);
    }

    [Fact]
    public async Task Ready_without_wipid_still_pulses_ready_and_skips_start()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-READY");
        await host.WaitForWriteAsync();
        await IdleAsync(sut);

        Assert.Equal(PlcLogicalKeys.ScannerUnitReady, Assert.Single(host.Writes).Tags.Keys.Single());
        Assert.Equal(0, auth.StartWipCalls);
        Assert.Equal(0, auth.AutoAssembleWipCalls);
    }

    [Fact]
    public async Task Ready_start_failure_still_auto_assembles_after_waiting()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":"WIP-77"}"""),
            startWip: new JemsHttpResult(500, "down"),
            autoAssembleWip: new JemsHttpResult(200, """{"assembled":true}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-READY");
        await host.WaitForWriteAsync();
        await IdleAsync(sut);

        Assert.Equal(1, auth.StartWipCalls);
        Assert.Equal("WIP-77", auth.LastStartWipId);
        Assert.Equal(1, auth.AutoAssembleWipCalls);
        Assert.Equal("WIP-77", auth.LastAutoAssembleWipId);
        Assert.Equal(PlcLogicalKeys.ScannerUnitReady, Assert.Single(host.Writes).Tags.Keys.Single());
    }

    [Fact]
    public async Task Other_station_pulses_hmi_unit_not_ready()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"OTHER"}"""));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-WAIT");
        await host.WaitForStopAsync();

        Assert.Equal(PlcLogicalKeys.ScannerUnitNotReady, Assert.Single(host.Writes).Tags.Keys.Single());
        Assert.Equal(JemsViewModel.StationNotReadyPopup, Assert.Single(prompt.Messages));
        Assert.Equal("Unit Not Ready for this station", prompt.Messages[0]);
        Assert.Equal(1, host.StopCalls);
        Assert.Equal(0, auth.StartWipCalls);
        Assert.Equal(0, auth.AutoAssembleWipCalls);
    }

    [Fact]
    public async Task Failed_get_info_shows_get_info_timeout_without_stop()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(500, "down"));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-FAIL");
        await prompt.WaitAsync();
        await IdleAsync(sut);

        Assert.Equal("Get info timed out.", Assert.Single(prompt.Messages));
        Assert.Empty(host.Writes);
        Assert.Equal(0, host.StopCalls);
    }

    [Fact]
    public async Task Slow_get_info_shows_get_info_timeout()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""))
        {
            GetWipDelay = TimeSpan.FromSeconds(2)
        };
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt)
        {
            GetInfoTimeout = TimeSpan.FromMilliseconds(80)
        };

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-SLOW");
        await prompt.WaitAsync();
        await IdleAsync(sut);

        Assert.Equal(JemsViewModel.GetInfoTimeoutPopup, Assert.Single(prompt.Messages));
        Assert.Empty(host.Writes);
        Assert.Equal(0, host.StopCalls);
    }

    [Fact]
    public async Task Missing_route_step_shows_routestep_timeout()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"wip":true}"""));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-NOROUTE");
        await prompt.WaitAsync();
        await IdleAsync(sut);

        Assert.Equal("RouteStep timed out.", Assert.Single(prompt.Messages));
        Assert.Empty(host.Writes);
        Assert.Equal(0, host.StopCalls);
    }

    [Fact]
    public async Task Empty_local_route_step_shows_routestep_timeout()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(
            host,
            auth,
            () => DefaultConfig() with { RouteStep = " " },
            prompt: prompt);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-EMPTYROUTE");
        await prompt.WaitAsync();
        await IdleAsync(sut);

        Assert.Equal(JemsViewModel.RouteStepTimeoutPopup, Assert.Single(prompt.Messages));
        Assert.Equal(0, auth.GetWipCalls);
        Assert.Empty(host.Writes);
    }

    [Fact]
    public async Task Missing_scan_shows_scan_timeout()
    {
        var auth = new RecordingAuthClient(new JemsHttpResult(200, "token"));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt)
        {
            ScanTimeout = TimeSpan.FromMilliseconds(80)
        };

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await prompt.WaitAsync();

        Assert.Equal("Scan timed out.", Assert.Single(prompt.Messages));
        Assert.Equal(0, auth.GetWipCalls);
        Assert.Empty(host.Writes);
    }

    [Fact]
    public async Task Stale_serial_then_scan_timeout()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var host = new GateHost();
        var prompt = new RecordingPrompt();
        using var sut = new JemsStationGate(host, auth, DefaultConfig, prompt: prompt)
        {
            ScanTimeout = TimeSpan.FromMilliseconds(80)
        };

        var old = DateTimeOffset.UtcNow.AddSeconds(-5);
        host.PublishSerial("OLD-SN", old);
        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await prompt.WaitAsync();
        await IdleAsync(sut);

        Assert.Equal(JemsViewModel.ScanTimeoutPopup, Assert.Single(prompt.Messages));
        Assert.Equal(0, auth.GetWipCalls);
        Assert.Empty(host.Writes);
    }

    [Fact]
    public async Task Second_ready_serial_during_busy_still_writes_unit_ready()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10","WipId":1}"""));
        var host = new GateHost { WriteDelay = TimeSpan.FromMilliseconds(120) };
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-1");
        await BusyAsync(sut);
        host.PublishTrigger(false);
        host.PublishTrigger(true);
        host.PublishSerial("SN-2");
        await host.WaitForWriteCountAsync(2);
        await IdleAsync(sut);

        Assert.Equal(2, host.Writes.Count);
        Assert.All(host.Writes, write =>
            Assert.Equal(PlcLogicalKeys.ScannerUnitReady, write.Tags.Keys.Single()));
        Assert.Equal(2, auth.GetWipCalls);
        Assert.Equal("SN-2", auth.LastSerialNumber);
    }

    [Fact]
    public async Task Stale_serial_from_before_trigger_is_ignored()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        var old = DateTimeOffset.UtcNow.AddSeconds(-5);
        host.PublishSerial("OLD-SN", old);
        host.PublishTrigger(false);
        host.PublishTrigger(true);
        await Task.Delay(50);

        Assert.Equal(0, auth.GetWipCalls);
        Assert.Empty(host.Writes);
    }

    [Fact]
    public async Task Serial_without_scanner_trigger_does_not_write_plc()
    {
        var auth = new RecordingAuthClient(
            new JemsHttpResult(200, "token"),
            getWip: new JemsHttpResult(200, """{"InQueueRouteStepName":"SCREW ASSY 10"}"""));
        var host = new GateHost();
        using var sut = new JemsStationGate(host, auth, DefaultConfig);

        host.PublishSerial("MANUAL-SN");
        await Task.Delay(50);

        Assert.Equal(0, auth.GetWipCalls);
        Assert.Empty(host.Writes);
    }

    private static async Task WaitForCompleteAsync(RecordingAuthClient auth)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (auth.CompleteWipCalls == 0)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Complete Wip was not posted.");
            }

            await Task.Delay(10);
        }
    }

    private static JemsConfiguration DefaultConfig() =>
        JemsConfiguration.CreateDefault() with { User = "cell", Password = "pw" };

    private static async Task IdleAsync(JemsStationGate sut)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (sut.IsBusy)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Station gate stayed busy.");
            }

            await Task.Delay(10);
        }
    }

    private static async Task BusyAsync(JemsStationGate sut)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (!sut.IsBusy)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Station gate never became busy.");
            }

            await Task.Delay(10);
        }
    }

    private sealed class GateHost : IToolHost, IAlarmSink
    {
        private readonly SnapshotFeed<PlcSnapshot> _plc = new(PlcSnapshot.Empty(DateTimeOffset.UtcNow));
        private readonly SnapshotFeed<RobotSnapshot> _robot = new(RobotSnapshot.Empty(DateTimeOffset.UtcNow));
        private readonly SnapshotFeed<BarcodeSnapshot> _barcode = new(BarcodeSnapshot.Unavailable());
        private readonly List<PlcWriteRequest> _writes = [];
        private readonly TaskCompletionSource<bool> _wrote = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IReadOnlyList<PlcWriteRequest> Writes
        {
            get
            {
                lock (_writes)
                {
                    return _writes.ToArray();
                }
            }
        }

        public IObservable<PlcSnapshot> Plc => _plc;

        public IObservable<RobotSnapshot> Robot => _robot;

        public IAlarmSink Alarms => this;

        public IBarcodeTelemetry Barcode { get; }

        public IScrewingMeasurements? Screwing { get; set; }

        public bool SkipJems { get; set; }

        public int StopCalls { get; private set; }

        public TimeSpan WriteDelay { get; set; }

        public GateHost() => Barcode = new FeedBarcode(_barcode);

        public async Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default)
        {
            if (WriteDelay > TimeSpan.Zero)
            {
                await Task.Delay(WriteDelay, cancellationToken).ConfigureAwait(false);
            }

            lock (_writes)
            {
                _writes.Add(request);
            }

            _wrote.TrySetResult(true);
            return new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null);
        }

        public Task StopStationAsync(CancellationToken cancellationToken = default)
        {
            StopCalls++;
            _stopped.TrySetResult(true);
            return Task.CompletedTask;
        }

        public Task WaitForWriteAsync() =>
            _wrote.Task.WaitAsync(TimeSpan.FromSeconds(2));

        public async Task WaitForWriteCountAsync(int count)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
            while (Writes.Count < count)
            {
                if (DateTime.UtcNow > deadline)
                {
                    throw new TimeoutException($"Expected {count} PLC writes, got {Writes.Count}.");
                }

                await Task.Delay(10);
            }
        }

        public Task WaitForStopAsync() =>
            _stopped.Task.WaitAsync(TimeSpan.FromSeconds(2));

        public void PublishTrigger(bool on)
        {
            var now = DateTimeOffset.UtcNow;
            var tags = new Dictionary<string, PlcValue>
            {
                [PlcLogicalKeys.ScannerTrigger] = new(PlcLogicalKeys.ScannerTrigger, on, now, Freshness.Live)
            };
            _plc.Publish(new PlcSnapshot(
                now,
                new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
                LastWrite: null));
        }

        public void PublishSerial(string serial, DateTimeOffset? lastValidUtc = null)
        {
            var now = lastValidUtc ?? DateTimeOffset.UtcNow;
            _barcode.Publish(new BarcodeSnapshot(
                new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Live(serial, now)));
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
                LastWrite: null));
        }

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

        void IAlarmSink.Raise(AlarmRecord alarm)
        {
        }

        void IAlarmSink.Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }

    private sealed class FeedBarcode : IBarcodeTelemetry
    {
        private readonly SnapshotFeed<BarcodeSnapshot> _feed;

        public FeedBarcode(SnapshotFeed<BarcodeSnapshot> feed) => _feed = feed;

        public BarcodeSnapshot Current => _feed.Current;

        public IObservable<BarcodeSnapshot> Snapshots => _feed;

        public string Host => "192.168.111.6";

        public int Port => 23;

        public string Model => "DM80-D2A48A";

        public void ApplyEndpoint(string host, int port)
        {
        }

        public Task TriggerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SnapshotFeed<T> : IObservable<T>
    {
        private readonly List<IObserver<T>> _observers = [];

        public SnapshotFeed(T current) => Current = current;

        public T Current { get; private set; }

        public void Publish(T value)
        {
            Current = value;
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(value);
            }
        }

        public IDisposable Subscribe(IObserver<T> observer)
        {
            _observers.Add(observer);
            observer.OnNext(Current);
            return new Unsub(this, observer);
        }

        private sealed class Unsub : IDisposable
        {
            private readonly SnapshotFeed<T> _owner;
            private readonly IObserver<T> _observer;

            public Unsub(SnapshotFeed<T> owner, IObserver<T> observer)
            {
                _owner = owner;
                _observer = observer;
            }

            public void Dispose() => _owner._observers.Remove(_observer);
        }
    }
}
