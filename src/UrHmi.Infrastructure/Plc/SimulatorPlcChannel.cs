using Microsoft.Extensions.Logging;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Infrastructure.Observables;

namespace UrHmi.Infrastructure.Plc;

public sealed class SimulatorPlcChannel : IPlcChannel
{
    private readonly HmiConfiguration _configuration;
    private readonly ILogger<SimulatorPlcChannel> _logger;
    private readonly ObserverBroadcaster<PlcSnapshot> _snapshots = new();
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private ChannelHealth _health = ChannelHealth.Disconnected(ChannelIds.Plc);
    private PendingConfirmation? _lastWrite;

    public SimulatorPlcChannel(HmiConfiguration configuration, ILogger<SimulatorPlcChannel> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public ChannelHealth Health
    {
        get
        {
            lock (_gate)
            {
                return _health;
            }
        }
    }

    public IObservable<PlcSnapshot> Snapshots => _snapshots;

    public Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _health = new ChannelHealth(ChannelIds.Plc, LinkState.Connected, DateTimeOffset.UtcNow, TimeSpan.Zero, null);
        }

        _logger.LogInformation("PLC simulator connected (host {Host}:{Port} is not a real CompactLogix).", host, port);
        return Task.CompletedTask;
    }

    public Task DisconnectAsync()
    {
        lock (_gate)
        {
            _health = ChannelHealth.Disconnected(ChannelIds.Plc, _health.LastError);
        }

        return Task.CompletedTask;
    }

    public Task ReadProcessAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = DateTimeOffset.UtcNow;
        Dictionary<string, PlcValue> tags;
        ChannelHealth health;
        PendingConfirmation? lastWrite;
        lock (_gate)
        {
            if (_health.Link != LinkState.Connected)
            {
                throw new InvalidOperationException("PLC simulator is not connected.");
            }

            _health = _health.WithRx(now, LinkState.Connected);
            health = _health;
            lastWrite = _lastWrite;
            tags = _configuration.Plc.TagMap.Reads.ToDictionary(
                binding => binding.Key,
                binding =>
                {
                    if (!_values.TryGetValue(binding.Key, out var value))
                    {
                        return new PlcValue(binding.Key, DefaultValue(binding.DataType), now, Freshness.Live);
                    }

                    return new PlcValue(binding.Key, value, now, Freshness.Live);
                },
                StringComparer.Ordinal);
        }

        _snapshots.Publish(new PlcSnapshot(
            now,
            health.WithAge(now),
            TimedValue<IReadOnlyDictionary<string, PlcValue>>.Live(tags, now),
            lastWrite));
        return Task.CompletedTask;
    }

    public async Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Health.Link != LinkState.Connected)
        {
            return new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "PLC simulator is not connected.");
        }

        foreach (var pair in request.Tags)
        {
            var binding = _configuration.Plc.TagMap.FindWrite(pair.Key);
            if (binding is null)
            {
                return Fail(request, $"Logical tag '{pair.Key}' is not in the PLC write map.");
            }

            lock (_gate)
            {
                _values[pair.Key] = pair.Value;
                _lastWrite = new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "writing");
            }

            if (binding.PulseMs > 0 && Convert.ToBoolean(pair.Value))
            {
                await Task.Delay(binding.PulseMs, cancellationToken).ConfigureAwait(false);
                lock (_gate)
                {
                    _values[pair.Key] = false;
                }
            }
        }

        lock (_gate)
        {
            _lastWrite = new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "accepted");
        }

        return new WriteResult(WriteOutcome.Accepted, request.CorrelationId, null);
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync().ConfigureAwait(false);

    public void Seed(string key, object? value)
    {
        lock (_gate)
        {
            _values[key] = value;
        }
    }

    private WriteResult Fail(PlcWriteRequest request, string message)
    {
        lock (_gate)
        {
            _lastWrite = new PendingConfirmation(request.CorrelationId, DateTimeOffset.UtcNow, "rejected");
        }

        return new WriteResult(WriteOutcome.Rejected, request.CorrelationId, message);
    }

    private static object DefaultValue(string dataType) =>
        dataType.Equals("BOOL", StringComparison.OrdinalIgnoreCase) ? false : 0;
}
