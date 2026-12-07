using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Settings;
using UrHmi.Presentation.Shell;

namespace UrHmi.Presentation.Tests;

public sealed class SettingsViewModelTests
{
    [Fact]
    public void Atornillado_card_shows_tools_host_as_spinbridge_opc_ua_not_the_ur()
    {
        var configuration = HmiConfiguration.CreateDefault() with
        {
            Tools = new ToolsConfiguration("screwdriver", ["screwdriver"], "192.168.37.9")
        };

        using var sut = new SettingsViewModel(
            configuration,
            new StubRobotTelemetry(),
            new StubRobotControl(),
            new ImmediateDispatcher());

        Assert.Equal("192.168.37.105", sut.RobotIp);
        Assert.Equal("192.168.37.9", sut.SpinBridgeIp);
        Assert.Equal("opc.tcp://192.168.37.9:4840", sut.SpinBridgeOpcEndpoint);
        Assert.NotEqual(sut.RobotIp, sut.SpinBridgeIp);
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
                "not probed"));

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
