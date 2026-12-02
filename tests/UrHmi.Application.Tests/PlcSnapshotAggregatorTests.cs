using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Plc;

namespace UrHmi.Application.Tests;

public sealed class PlcSnapshotAggregatorTests
{
    private static readonly TimeSpan StaleTimeout = TimeSpan.FromMilliseconds(1000);

    [Fact]
    public void Disconnect_keeps_last_process_values_and_marks_them_stale()
    {
        var aggregator = new PlcSnapshotAggregator();
        var now = DateTimeOffset.Parse("2026-12-02T16:00:00Z");
        aggregator.SetHealth(Connected(now));
        aggregator.ApplyRead(
            new Dictionary<string, PlcValue>
            {
                [PlcLogicalKeys.ProcessRunning] = new(PlcLogicalKeys.ProcessRunning, true, now, Freshness.Live),
                [PlcLogicalKeys.ProcessReady] = new(PlcLogicalKeys.ProcessReady, true, now, Freshness.Live)
            },
            now,
            lastWrite: null);

        var live = aggregator.Build(now, StaleTimeout);
        Assert.Equal(true, live.Tags.Value![PlcLogicalKeys.ProcessRunning].Value);
        Assert.Equal(Freshness.Live, live.Tags.Value[PlcLogicalKeys.ProcessRunning].Freshness);

        aggregator.SetHealth(ChannelHealth.Disconnected(ChannelIds.Plc, "socket closed"));
        var after = aggregator.Build(now.AddSeconds(1), StaleTimeout);

        Assert.Equal(LinkState.Disconnected, after.Channel.Link);
        Assert.Equal(true, after.Tags.Value![PlcLogicalKeys.ProcessRunning].Value);
        Assert.Equal(Freshness.Stale, after.Tags.Value[PlcLogicalKeys.ProcessRunning].Freshness);
        Assert.Equal(Freshness.Stale, after.Tags.Freshness);
        Assert.NotEqual(false, after.Tags.Value[PlcLogicalKeys.ProcessRunning].Value);
    }

    [Fact]
    public void Open_session_with_late_sample_is_stale_not_disconnected()
    {
        var aggregator = new PlcSnapshotAggregator();
        var now = DateTimeOffset.Parse("2026-12-02T16:00:00Z");
        aggregator.SetHealth(Connected(now));
        aggregator.ApplyRead(
            new Dictionary<string, PlcValue>
            {
                [PlcLogicalKeys.ProcessFaulted] = new(PlcLogicalKeys.ProcessFaulted, false, now, Freshness.Live)
            },
            now,
            lastWrite: null);

        var stale = aggregator.Build(now.AddMilliseconds(1500), StaleTimeout);

        Assert.Equal(LinkState.Connected, stale.Channel.Link);
        Assert.Equal(Freshness.Stale, stale.Tags.Value![PlcLogicalKeys.ProcessFaulted].Freshness);
        Assert.Equal(false, stale.Tags.Value[PlcLogicalKeys.ProcessFaulted].Value);
    }

    [Fact]
    public void Unread_tags_stay_unavailable()
    {
        var aggregator = new PlcSnapshotAggregator();
        aggregator.SetHealth(Connected(DateTimeOffset.UtcNow));

        var snapshot = aggregator.Build(DateTimeOffset.UtcNow, StaleTimeout);

        Assert.Equal(Freshness.Unavailable, snapshot.Tags.Freshness);
        Assert.Null(snapshot.Tags.Value);
    }

    private static ChannelHealth Connected(DateTimeOffset now) =>
        new(ChannelIds.Plc, LinkState.Connected, now, TimeSpan.Zero, null);
}
