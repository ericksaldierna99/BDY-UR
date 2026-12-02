using UrHmi.Domain;
using UrHmi.Domain.Plc;

namespace UrHmi.Application.Telemetry;

public sealed class PlcSnapshotAggregator
{
    private ChannelHealth _channel = ChannelHealth.Disconnected(ChannelIds.Plc);
    private readonly Dictionary<string, PlcValue> _tags = new(StringComparer.Ordinal);
    private PendingConfirmation? _lastWrite;

    public void SetHealth(ChannelHealth health) => _channel = health;

    public void ApplyRead(IReadOnlyDictionary<string, PlcValue> tags, DateTimeOffset now, PendingConfirmation? lastWrite)
    {
        _lastWrite = lastWrite ?? _lastWrite;
        foreach (var pair in tags)
        {
            if (pair.Value.LastValidUtc is not null && pair.Value.Value is not null)
            {
                _tags[pair.Key] = pair.Value with { Freshness = Freshness.Live, LastValidUtc = now };
            }
            else if (!_tags.ContainsKey(pair.Key))
            {
                _tags[pair.Key] = pair.Value;
            }
        }
    }

    public void RememberWrite(PendingConfirmation? lastWrite)
    {
        if (lastWrite is not null)
        {
            _lastWrite = lastWrite;
        }
    }

    public PlcSnapshot Build(DateTimeOffset now, TimeSpan staleTimeout)
    {
        var linkLive = _channel.Link == LinkState.Connected;
        var health = _channel.WithAge(now);
        var tags = new Dictionary<string, PlcValue>(StringComparer.Ordinal);
        DateTimeOffset? lastValid = null;
        foreach (var pair in _tags)
        {
            var freshness = FreshnessFor(pair.Value, now, staleTimeout, linkLive);
            tags[pair.Key] = pair.Value with { Freshness = freshness };
            if (pair.Value.LastValidUtc is { } tagUtc && (lastValid is null || tagUtc > lastValid))
            {
                lastValid = tagUtc;
            }
        }

        var bagFreshness = lastValid is null
            ? Freshness.Unavailable
            : (!linkLive || now - lastValid.Value > staleTimeout ? Freshness.Stale : Freshness.Live);

        return new PlcSnapshot(
            now,
            health,
            new TimedValue<IReadOnlyDictionary<string, PlcValue>>(
                tags.Count == 0 ? null : tags,
                lastValid,
                bagFreshness),
            _lastWrite);
    }

    private static Freshness FreshnessFor(PlcValue value, DateTimeOffset now, TimeSpan staleTimeout, bool linkLive)
    {
        if (value.LastValidUtc is null)
        {
            return Freshness.Unavailable;
        }

        if (!linkLive || now - value.LastValidUtc.Value > staleTimeout)
        {
            return Freshness.Stale;
        }

        return Freshness.Live;
    }
}
