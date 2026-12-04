using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Settings;
using UrHmi.Presentation.Shell;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Tests;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void DataMan_card_shows_plugin_port_and_model()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        Assert.Equal("DM80-D2A48A", sut.DataManModelText);
        Assert.Equal("COM3", sut.DataManPortText);
        Assert.Null(sut.DataManPortError);
    }

    [Fact]
    public void Changing_com_port_is_forwarded_to_barcode_telemetry()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        sut.DataManPortText = "COM4";

        Assert.Equal("COM4", barcode.PortName);
        Assert.Null(sut.DataManPortError);
    }

    [Fact]
    public void Invalid_com_port_surfaces_on_the_settings_card()
    {
        var barcode = new RecordingBarcode();
        using var sut = CreateViewModel(barcode);

        sut.DataManPortText = "LPT1";

        Assert.Equal("COM3", barcode.PortName);
        Assert.Contains("COM", sut.DataManPortError, StringComparison.OrdinalIgnoreCase);
    }

    private static SettingsViewModel CreateViewModel(RecordingBarcode barcode) =>
        new(
            HmiConfiguration.CreateDefault(),
            new StubRobotTelemetry(),
            new StubRobotControl(),
            new ImmediateDispatcher(),
            barcode);

    private sealed class RecordingBarcode : IBarcodeTelemetry
    {
        public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots { get; } = Never.Instance;

        public string PortName { get; private set; } = "COM3";

        public string Model => "DM80-D2A48A";

        public void ApplyPortName(string portName)
        {
            if (!portName.StartsWith("COM", StringComparison.OrdinalIgnoreCase)
                || portName.Equals("COM0", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("serial.portName must be a COM port such as COM3.", nameof(portName));
            }

            PortName = portName.Trim();
        }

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
