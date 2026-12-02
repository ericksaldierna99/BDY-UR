using Microsoft.Extensions.Logging.Abstractions;
using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;

namespace UrHmi.Application.Tests;

public sealed class PlcTelemetryServiceTests
{
    [Fact]
    public async Task Empty_plc_ip_does_not_connect_ethernetip()
    {
        var channel = new FakePlcChannel();
        var alarms = new FakeAlarmSink();
        var sut = new PlcTelemetryService(
            channel,
            alarms,
            UnconfiguredEthernetIp(),
            NullLogger<PlcTelemetryService>.Instance);

        await sut.StartAsync(CancellationToken.None);
        await Task.Delay(150);
        await sut.StopAsync(CancellationToken.None);

        Assert.Equal(0, channel.ConnectCalls);
        Assert.Equal(LinkState.Disconnected, sut.Current.Channel.Link);
        Assert.Empty(alarms.Raised);
    }

    [Fact]
    public async Task Write_without_ip_is_rejected_and_does_not_open_a_session()
    {
        var channel = new FakePlcChannel();
        var sut = new PlcTelemetryService(
            channel,
            new FakeAlarmSink(),
            UnconfiguredEthernetIp(),
            NullLogger<PlcTelemetryService>.Instance);

        var result = await sut.WriteAsync(new PlcWriteRequest(
            "corr-1",
            new Dictionary<string, object?> { [PlcLogicalKeys.ButtonStart] = true }));

        Assert.Equal(WriteOutcome.Rejected, result.Outcome);
        Assert.Equal(0, channel.WriteCalls);
        Assert.Equal(0, channel.ConnectCalls);
    }

    private static HmiConfiguration UnconfiguredEthernetIp() =>
        HmiConfiguration.CreateDefault() with
        {
            Plc = HmiConfiguration.CreateDefault().Plc with { Ip = string.Empty, Transport = "ethernetip" }
        };

    private sealed class FakePlcChannel : IPlcChannel
    {
        public int ConnectCalls { get; private set; }

        public int WriteCalls { get; private set; }

        public ChannelHealth Health { get; private set; } = ChannelHealth.Disconnected(ChannelIds.Plc);

        public IObservable<PlcSnapshot> Snapshots { get; } = new SilentObservable<PlcSnapshot>();

        public Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
        {
            ConnectCalls++;
            Health = new ChannelHealth(ChannelIds.Plc, LinkState.Connected, DateTimeOffset.UtcNow, TimeSpan.Zero, null);
            return Task.CompletedTask;
        }

        public Task DisconnectAsync()
        {
            Health = ChannelHealth.Disconnected(ChannelIds.Plc);
            return Task.CompletedTask;
        }

        public Task ReadProcessAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
        {
            WriteCalls++;
            return Task.FromResult(new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeAlarmSink : IAlarmSink
    {
        public List<AlarmRecord> Raised { get; } = [];

        public void Raise(AlarmRecord alarm) => Raised.Add(alarm);

        public void Clear(string alarmId, DateTimeOffset clearedUtc)
        {
        }
    }

    private sealed class SilentObservable<T> : IObservable<T>
    {
        public IDisposable Subscribe(IObserver<T> observer) => Empty.Instance;

        private sealed class Empty : IDisposable
        {
            public static readonly Empty Instance = new();

            public void Dispose()
            {
            }
        }
    }
}
