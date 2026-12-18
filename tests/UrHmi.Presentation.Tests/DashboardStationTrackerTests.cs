using UrHmi.Application.Jog;
using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Dashboard;
using UrHmi.Presentation.Shell;

namespace UrHmi.Presentation.Tests;

public sealed class DashboardStationTrackerTests
{
    [Fact]
    public void Tracker_zero_shows_ready_to_start()
    {
        using var sut = CreateViewModel(0);

        Assert.Equal("Ready to start", sut.StationStatusText);
        Assert.Equal(string.Empty, sut.StationStatusCaption);
    }

    [Fact]
    public void Tracker_unknown_shows_the_number()
    {
        using var sut = CreateViewModel(9);

        Assert.Equal("9", sut.StationStatusText);
    }

    [Fact]
    public void Missing_tracker_stays_placeholder()
    {
        using var sut = CreateViewModel(tracker: null);

        Assert.Equal("—", sut.StationStatusText);
        Assert.Equal("sin dato", sut.StationStatusCaption);
    }

    [Fact]
    public void Stale_tracker_keeps_last_label()
    {
        using var sut = CreateViewModel(4, Freshness.Stale);

        Assert.Equal("Moving to Bolt", sut.StationStatusText);
        Assert.Equal("dato no actualizado", sut.StationStatusCaption);
    }

    private static DashboardViewModel CreateViewModel(int? tracker, Freshness freshness = Freshness.Live)
    {
        var now = DateTimeOffset.UtcNow;
        Dictionary<string, PlcValue>? tags = null;
        if (tracker is { } code)
        {
            tags = new Dictionary<string, PlcValue>
            {
                [PlcLogicalKeys.ProcessTracker] = new(PlcLogicalKeys.ProcessTracker, code, now, freshness)
            };
        }

        var snapshot = new PlcSnapshot(
            now,
            new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
            tags is null
                ? TimedValue<IReadOnlyDictionary<string, PlcValue>>.Unavailable()
                : new TimedValue<IReadOnlyDictionary<string, PlcValue>>(tags, now, freshness),
            null);

        return new DashboardViewModel(
            new StubRobotTelemetry(new RobotSnapshot(
                now,
                ChannelHealth.Disconnected(ChannelIds.RobotDashboard),
                ChannelHealth.Disconnected(ChannelIds.RobotRtde),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<string>.Unavailable(),
                TimedValue<TcpPose>.Unavailable(),
                TimedValue<JointPose>.Unavailable(),
                TimedValue<double>.Unavailable(),
                null,
                TimedValue<uint>.Unavailable())),
            new StubPlc(snapshot),
            new StubAlarms(),
            new IdleJog(),
            new QuietPrompt(),
            new ImmediateDispatcher());
    }

    private sealed class StubPlc : IPlcTelemetry
    {
        public StubPlc(PlcSnapshot current) => Current = current;

        public PlcSnapshot Current { get; }

        public IObservable<PlcSnapshot> Snapshots { get; } = Never.Instance;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null));

        private sealed class Never : IObservable<PlcSnapshot>
        {
            public static readonly Never Instance = new();

            public IDisposable Subscribe(IObserver<PlcSnapshot> observer) => Empty.Instance;
        }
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

    private sealed class IdleJog : IRobotJogService
    {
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
            CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> StopProgramAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> GoHomeAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

        public Task<JogResult> SetBaseZThenGoHomeAsync(
            RobotSnapshot snapshot,
            Func<RobotSnapshot> live,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(JogResult.Ok("unused"));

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
        public bool Confirm(string title, string message) => true;

        public void Inform(string title, string message)
        {
        }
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
