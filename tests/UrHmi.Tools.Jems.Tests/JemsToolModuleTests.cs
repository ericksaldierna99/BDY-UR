using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Tests;

public sealed class JemsToolModuleTests
{
    [Fact]
    public void Module_identity_stays_in_the_plugin()
    {
        var module = new JemsToolModule(_ => NullJemsAuthClient.Instance);

        Assert.Equal("jems", module.Id);
        Assert.Equal("JEMS", module.DisplayName);
        Assert.Empty(module.RequiredPlcTags);
        Assert.False(module.ShowInToolManagement);
        Assert.False(typeof(IToolViewFactory).IsAssignableFrom(typeof(JemsToolModule)));
    }

    [Fact]
    public void CreateViewModel_returns_the_plugin_view_model()
    {
        var module = new JemsToolModule(_ => NullJemsAuthClient.Instance);

        using var vm = Assert.IsType<JemsViewModel>(module.CreateViewModel(new FakeHost()));

        Assert.Equal(string.Empty, vm.User);
        Assert.Equal(string.Empty, vm.Password);
        Assert.Equal(string.Empty, vm.Answer);
        Assert.Equal(string.Empty, vm.TestSn);
        Assert.Equal(string.Empty, vm.GetInfoAnswer);
        Assert.Equal(string.Empty, vm.UserToken);
    }

    [Fact]
    public void AttachHost_wires_station_gate_without_opening_the_tool_view()
    {
        var module = new JemsToolModule(_ => NullJemsAuthClient.Instance);

        module.AttachHost(new FakeHost());

        Assert.Null(module.GetType().Assembly.GetType("UrHmi.Presentation.Dashboard.DashboardViewModel"));
    }
}

internal sealed class FakeHost : IToolHost, IAlarmSink
{
    public IObservable<PlcSnapshot> Plc { get; } = new Never<PlcSnapshot>();

    public IObservable<RobotSnapshot> Robot { get; } = new Never<RobotSnapshot>();

    public IAlarmSink Alarms => this;

    public Task<WriteResult> WritePlcAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));

    void IAlarmSink.Raise(AlarmRecord alarm)
    {
    }

    void IAlarmSink.Clear(string alarmId, DateTimeOffset clearedUtc)
    {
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
