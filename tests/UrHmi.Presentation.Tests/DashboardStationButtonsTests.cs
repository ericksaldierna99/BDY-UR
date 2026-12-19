using CommunityToolkit.Mvvm.Input;
using UrHmi.Application.Jog;
using UrHmi.Application.Telemetry;
using UrHmi.Application.Tools;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Indicators;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Dashboard;
using UrHmi.Presentation.Shell;

namespace UrHmi.Presentation.Tests;

public sealed class DashboardStationButtonsTests
{
    [Fact]
    public void Start_is_enabled_when_not_running_stop_is_not_reset_stays_enabled()
    {
        using var sut = CreateViewModel(running: false);

        Assert.False(sut.IsStationRunning);
        Assert.True(sut.StartStationCommand.CanExecute(null));
        Assert.False(sut.StopStationCommand.CanExecute(null));
        Assert.True(sut.ResetStationCommand.CanExecute(null));
    }

    [Fact]
    public void Stop_and_reset_are_enabled_when_running_start_is_not()
    {
        using var sut = CreateViewModel(running: true);

        Assert.True(sut.IsStationRunning);
        Assert.False(sut.StartStationCommand.CanExecute(null));
        Assert.True(sut.StopStationCommand.CanExecute(null));
        Assert.True(sut.ResetStationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Start_writes_button_start_pulse()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: false));
        using var sut = CreateViewModel(plc);

        await sut.StartStationCommand.ExecuteAsync(null);

        var write = Assert.Single(plc.Writes);
        Assert.Equal(true, write.Tags[PlcLogicalKeys.ButtonStart]);
        Assert.Single(write.Tags);
    }

    [Fact]
    public async Task Stop_pulses_plc_and_halts_the_ur_program()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: true));
        var jog = new RecordingJog();
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot());

        await sut.StopStationCommand.ExecuteAsync(null);

        var write = Assert.Single(plc.Writes);
        Assert.Equal(true, write.Tags[PlcLogicalKeys.ButtonStop]);
        Assert.Equal(["stop"], jog.Actions);
    }

    [Fact]
    public async Task Reset_pulses_plc_only_after_home_is_confirmed()
    {
        var trace = new List<string>();
        var plc = new RecordingPlcTelemetry(Snapshot(running: false)) { Trace = trace };
        var jog = new RecordingJog { Trace = trace };
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("NORMAL"));

        Assert.True(sut.ResetStationCommand.CanExecute(null));
        await sut.ResetStationCommand.ExecuteAsync(null);

        var write = Assert.Single(plc.Writes);
        Assert.Equal(true, write.Tags[PlcLogicalKeys.ButtonReset]);
        Assert.Equal(["stop", "initialize", "z-home", "plc"], trace);
    }

    [Fact]
    public async Task Reset_on_protective_stop_still_stops_initializes_and_homes()
    {
        var trace = new List<string>();
        var plc = new RecordingPlcTelemetry(Snapshot(running: false)) { Trace = trace };
        var jog = new RecordingJog { Trace = trace };
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("PROTECTIVE_STOP"));

        await sut.ResetStationCommand.ExecuteAsync(null);

        Assert.Equal(true, Assert.Single(plc.Writes).Tags[PlcLogicalKeys.ButtonReset]);
        Assert.Equal(["stop", "initialize", "z-home", "plc"], trace);
    }

    [Fact]
    public async Task Reset_skips_plc_when_home_is_not_confirmed()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: false));
        var jog = new RecordingJog { ArriveHome = false };
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("NORMAL"));

        await sut.ResetStationCommand.ExecuteAsync(null);

        Assert.Empty(plc.Writes);
        Assert.Equal(["stop", "initialize", "z-home"], jog.Actions);
    }

    [Fact]
    public async Task Reset_button_stays_disabled_until_hold_after_plc()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: false));
        var jog = new RecordingJog();
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("NORMAL"));
        sut.ResetHoldAfterPlc = TimeSpan.FromMilliseconds(120);

        var task = sut.ResetStationCommand.ExecuteAsync(null);
        await Task.Delay(30);
        Assert.False(sut.ResetStationCommand.CanExecute(null));
        Assert.Single(plc.Writes);

        await task;
        Assert.True(sut.ResetStationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Stop_keeps_start_disabled_until_reset_completes()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: true));
        var jog = new RecordingJog();
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("NORMAL"));

        await sut.StopStationCommand.ExecuteAsync(null);
        plc.Publish(Snapshot(running: false));

        Assert.False(sut.IsStationRunning);
        Assert.False(sut.StartStationCommand.CanExecute(null));
        Assert.True(sut.ResetStationCommand.CanExecute(null));

        await sut.ResetStationCommand.ExecuteAsync(null);
        Assert.True(sut.StartStationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Failed_reset_does_not_reenable_start_after_stop()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: true));
        var jog = new RecordingJog { ArriveHome = false };
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("NORMAL"));

        await sut.StopStationCommand.ExecuteAsync(null);
        plc.Publish(Snapshot(running: false));
        await sut.ResetStationCommand.ExecuteAsync(null);

        Assert.False(sut.StartStationCommand.CanExecute(null));
    }

    [Fact]
    public void Unit_not_ready_stop_blocks_dashboard_start_until_reset()
    {
        var interlock = new StationStartInterlock();
        using var sut = CreateViewModel(
            new RecordingPlcTelemetry(Snapshot(running: false)),
            startInterlock: interlock);

        Assert.True(sut.StartStationCommand.CanExecute(null));
        interlock.BlockAfterStop();
        Assert.False(sut.StartStationCommand.CanExecute(null));
        interlock.ReleaseAfterReset();
        Assert.True(sut.StartStationCommand.CanExecute(null));
    }

    [Fact]
    public async Task Start_does_not_stop_or_initialize_the_robot()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: false));
        var jog = new RecordingJog();
        using var sut = CreateViewModel(plc, jog: jog, robot: LinkedRobot("PROTECTIVE_STOP"));

        await sut.StartStationCommand.ExecuteAsync(null);

        Assert.Equal(true, Assert.Single(plc.Writes).Tags[PlcLogicalKeys.ButtonStart]);
        Assert.Empty(jog.Actions);
    }

    [Fact]
    public async Task Cip_write_error_goes_on_the_plc_tile_not_a_prompt()
    {
        var plc = new RecordingPlcTelemetry(Snapshot(running: false))
        {
            WriteOutcome = WriteOutcome.Rejected,
            WriteMessage = "CIP tag 'Hmi_CmdStart' not found (status 0x04). Create it on the CompactLogix or remap plc.tagMap."
        };
        var prompt = new QuietPrompt();
        using var sut = CreateViewModel(plc, prompt);

        await sut.StartStationCommand.ExecuteAsync(null);

        Assert.Equal(0, prompt.InformCalls);
        Assert.Equal(plc.WriteMessage, sut.PlcConnection.FreshnessCaption);
        Assert.Equal(IndicatorKind.Warning, sut.PlcConnection.Kind);
        Assert.Equal("Connected", sut.PlcConnection.DisplayText);
    }

    [Fact]
    public void Stale_process_running_true_still_disables_start()
    {
        var now = DateTimeOffset.UtcNow;
        var tags = new Dictionary<string, PlcValue>
        {
            [PlcLogicalKeys.ProcessRunning] = new(PlcLogicalKeys.ProcessRunning, true, now, Freshness.Stale)
        };
        var snapshot = new PlcSnapshot(
            now,
            ChannelHealth.Disconnected(ChannelIds.Plc),
            new TimedValue<IReadOnlyDictionary<string, PlcValue>>(tags, now, Freshness.Stale),
            null);
        using var sut = CreateViewModel(new RecordingPlcTelemetry(snapshot));

        Assert.True(sut.IsStationRunning);
        Assert.False(sut.StartStationCommand.CanExecute(null));
        Assert.True(sut.StopStationCommand.CanExecute(null));
        Assert.True(sut.ResetStationCommand.CanExecute(null));
    }

    private static DashboardViewModel CreateViewModel(bool running) =>
        CreateViewModel(new RecordingPlcTelemetry(Snapshot(running)));

    private static DashboardViewModel CreateViewModel(
        RecordingPlcTelemetry plc,
        QuietPrompt? prompt = null,
        RecordingJog? jog = null,
        RobotSnapshot? robot = null,
        IStationStartInterlock? startInterlock = null)
    {
        var vm = new DashboardViewModel(
            new StubRobotTelemetry(robot ?? DisconnectedRobot()),
            plc,
            new StubAlarms(),
            jog ?? new RecordingJog(),
            prompt ?? new QuietPrompt(),
            new ImmediateDispatcher(),
            startInterlock: startInterlock)
        {
            ResetHoldAfterPlc = TimeSpan.Zero
        };
        return vm;
    }

    private static RobotSnapshot DisconnectedRobot(string? safety = null) =>
        Robot(LinkState.Disconnected, safety);

    private static RobotSnapshot LinkedRobot(string safety = "NORMAL") =>
        Robot(LinkState.Connected, safety);

    private static RobotSnapshot Robot(LinkState dashboard, string? safety)
    {
        var now = DateTimeOffset.UtcNow;
        return new RobotSnapshot(
            now,
            dashboard == LinkState.Connected
                ? new ChannelHealth(ChannelIds.RobotDashboard, LinkState.Connected, now, TimeSpan.Zero, null)
                : ChannelHealth.Disconnected(ChannelIds.RobotDashboard),
            ChannelHealth.Disconnected(ChannelIds.RobotRtde),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            safety is null
                ? TimedValue<string>.Unavailable()
                : TimedValue<string>.Live(safety, now),
            TimedValue<string>.Unavailable(),
            TimedValue<TcpPose>.Unavailable(),
            TimedValue<JointPose>.Unavailable(),
            TimedValue<double>.Unavailable(),
            null,
            TimedValue<uint>.Unavailable());
    }

    private static PlcSnapshot Snapshot(bool running)
    {
        var now = DateTimeOffset.UtcNow;
        var tags = new Dictionary<string, PlcValue>
        {
            [PlcLogicalKeys.ProcessRunning] = new(
                PlcLogicalKeys.ProcessRunning,
                running,
                now,
                Freshness.Live)
        };
        return new PlcSnapshot(
            now,
            new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
            null);
    }

    private sealed class RecordingPlcTelemetry : IPlcTelemetry, IObservable<PlcSnapshot>
    {
        private readonly List<IObserver<PlcSnapshot>> _observers = [];

        public RecordingPlcTelemetry(PlcSnapshot current) => Current = current;

        public PlcSnapshot Current { get; private set; }

        public void Publish(PlcSnapshot snapshot)
        {
            Current = snapshot;
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(snapshot);
            }
        }

        public List<PlcWriteRequest> Writes { get; } = [];

        public List<string>? Trace { get; set; }

        public WriteOutcome WriteOutcome { get; set; } = WriteOutcome.Accepted;

        public string? WriteMessage { get; set; }

        public IObservable<PlcSnapshot> Snapshots => this;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
        {
            Writes.Add(request);
            Trace?.Add("plc");
            return Task.FromResult(new WriteResult(WriteOutcome, request.CorrelationId, WriteMessage));
        }

        private IDisposable Subscribe(IObserver<PlcSnapshot> observer)
        {
            _observers.Add(observer);
            observer.OnNext(Current);
            return Empty.Instance;
        }

        IDisposable IObservable<PlcSnapshot>.Subscribe(IObserver<PlcSnapshot> observer) => Subscribe(observer);
    }

    private sealed class StubRobotTelemetry : IRobotTelemetry
    {
        public StubRobotTelemetry(RobotSnapshot current) => Current = current;

        public RobotSnapshot Current { get; }

        public IObservable<RobotSnapshot> Snapshots { get; } = NeverRobot.Instance;

        private sealed class NeverRobot : IObservable<RobotSnapshot>
        {
            public static readonly NeverRobot Instance = new();

            public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => Empty.Instance;
        }
    }

    private sealed class RecordingJog : IRobotJogService
    {
        public List<string> Actions { get; } = [];

        public List<string>? Trace { get; set; }

        public bool ArriveHome { get; set; } = true;

        public IReadOnlyList<SavedJogPose> Slots { get; } = SavedJogPose.EmptySlots();

        public bool IsFreedriveActive => false;

        public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<JogResult> SaveCurrentAsync(int slot, RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> GoToAsync(int slot, RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> InitializeAsync(
            RobotSnapshot snapshot,
            Action<string>? progress = null,
            CancellationToken cancellationToken = default)
        {
            Record("initialize");
            return Task.FromResult(JogResult.Ok("initialized"));
        }

        public Task<JogResult> StopProgramAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            Record("stop");
            return Task.FromResult(JogResult.Ok("Stopped"));
        }

        public Task<JogResult> GoHomeAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            Record("home");
            return Task.FromResult(JogResult.Ok("Moving to Home."));
        }

        public Task<JogResult> SetBaseZThenGoHomeAsync(
            RobotSnapshot snapshot,
            Func<RobotSnapshot> live,
            CancellationToken cancellationToken = default)
        {
            Record("z-home");
            return Task.FromResult(
                ArriveHome
                    ? JogResult.Ok("At Home (RTDE pose).")
                    : JogResult.Fail("Timed out waiting for Home on RTDE pose. PLC reset was not sent."));
        }

        private void Record(string action)
        {
            Actions.Add(action);
            Trace?.Add(action);
        }

        public Task<JogResult> EnableFreedriveAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> EndFreedriveAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public void StopFreedrive()
        {
        }

        public Task<JogResult> DeleteAsync(int slot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));
    }

    private sealed class QuietPrompt : IUserPrompt
    {
        public int InformCalls { get; private set; }

        public bool Confirm(string title, string message) => true;

        public void Inform(string title, string message) => InformCalls++;
    }

    private sealed class ImmediateDispatcher : IUiDispatcher
    {
        public bool CheckAccess() => true;

        public void Post(Action action) => action();

        public void Invoke(Action action) => action();

        public T Invoke<T>(Func<T> func) => func();

        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
    }

    private sealed class StubAlarms : IAlarmStore
    {
        public Task RaiseAsync(AlarmRecord alarm, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ClearAsync(string alarmId, DateTimeOffset clearedUtc, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<AlarmRecord>> QueryAsync(AlarmQuery query, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AlarmRecord>>([]);

        public Task<int> CountActiveAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class Empty : IDisposable
    {
        public static readonly Empty Instance = new();

        public void Dispose()
        {
        }
    }
}
