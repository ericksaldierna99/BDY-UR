using UrHmi.Domain;
using UrHmi.Domain.Plc;

namespace UrHmi.Domain.Tests;

public sealed class PlcSnapshotTests
{
    [Fact]
    public void Disconnect_does_not_rewrite_process_running_to_stopped()
    {
        var lastValid = DateTimeOffset.Parse("2026-12-02T16:00:00Z");
        var tags = new Dictionary<string, PlcValue>
        {
            [PlcLogicalKeys.ProcessRunning] = new(PlcLogicalKeys.ProcessRunning, true, lastValid, Freshness.Stale)
        };

        var snapshot = new PlcSnapshot(
            DateTimeOffset.UtcNow,
            ChannelHealth.Disconnected(ChannelIds.Plc, "socket closed"),
            new TimedValue<IReadOnlyDictionary<string, PlcValue>>(tags, lastValid, Freshness.Stale),
            LastWrite: null);

        Assert.Equal(LinkState.Disconnected, snapshot.Channel.Link);
        Assert.Equal(true, tags[PlcLogicalKeys.ProcessRunning].Value);
        Assert.Equal(Freshness.Stale, tags[PlcLogicalKeys.ProcessRunning].Freshness);
        Assert.NotEqual(false, tags[PlcLogicalKeys.ProcessRunning].Value);
    }

    [Fact]
    public void Empty_snapshot_marks_tags_unavailable()
    {
        var snapshot = PlcSnapshot.Empty(DateTimeOffset.UtcNow);

        Assert.Equal(LinkState.Disconnected, snapshot.Channel.Link);
        Assert.Equal(Freshness.Unavailable, snapshot.Tags.Freshness);
        Assert.Null(snapshot.Tags.Value);
    }
}
