using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.ScrewingDatabase;

namespace UrHmi.Tools.ScrewingDatabase.Tests;

public sealed class ScrewingDatabaseToolModuleTests
{
    [Fact]
    public void Module_identity_stays_in_the_plugin()
    {
        var module = new ScrewingDatabaseToolModule();

        Assert.Equal("screwing-database", module.Id);
        Assert.Equal("Screwing Database", module.DisplayName);
        Assert.Equal(ScrewOverlayLayout.Count, ScrewingDatabaseToolModule.ScrewCount);
        Assert.Equal(17, ScrewingDatabaseToolModule.ScrewCount);
        Assert.Empty(module.RequiredPlcTags);
        Assert.False(module.ShowInToolManagement);
        Assert.False(typeof(IToolViewFactory).IsAssignableFrom(typeof(ScrewingDatabaseToolModule)));
        Assert.True(typeof(IScrewingMeasurements).IsAssignableFrom(typeof(ScrewingDatabaseToolModule)));
    }

    [Fact]
    public void CreateViewModel_returns_the_plugin_view_model_bound_to_the_log()
    {
        var module = new ScrewingDatabaseToolModule();

        using var vm = Assert.IsType<ScrewingDatabaseViewModel>(module.CreateViewModel(new FakeHost()));

        Assert.Equal("Screwing Database", vm.Title);
        var sample = Assert.Single(vm.Rows);
        Assert.Equal("TEST", sample.SerialNumber);
        Assert.All(sample.Screws, cell => Assert.True(cell.HasResult));
        var row = vm.RecordScrew("SN-1", 1, 1.5, 90, 4);
        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal("1.50 Nm", row.Screws[0].TorqueText);
    }

    [Fact]
    public void AttachHost_starts_recording_without_opening_the_workspace()
    {
        var module = new ScrewingDatabaseToolModule();
        var host = new FakeHost();

        module.AttachHost(host);

        var sample = Assert.Single(module.Log.Rows);
        Assert.Equal("TEST", sample.SerialNumber);
        Assert.Equal(17, sample.Screws.Count);
        Assert.All(sample.Screws, cell => Assert.True(cell.HasResult));
    }
}

internal sealed class FakeHost : IToolHost
{
    public IObservable<PlcSnapshot> Plc { get; } = new Never<PlcSnapshot>();

    public IObservable<RobotSnapshot> Robot { get; } = new Never<RobotSnapshot>();

    public IAlarmSink Alarms { get; } = new NullAlarms();

    public Task<WriteResult> WritePlcAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));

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

internal sealed class Never<T> : IObservable<T>
{
    public IDisposable Subscribe(IObserver<T> observer) => Nop.Instance;
}

internal sealed class Nop : IDisposable
{
    public static readonly Nop Instance = new();

    public void Dispose()
    {
    }
}
