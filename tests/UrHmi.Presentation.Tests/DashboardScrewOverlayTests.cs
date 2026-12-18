using UrHmi.Application.Jog;
using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Dashboard;
using UrHmi.Presentation.Shell;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Tests;

public sealed class DashboardScrewOverlayTests
{
    [Fact]
    public void Missing_bolt_tag_shows_placeholder_title_and_grey_screws()
    {
        using var sut = CreateViewModel(bolt: null);

        Assert.Equal("Screw #—", sut.ScrewTitleText);
        Assert.Equal("—", sut.SerialNumberText);
        Assert.Equal(17, sut.Screws.Count);
        Assert.All(sut.Screws, screw => Assert.Equal(ScrewOverlayKind.Pending, screw.Kind));
        Assert.Equal("—", sut.TorqueText);
    }

    [Fact]
    public void Bolt_tracker_sets_title_and_yellow_current_screw()
    {
        using var sut = CreateViewModel(bolt: 5);

        Assert.Equal("Screw #5", sut.ScrewTitleText);
        Assert.Equal(ScrewOverlayKind.Current, sut.Screws[4].Kind);
        Assert.Equal(ScrewOverlayKind.Pending, sut.Screws[0].Kind);
    }

    [Fact]
    public void In_range_spin_result_turns_current_screw_green()
    {
        var tightening = new FeedTightening();
        var plc = new FeedPlc(Snapshot(3));
        using var sut = CreateViewModel(plc, tightening);

        Assert.Equal(ScrewOverlayKind.Current, sut.Screws[2].Kind);

        tightening.Publish(Sample(4.2, 120, 6));

        Assert.Equal("Screw #3", sut.ScrewTitleText);
        Assert.Equal("4.20", sut.TorqueText);
        Assert.Equal("120.0", sut.AngleText);
        Assert.Equal("6.00", sut.DepthText);
        Assert.Equal(ScrewOverlayKind.Pass, sut.Screws[2].Kind);
    }

    [Fact]
    public void Out_of_range_depth_turns_current_screw_red()
    {
        var tightening = new FeedTightening();
        using var sut = CreateViewModel(new FeedPlc(Snapshot(1)), tightening);

        tightening.Publish(Sample(4.2, 120, 40));

        Assert.Equal(ScrewOverlayKind.Fail, sut.Screws[0].Kind);
    }

    [Fact]
    public void Last_serial_number_shows_above_the_pcb()
    {
        var barcode = new FeedBarcode();
        using var sut = CreateViewModel(new FeedPlc(Snapshot(2)), new FeedTightening(), barcode);

        Assert.Equal("—", sut.SerialNumberText);

        var now = DateTimeOffset.UtcNow;
        barcode.Publish(new BarcodeSnapshot(
            new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<string>.Live("SN-17", now)));

        Assert.Equal("SN-17", sut.SerialNumberText);
        Assert.Equal("Screw #2", sut.ScrewTitleText);
    }

    [Fact]
    public void Screw_success_and_failed_boxes_stay_grey_without_plc_tags()
    {
        var tightening = new FeedTightening();
        using var sut = CreateViewModel(new FeedPlc(Snapshot(1)), tightening);

        tightening.Publish(Sample(4.2, 120, 6));

        Assert.Equal("Screw Success", sut.ScrewSuccessText);
        Assert.Equal("Screw failed", sut.ScrewFailedText);
        Assert.False(sut.ScrewSuccessActive);
        Assert.False(sut.ScrewFailedActive);

        var root = FindRepoRoot();
        var viewModel = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Presentation", "Dashboard", "DashboardViewModel.cs"));
        var xaml = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Ui", "Views", "DashboardView.xaml"));
        var keys = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Plc", "PlcLogicalKeys.cs"));
        var hmiJson = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "hmi.json"));
        var applyStart = viewModel.IndexOf("private void ApplyScrewOverlay", StringComparison.Ordinal);
        var applyEnd = viewModel.IndexOf("private void ApplySerialNumber", StringComparison.Ordinal);
        var apply = viewModel[applyStart..applyEnd];
        Assert.Contains("{Binding ScrewSuccessText}", xaml, StringComparison.Ordinal);
        Assert.Contains("{Binding ScrewFailedText}", xaml, StringComparison.Ordinal);
        Assert.Contains("OverlayScrewSuccessBoxStyle", xaml, StringComparison.Ordinal);
        Assert.Contains("OverlayScrewFailedBoxStyle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrewSuccess", keys, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrewFailed", keys, StringComparison.Ordinal);
        Assert.DoesNotContain("screw.success", hmiJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("screw.failed", hmiJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ScrewSuccessActive", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrewFailedActive", apply, StringComparison.Ordinal);
        Assert.DoesNotContain("PlcLogicalKeys", apply, StringComparison.Ordinal);
    }

    [Fact]
    public void Overlay_does_not_import_screwdriver_types()
    {
        var presentation = typeof(DashboardViewModel).Assembly;
        Assert.DoesNotContain(
            presentation.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.Screwdriver");
        Assert.DoesNotContain(
            presentation.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.DataMan");
        Assert.DoesNotContain(
            presentation.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.ScrewingDatabase");
        Assert.Null(presentation.GetType("UrHmi.Tools.Screwdriver.SpinBridgeReading"));
        Assert.Null(presentation.GetType("UrHmi.Tools.DataMan.DataManProtocol"));
        Assert.Null(presentation.GetType("UrHmi.Tools.ScrewingDatabase.ScrewingLog"));
    }

    private static DashboardViewModel CreateViewModel(int? bolt) =>
        CreateViewModel(new FeedPlc(Snapshot(bolt)), new FeedTightening());

    private static DashboardViewModel CreateViewModel(
        FeedPlc plc,
        FeedTightening tightening,
        FeedBarcode? barcode = null) =>
        new(
            new StubRobotTelemetry(EmptyRobot()),
            plc,
            new StubAlarms(),
            new IdleJog(),
            new QuietPrompt(),
            new ImmediateDispatcher(),
            HmiConfiguration.CreateDefault(),
            tightening,
            barcode);

    private static PlcSnapshot Snapshot(int? bolt)
    {
        var now = DateTimeOffset.UtcNow;
        if (bolt is null)
        {
            return new PlcSnapshot(
                now,
                new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<IReadOnlyDictionary<string, PlcValue>>.Unavailable(),
                null);
        }

        var tags = new Dictionary<string, PlcValue>
        {
            [PlcLogicalKeys.ProcessBolt] = new(PlcLogicalKeys.ProcessBolt, bolt.Value, now, Freshness.Live)
        };
        return new PlcSnapshot(
            now,
            new ChannelHealth(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
            null);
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

    private static RobotSnapshot EmptyRobot()
    {
        var now = DateTimeOffset.UtcNow;
        return new RobotSnapshot(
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
            null);
    }

    private sealed class FeedPlc : IPlcTelemetry, IObservable<PlcSnapshot>
    {
        private readonly List<IObserver<PlcSnapshot>> _observers = [];

        public FeedPlc(PlcSnapshot current) => Current = current;

        public PlcSnapshot Current { get; private set; }

        public IObservable<PlcSnapshot> Snapshots => this;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null));

        public IDisposable Subscribe(IObserver<PlcSnapshot> observer)
        {
            _observers.Add(observer);
            observer.OnNext(Current);
            return new Unsub(() => _observers.Remove(observer));
        }
    }

    private sealed class FeedBarcode : IBarcodeTelemetry, IObservable<BarcodeSnapshot>
    {
        private readonly List<IObserver<BarcodeSnapshot>> _observers = [];

        public BarcodeSnapshot Current { get; private set; } = BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots => this;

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
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(snapshot);
            }
        }

        public IDisposable Subscribe(IObserver<BarcodeSnapshot> observer)
        {
            _observers.Add(observer);
            observer.OnNext(Current);
            return new Unsub(() => _observers.Remove(observer));
        }
    }

    private sealed class FeedTightening : ITighteningTelemetry, IObservable<TighteningSnapshot>
    {
        private readonly List<IObserver<TighteningSnapshot>> _observers = [];

        public TighteningSnapshot Current { get; private set; } = TighteningSnapshot.Unavailable();

        public IObservable<TighteningSnapshot> Snapshots => this;

        public void Publish(TighteningSnapshot snapshot)
        {
            Current = snapshot;
            foreach (var observer in _observers.ToArray())
            {
                observer.OnNext(snapshot);
            }
        }

        public IDisposable Subscribe(IObserver<TighteningSnapshot> observer)
        {
            _observers.Add(observer);
            observer.OnNext(Current);
            return new Unsub(() => _observers.Remove(observer));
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

            public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => new Unsub(() => { });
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

    private sealed class Unsub : IDisposable
    {
        private readonly Action _dispose;

        public Unsub(Action dispose) => _dispose = dispose;

        public void Dispose() => _dispose();
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UrHmi.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate UrHmi.slnx from " + AppContext.BaseDirectory);
    }
}
