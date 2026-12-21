using UrHmi.Application.Authorization;
using UrHmi.Application.Jog;
using UrHmi.Application.Telemetry;
using UrHmi.Application.Tools;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Tests;

public sealed class ToolHostTests
{
    [Fact]
    public async Task Write_is_rejected_without_process_permission()
    {
        var channel = new RecordingPlcChannel();
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            channel,
            new DenyAuthorization());

        var result = await host.WritePlcAsync(new PlcWriteRequest("c1", new Dictionary<string, object?>()));

        Assert.Equal(WriteOutcome.Rejected, result.Outcome);
        Assert.Contains("permission", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(channel.Writes);
    }

    [Fact]
    public async Task Write_is_forwarded_to_the_plc_channel_when_permitted()
    {
        var channel = new RecordingPlcChannel
        {
            Result = new WriteResult(WriteOutcome.Accepted, "c2", "ok")
        };
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            channel,
            new AllowAuthorization());
        var request = new PlcWriteRequest(
            "c2",
            new Dictionary<string, object?> { ["tag"] = true });

        var result = await host.WritePlcAsync(request);

        Assert.Equal(WriteOutcome.Accepted, result.Outcome);
        var written = Assert.Single(channel.Writes);
        Assert.Same(request, written);
    }

    [Fact]
    public void AttachTelemetry_exposes_barcode_and_tightening_without_breaking_writes()
    {
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            new RecordingPlcChannel(),
            new AllowAuthorization());

        Assert.Null(host.Barcode);
        Assert.Null(host.Tightening);
        Assert.Null(host.Screwing);

        host.AttachTelemetry(NullBarcodeTelemetry.Instance, NullTighteningTelemetry.Instance);
        host.AttachScrewing(NullScrewingMeasurements.Instance);

        Assert.Same(NullBarcodeTelemetry.Instance, host.Barcode);
        Assert.Same(NullTighteningTelemetry.Instance, host.Tightening);
        Assert.Same(NullScrewingMeasurements.Instance, host.Screwing);
        Assert.Equal(ScrewLimits.CreateDefault(), host.ScrewLimits);
        Assert.False(host.SkipJems);
    }

    [Fact]
    public void Skip_jems_comes_from_process_configuration()
    {
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            new RecordingPlcChannel(),
            new AllowAuthorization(),
            configuration: HmiConfiguration.CreateDefault() with
            {
                Process = HmiConfiguration.CreateDefault().Process with { SkipJems = true }
            });

        Assert.True(host.SkipJems);
        host.SkipJems = false;
        Assert.False(host.SkipJems);
    }

    [Fact]
    public async Task Stop_station_pulses_button_stop_and_halts_the_ur_program()
    {
        var channel = new RecordingPlcChannel
        {
            Result = new WriteResult(WriteOutcome.Accepted, "stop", "ok")
        };
        var jog = new RecordingJog();
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            channel,
            new AllowAuthorization(),
            jog);

        await host.StopStationAsync();

        var write = Assert.Single(channel.Writes);
        Assert.Equal(true, write.Tags[PlcLogicalKeys.ButtonStop]);
        Assert.Equal(1, jog.StopProgramCalls);
    }

    [Fact]
    public async Task Stop_station_blocks_start_until_reset()
    {
        var interlock = new StationStartInterlock();
        var host = new ToolHost(
            new StubPlcTelemetry(),
            new StubRobotTelemetry(),
            new StubAlarms(),
            new RecordingPlcChannel { Result = new WriteResult(WriteOutcome.Accepted, "stop", "ok") },
            new AllowAuthorization(),
            new RecordingJog(),
            interlock);

        Assert.False(interlock.IsStartBlocked);
        await host.StopStationAsync();
        Assert.True(interlock.IsStartBlocked);

        interlock.ReleaseAfterReset();
        Assert.False(interlock.IsStartBlocked);
    }

    private sealed class AllowAuthorization : IAuthorizationService
    {
        public bool HasProcessChangePermission() => true;
    }

    private sealed class DenyAuthorization : IAuthorizationService
    {
        public bool HasProcessChangePermission() => false;
    }

    private sealed class RecordingPlcChannel : IPlcChannel
    {
        public List<PlcWriteRequest> Writes { get; } = [];

        public WriteResult Result { get; set; } =
            new(WriteOutcome.Accepted, "c", null);

        public ChannelHealth Health { get; } = ChannelHealth.Disconnected(ChannelIds.Plc);

        public IObservable<PlcSnapshot> Snapshots { get; } = NeverPlc.Instance;

        public Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ReadProcessAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
        {
            Writes.Add(request);
            return Task.FromResult(Result);
        }

        public Task DisconnectAsync() => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StubPlcTelemetry : IPlcTelemetry
    {
        public PlcSnapshot Current { get; } = PlcSnapshot.Empty(DateTimeOffset.UtcNow);

        public IObservable<PlcSnapshot> Snapshots { get; } = NeverPlc.Instance;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));
    }

    private sealed class StubRobotTelemetry : IRobotTelemetry
    {
        public RobotSnapshot Current { get; } = RobotSnapshot.Empty(DateTimeOffset.UtcNow);

        public IObservable<RobotSnapshot> Snapshots { get; } = NeverRobot.Instance;
    }

    private sealed class StubAlarms : IAlarmSink
    {
        public void Raise(AlarmRecord alarm)
        {
        }

        public void Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }

    private sealed class NeverPlc : IObservable<PlcSnapshot>
    {
        public static readonly NeverPlc Instance = new();

        public IDisposable Subscribe(IObserver<PlcSnapshot> observer) => Empty.Instance;
    }

    private sealed class NeverRobot : IObservable<RobotSnapshot>
    {
        public static readonly NeverRobot Instance = new();

        public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => Empty.Instance;
    }

    private sealed class Empty : IDisposable
    {
        public static readonly Empty Instance = new();

        public void Dispose()
        {
        }
    }

    private sealed class RecordingJog : IRobotJogService
    {
        public int StopProgramCalls { get; private set; }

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

        public Task<JogResult> StopProgramAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            StopProgramCalls++;
            return Task.FromResult(JogResult.Ok("Stopped"));
        }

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
}
