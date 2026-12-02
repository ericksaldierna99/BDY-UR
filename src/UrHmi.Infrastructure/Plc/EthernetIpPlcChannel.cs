using Microsoft.Extensions.Logging;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Infrastructure.Observables;

namespace UrHmi.Infrastructure.Plc;

public sealed class EthernetIpPlcChannel : IPlcChannel
{
    private readonly HmiConfiguration _configuration;
    private readonly ILogger<EthernetIpPlcChannel> _logger;
    private readonly ObserverBroadcaster<PlcSnapshot> _snapshots = new();
    private readonly object _healthGate = new();
    private readonly object _lastWriteGate = new();
    private EthernetIpClient? _client;
    private ChannelHealth _health = ChannelHealth.Disconnected(ChannelIds.Plc);
    private PendingConfirmation? _lastWrite;
    private PlcSnapshot _latest;

    public EthernetIpPlcChannel(HmiConfiguration configuration, ILogger<EthernetIpPlcChannel> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _latest = PlcSnapshot.Empty(DateTimeOffset.UtcNow);
    }

    public ChannelHealth Health
    {
        get
        {
            lock (_healthGate)
            {
                return _health;
            }
        }
    }

    public IObservable<PlcSnapshot> Snapshots => _snapshots;

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        await DisconnectAsync().ConfigureAwait(false);
        SetHealth(new ChannelHealth(ChannelIds.Plc, LinkState.Connecting, null, null, null));
        var client = new EthernetIpClient(_logger, (byte)Math.Clamp(_configuration.Plc.Slot, 0, 255));
        try
        {
            await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await client.DisposeAsync().ConfigureAwait(false);
            SetHealth(ChannelHealth.Disconnected(ChannelIds.Plc, ex.Message));
            throw;
        }

        _client = client;
        SetHealth(new ChannelHealth(ChannelIds.Plc, LinkState.Connected, DateTimeOffset.UtcNow, TimeSpan.Zero, null));
        _logger.LogInformation(
            "CompactLogix {Controller} CIP session connected to {Host}:{Port} slot {Slot}.",
            _configuration.Plc.Controller,
            host,
            port,
            _configuration.Plc.Slot);
    }

    public async Task DisconnectAsync()
    {
        var client = Interlocked.Exchange(ref _client, null);
        if (client is not null)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }

        var current = Health;
        if (current.Link != LinkState.Disconnected || current.LastRxUtc is not null)
        {
            SetHealth(ChannelHealth.Disconnected(ChannelIds.Plc, current.LastError));
        }
    }

    public async Task ReadProcessAsync(CancellationToken cancellationToken = default)
    {
        var client = RequireClient();
        var now = DateTimeOffset.UtcNow;
        var tags = new Dictionary<string, PlcValue>(StringComparer.Ordinal);
        var previous = _latest.Tags.Value;
        foreach (var binding in _configuration.Plc.TagMap.Reads)
        {
            if (!binding.IsMapped)
            {
                tags[binding.Key] = KeepOrUnavailable(previous, binding.Key);
                continue;
            }

            if (!CipDataTypes.TryParse(binding.DataType, out var type))
            {
                tags[binding.Key] = KeepOrUnavailable(previous, binding.Key);
                continue;
            }

            try
            {
                var result = await client.ReadTagAsync(binding.CipTag, cancellationToken).ConfigureAwait(false);
                if (result.Status == EthernetIpProtocol.StatusSuccess)
                {
                    var value = EthernetIpCodec.DecodeReadTagData(result.Data, type);
                    tags[binding.Key] = new PlcValue(binding.Key, value, now, Freshness.Live);
                    continue;
                }

                _logger.LogWarning(
                    "CIP read of {Tag} ({Key}) returned status 0x{Status:X2}.",
                    binding.CipTag,
                    binding.Key,
                    result.Status);
                tags[binding.Key] = KeepOrUnavailable(previous, binding.Key);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                SetHealth(Health.WithLink(LinkState.Faulted, ex.Message));
                throw;
            }
        }

        SetHealth(Health with
        {
            LastRxUtc = now,
            Link = LinkState.Connected,
            Age = TimeSpan.Zero
        });
        Publish(now, tags);
    }

    public async Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Tags.Count == 0)
        {
            return Reject(request, "PLC write has no tags.");
        }

        foreach (var pair in request.Tags)
        {
            var binding = _configuration.Plc.TagMap.FindWrite(pair.Key);
            if (binding is null)
            {
                return Reject(request, $"Logical tag '{pair.Key}' is not in the PLC write map.");
            }

            if (!binding.IsMapped)
            {
                return Reject(request, $"Logical tag '{pair.Key}' has no CompactLogix CIP tag in config.");
            }

            if (!CipDataTypes.TryParse(binding.DataType, out _))
            {
                return Reject(request, $"Logical tag '{pair.Key}' has unsupported type '{binding.DataType}'.");
            }
        }

        EthernetIpClient client;
        try
        {
            client = RequireClient();
        }
        catch (InvalidOperationException ex)
        {
            return Reject(request, ex.Message);
        }

        PendingConfirmation? confirmation = null;
        try
        {
            foreach (var pair in request.Tags)
            {
                var binding = _configuration.Plc.TagMap.FindWrite(pair.Key)!;
                if (!CipDataTypes.TryParse(binding.DataType, out var type))
                {
                    return Reject(request, $"Logical tag '{pair.Key}' has unsupported type '{binding.DataType}'.");
                }

                confirmation = new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "writing");
                SetLastWrite(confirmation);
                var result = await client.WriteTagAsync(binding.CipTag, type, pair.Value, cancellationToken)
                    .ConfigureAwait(false);
                if (result.Status != EthernetIpProtocol.StatusSuccess)
                {
                    return Reject(request, CipStatus.DescribeWrite(binding.CipTag, result));
                }

                if (binding.PulseMs > 0 && IsTruthy(pair.Value))
                {
                    await Task.Delay(binding.PulseMs, cancellationToken).ConfigureAwait(false);
                    var reset = await client.WriteTagAsync(binding.CipTag, type, FalseFor(type), cancellationToken)
                        .ConfigureAwait(false);
                    if (reset.Status != EthernetIpProtocol.StatusSuccess)
                    {
                        var message = CipStatus.DescribeWrite(binding.CipTag, reset);
                        SetHealth(Health.WithLastError(message));
                        SetLastWrite(new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "unconfirmed"));
                        return new WriteResult(WriteOutcome.Unconfirmed, request.CorrelationId, message);
                    }
                }
            }

            var accepted = new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null);
            SetHealth(Health.WithLastError(null));
            SetLastWrite(new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "accepted"));
            return accepted;
        }
        catch (OperationCanceledException)
        {
            SetLastWrite(confirmation is null
                ? new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "timeout")
                : confirmation with { Status = "timeout" });
            return new WriteResult(WriteOutcome.Timeout, request.CorrelationId, "PLC write was cancelled or timed out.");
        }
        catch (Exception ex)
        {
            SetHealth(Health.WithLink(LinkState.Faulted, ex.Message));
            SetLastWrite(new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "faulted"));
            return new WriteResult(WriteOutcome.Unconfirmed, request.CorrelationId, ex.Message);
        }
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync().ConfigureAwait(false);

    private EthernetIpClient RequireClient()
    {
        var client = _client;
        if (client is null || !client.IsConnected)
        {
            throw new InvalidOperationException("PLC EtherNet/IP session is not connected.");
        }

        return client;
    }

    private void Publish(DateTimeOffset now, IReadOnlyDictionary<string, PlcValue> tags)
    {
        PendingConfirmation? lastWrite;
        lock (_lastWriteGate)
        {
            lastWrite = _lastWrite;
        }

        var snapshot = new PlcSnapshot(
            now,
            Health.WithAge(now),
            TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
            lastWrite);
        _latest = snapshot;
        _snapshots.Publish(snapshot);
    }

    private void SetHealth(ChannelHealth health)
    {
        lock (_healthGate)
        {
            _health = health;
        }
    }

    private void SetLastWrite(PendingConfirmation confirmation)
    {
        lock (_lastWriteGate)
        {
            _lastWrite = confirmation;
        }
    }

    private WriteResult Reject(PlcWriteRequest request, string message)
    {
        SetHealth(Health.WithLastError(message));
        SetLastWrite(new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "rejected"));
        return new WriteResult(WriteOutcome.Rejected, request.CorrelationId, message);
    }

    private static PlcValue KeepOrUnavailable(IReadOnlyDictionary<string, PlcValue>? previous, string key)
    {
        if (previous is not null && previous.TryGetValue(key, out var existing) && existing.LastValidUtc is not null)
        {
            return existing with { Freshness = Freshness.Stale };
        }

        return new PlcValue(key, null, null, Freshness.Unavailable);
    }

    private static bool IsTruthy(object? value) => value switch
    {
        bool flag => flag,
        byte n => n != 0,
        int n => n != 0,
        _ => Convert.ToBoolean(value)
    };

    private static object FalseFor(CipDataType type) => type == CipDataType.Bool ? false : 0;
}
