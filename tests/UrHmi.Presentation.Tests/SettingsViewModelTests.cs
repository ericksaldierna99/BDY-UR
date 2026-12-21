using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Settings;
using UrHmi.Presentation.Shell;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Tests;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void Skip_jems_defaults_off()
    {
        using var sut = CreateViewModel(new RecordingBarcode());

        Assert.False(sut.SkipJems);
        Assert.Null(sut.SkipJemsError);
    }

    [Fact]
    public async Task Skip_jems_toggle_sets_host_and_persists()
    {
        var host = new RecordingHost();
        var store = new RecordingConfigStore(HmiConfiguration.CreateDefault());
        using var sut = CreateViewModel(new RecordingBarcode(), host, store);

        Assert.False(sut.SkipJems);
        sut.SkipJems = true;
        await WaitForAsync(() => store.Saved is not null);

        Assert.True(host.SkipJems);
        Assert.True(store.Saved!.Process.SkipJems);
        Assert.Null(sut.SkipJemsError);
    }

    [Fact]
    public void Settings_view_names_the_skip_jems_control()
    {
        var xaml = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "UrHmi.Ui", "Views", "SettingsView.xaml"));
        Assert.Contains("Content=\"Skip JEMS\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Binding SkipJems", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void DataMan_card_shows_plugin_host_port_and_model()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        Assert.Equal("DM80-D2A48A", sut.DataManModelText);
        Assert.Equal(string.Empty, sut.DataManHostText);
        Assert.Equal("23", sut.DataManTcpPortText);
        Assert.Null(sut.DataManEndpointError);
    }

    [Fact]
    public void Blank_port_hard_defaults_to_23()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        sut.DataManTcpPortText = string.Empty;

        Assert.Equal("23", sut.DataManTcpPortText);
        Assert.Equal(23, barcode.Port);
        Assert.Null(sut.DataManEndpointError);
    }

    [Fact]
    public void Changing_host_is_forwarded_to_barcode_telemetry()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        sut.DataManHostText = "127.0.0.1";

        Assert.Equal("127.0.0.1", barcode.Host);
        Assert.Equal(23, barcode.Port);
        Assert.Null(sut.DataManEndpointError);
    }

    [Fact]
    public void Com_port_as_host_surfaces_on_the_settings_card()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        sut.DataManHostText = "COM3";

        Assert.Equal(string.Empty, barcode.Host);
        Assert.Contains("COM", sut.DataManEndpointError, StringComparison.OrdinalIgnoreCase);
    }

    private static SettingsViewModel CreateViewModel(
        RecordingBarcode barcode,
        IToolHost? host = null,
        IConfigStore? configStore = null) =>
        new(
            HmiConfiguration.CreateDefault(),
            new StubRobotTelemetry(),
            new StubRobotControl(),
            new ImmediateDispatcher(),
            barcode,
            host,
            configStore);

    private static async Task WaitForAsync(Func<bool> match)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(2);
        while (!match())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Skip JEMS was not persisted.");
            }

            await Task.Delay(10);
        }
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

        throw new InvalidOperationException("UrHmi.slnx was not found.");
    }

    private sealed class RecordingBarcode : IBarcodeTelemetry
    {
        public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots { get; } = Never.Instance;

        public string Host { get; private set; } = string.Empty;

        public int Port { get; private set; } = 23;

        public string Model => "DM80-D2A48A";

        public void ApplyEndpoint(string host, int port)
        {
            if (host.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                && host.Length > 3)
            {
                throw new ArgumentException("tcp.host must be empty, an IP, or a host name — not a COM port.", nameof(host));
            }

            Host = host.Trim();
            Port = port;
        }

        public Task TriggerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        private sealed class Never : IObservable<BarcodeSnapshot>
        {
            public static readonly Never Instance = new();

            public IDisposable Subscribe(IObserver<BarcodeSnapshot> observer) => Empty.Instance;
        }

        private sealed class Empty : IDisposable
        {
            public static readonly Empty Instance = new();

            public void Dispose()
            {
            }
        }
    }

    private sealed class StubRobotTelemetry : IRobotTelemetry
    {
        public RobotSnapshot Current { get; } = RobotSnapshot.Empty(DateTimeOffset.UtcNow);

        public IObservable<RobotSnapshot> Snapshots { get; } = Never.Instance;

        private sealed class Never : IObservable<RobotSnapshot>
        {
            public static readonly Never Instance = new();

            public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => Empty.Instance;
        }

        private sealed class Empty : IDisposable
        {
            public static readonly Empty Instance = new();

            public void Dispose()
            {
            }
        }
    }

    private sealed class StubRobotControl : IRobotChannelControl
    {
        public string? PolyscopeVersion => null;

        public Task<RobotChannelProbe> ProbeAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new RobotChannelProbe(
                DateTimeOffset.UtcNow,
                false,
                ChannelHealth.Disconnected(ChannelIds.RobotDashboard),
                ChannelHealth.Disconnected(ChannelIds.RobotRtde),
                null,
                [],
                [],
                "unused"));

        public Task ReconnectAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingHost : IToolHost
    {
        public IObservable<PlcSnapshot> Plc { get; } = NeverPlc.Instance;

        public IObservable<RobotSnapshot> Robot { get; } = NeverRobot.Instance;

        public IAlarmSink Alarms { get; } = new NoAlarms();

        public bool SkipJems { get; set; }

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));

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

        private sealed class NoAlarms : IAlarmSink
        {
            public void Raise(AlarmRecord alarm)
            {
            }

            public void Clear(string alarmId, DateTimeOffset clearedUtc)
            {
            }
        }

        private sealed class Empty : IDisposable
        {
            public static readonly Empty Instance = new();

            public void Dispose()
            {
            }
        }
    }

    private sealed class RecordingConfigStore : IConfigStore
    {
        private HmiConfiguration _current;

        public RecordingConfigStore(HmiConfiguration current) => _current = current;

        public HmiConfiguration? Saved { get; private set; }

        public Task<HmiConfiguration> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_current);

        public Task SaveAsync(HmiConfiguration configuration, CancellationToken cancellationToken = default)
        {
            Saved = configuration;
            _current = configuration;
            return Task.CompletedTask;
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
}
