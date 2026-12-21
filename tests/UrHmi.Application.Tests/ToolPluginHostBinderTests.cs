using UrHmi.Application.Tools;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tests;

public sealed class ToolPluginHostBinderTests
{
    [Fact]
    public void Binder_attaches_telemetry_and_notifies_enabled_modules()
    {
        var tool = new AttachableTool("screwing-database", "Screwing Database");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("screwing-database", ["screwing-database"]));
        var host = new StubHost();

        _ = new ToolPluginHostBinder(host, catalog);

        Assert.Same(catalog.Barcode, host.Barcode);
        Assert.Same(catalog.Tightening, host.Tightening);
        Assert.Same(catalog.Screwing, host.Screwing);
        Assert.Equal(1, tool.AttachCalls);
        Assert.Same(host, tool.AttachedHost);
    }

    private sealed class AttachableTool : IToolModule
    {
        public AttachableTool(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int AttachCalls { get; private set; }

        public IToolHost? AttachedHost { get; private set; }

        public object CreateViewModel(IToolHost host) => new object();

        public void AttachHost(IToolHost host)
        {
            AttachCalls++;
            AttachedHost = host;
        }
    }

    private sealed class StubHost : IToolHost
    {
        public IObservable<PlcSnapshot> Plc { get; } = NeverPlc.Instance;

        public IObservable<RobotSnapshot> Robot { get; } = NeverRobot.Instance;

        public IAlarmSink Alarms { get; } = new NullAlarms();

        public IBarcodeTelemetry? Barcode { get; private set; }

        public ITighteningTelemetry? Tightening { get; private set; }

        public IScrewingMeasurements? Screwing { get; private set; }

        public Task<WriteResult> WritePlcAsync(
            PlcWriteRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "test"));

        public void AttachTelemetry(IBarcodeTelemetry barcode, ITighteningTelemetry tightening)
        {
            Barcode = barcode;
            Tightening = tightening;
        }

        public void AttachScrewing(IScrewingMeasurements measurements) => Screwing = measurements;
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

    private sealed class NeverPlc : IObservable<PlcSnapshot>
    {
        public static readonly NeverPlc Instance = new();

        public IDisposable Subscribe(IObserver<PlcSnapshot> observer) => Nop.Instance;
    }

    private sealed class NeverRobot : IObservable<RobotSnapshot>
    {
        public static readonly NeverRobot Instance = new();

        public IDisposable Subscribe(IObserver<RobotSnapshot> observer) => Nop.Instance;
    }

    private sealed class Nop : IDisposable
    {
        public static readonly Nop Instance = new();

        public void Dispose()
        {
        }
    }
}
