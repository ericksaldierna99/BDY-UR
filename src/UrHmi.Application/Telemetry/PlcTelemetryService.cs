using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UrHmi.Application.Observables;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;

namespace UrHmi.Application.Telemetry;

public sealed class PlcTelemetryService : IHostedService, IPlcTelemetry, IAsyncDisposable
{
    private static readonly TimeSpan WatchdogPeriod = TimeSpan.FromMilliseconds(100);

    private readonly IPlcChannel _channel;
    private readonly IAlarmSink _alarms;
    private readonly HmiConfiguration _configuration;
    private readonly ILogger<PlcTelemetryService> _logger;
    private readonly SnapshotBroadcaster<PlcSnapshot> _snapshots;
    private readonly PlcSnapshotAggregator _aggregator = new();
    private readonly object _lifecycle = new();
    private readonly TimeSpan _staleTimeout;
    private readonly TimeSpan _pollInterval;

    private CancellationTokenSource? _runCts;
    private Task? _channelLoop;
    private Task? _watchdogLoop;
    private IDisposable? _channelSubscription;
    private bool _retrying;
    private bool _linkAlarm;
    private bool _staleAlarm;

    public PlcTelemetryService(
        IPlcChannel channel,
        IAlarmSink alarms,
        HmiConfiguration configuration,
        ILogger<PlcTelemetryService> logger)
    {
        _channel = channel;
        _alarms = alarms;
        _configuration = configuration;
        _logger = logger;
        _staleTimeout = TimeSpan.FromMilliseconds(configuration.Plc.StaleTimeoutMs);
        _pollInterval = TimeSpan.FromMilliseconds(Math.Clamp(configuration.Plc.PollIntervalMs, 50, 5000));
        _snapshots = new SnapshotBroadcaster<PlcSnapshot>(PlcSnapshot.Empty(DateTimeOffset.UtcNow));
    }

    public PlcSnapshot Current => _snapshots.Current;

    public IObservable<PlcSnapshot> Snapshots => _snapshots;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _channelSubscription = _channel.Snapshots.Subscribe(new DelegateObserver<PlcSnapshot>(OnChannelSnapshot));
        StartLoops();
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await StopLoopsAsync().ConfigureAwait(false);
        _channelSubscription?.Dispose();
        _channelSubscription = null;
    }

    public async Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!ShouldConnect)
        {
            return new WriteResult(
                WriteOutcome.Rejected,
                request.CorrelationId,
                "plc.ip is not set; CompactLogix writes are not sent.");
        }

        var result = await _channel.WriteAsync(request, cancellationToken).ConfigureAwait(false);
        _aggregator.RememberWrite(new PendingConfirmation(
            request.CorrelationId,
            DateTimeOffset.UtcNow,
            result.Outcome.ToString().ToLowerInvariant()));
        Publish(DateTimeOffset.UtcNow);
        return result;
    }

    public async ValueTask DisposeAsync()
    {
        await StopLoopsAsync().ConfigureAwait(false);
        _channelSubscription?.Dispose();
    }

    private bool ShouldConnect
    {
        get
        {
            if (_configuration.SafeMode)
            {
                return false;
            }

            if (_configuration.Plc.Transport.Equals("modbus", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (_configuration.Plc.Transport.Equals("simulator", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return !string.IsNullOrWhiteSpace(_configuration.Plc.Ip);
        }
    }

    private void StartLoops()
    {
        lock (_lifecycle)
        {
            _runCts?.Dispose();
            _runCts = new CancellationTokenSource();
            var ct = _runCts.Token;
            _retrying = false;
            _watchdogLoop = Task.Run(() => WatchdogLoopAsync(ct), CancellationToken.None);
            if (!ShouldConnect)
            {
                _logger.LogInformation(
                    "PLC telemetry started without connecting. plc.ip is empty, safe mode is on, or transport is not ethernetip/simulator.");
                Publish(DateTimeOffset.UtcNow);
                return;
            }

            var host = string.IsNullOrWhiteSpace(_configuration.Plc.Ip)
                ? "simulator"
                : _configuration.Plc.Ip.Trim();
            _channelLoop = Task.Run(() => ChannelLoopAsync(host, ct), CancellationToken.None);
        }
    }

    private async Task StopLoopsAsync()
    {
        CancellationTokenSource? cts;
        Task[] tasks;
        lock (_lifecycle)
        {
            cts = _runCts;
            _runCts = null;
            tasks = new[] { _channelLoop, _watchdogLoop }.OfType<Task>().ToArray();
            _channelLoop = null;
            _watchdogLoop = null;
        }

        if (cts is not null)
        {
            await cts.CancelAsync().ConfigureAwait(false);
        }

        try
        {
            if (tasks.Length > 0)
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
        }
        catch (Exception)
        {
            // Loop errors are reflected in ChannelHealth.
        }

        cts?.Dispose();
        await _channel.DisconnectAsync().ConfigureAwait(false);
        _retrying = false;
        _aggregator.SetHealth(Overlay(_channel.Health, retrying: false));
        Publish(DateTimeOffset.UtcNow);
    }

    private async Task ChannelLoopAsync(string host, CancellationToken cancellationToken)
    {
        var attempt = 0;
        var port = _configuration.Plc.Port;
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                _retrying = attempt > 0;
                _aggregator.SetHealth(Overlay(
                    _channel.Health.WithLink(attempt > 0 ? LinkState.Reconnecting : LinkState.Connecting),
                    _retrying));
                Publish(DateTimeOffset.UtcNow);
                await _channel.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
                attempt = 0;
                _retrying = false;
                _aggregator.SetHealth(Overlay(_channel.Health, retrying: false));
                Publish(DateTimeOffset.UtcNow);

                while (!cancellationToken.IsCancellationRequested && _channel.Health.Link == LinkState.Connected)
                {
                    await _channel.ReadProcessAsync(cancellationToken).ConfigureAwait(false);
                    await Task.Delay(_pollInterval, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "CompactLogix EtherNet/IP channel failed.");
                _aggregator.SetHealth(_channel.Health.WithLink(LinkState.Disconnected, ex.Message));
                Publish(DateTimeOffset.UtcNow);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                await _channel.DisconnectAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "PLC disconnect during reconnect ignored.");
            }

            _retrying = true;
            var delay = ReconnectBackoff.Delay(attempt++);
            _logger.LogInformation("CompactLogix reconnect in {DelaySeconds:0}s.", delay.TotalSeconds);
            try
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task WatchdogLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                Publish(DateTimeOffset.UtcNow);
                await Task.Delay(WatchdogPeriod, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private void OnChannelSnapshot(PlcSnapshot snapshot)
    {
        _aggregator.SetHealth(Overlay(snapshot.Channel, _retrying));
        if (snapshot.Tags.Value is { } tags)
        {
            _aggregator.ApplyRead(tags, snapshot.ProducedUtc, snapshot.LastWrite);
        }
        else
        {
            _aggregator.RememberWrite(snapshot.LastWrite);
        }

        Publish(snapshot.ProducedUtc);
    }

    private void Publish(DateTimeOffset now)
    {
        _aggregator.SetHealth(Overlay(_channel.Health, _retrying));
        var snapshot = _aggregator.Build(now, _staleTimeout);
        SyncAlarms(snapshot, now);
        _snapshots.Publish(snapshot);
    }

    private ChannelHealth Overlay(ChannelHealth health, bool retrying)
    {
        if (retrying && health.Link is LinkState.Disconnected or LinkState.Faulted)
        {
            return health.WithLink(LinkState.Reconnecting, health.LastError);
        }

        return health;
    }

    private void SyncAlarms(PlcSnapshot snapshot, DateTimeOffset now)
    {
        if (!ShouldConnect)
        {
            return;
        }

        var linkDown = snapshot.Channel.Link is LinkState.Disconnected or LinkState.Faulted or LinkState.Reconnecting;
        Sync(ref _linkAlarm, linkDown, PlcCommsAlarms.Link, "PLC EtherNet/IP channel is not connected.", now);
        Sync(
            ref _staleAlarm,
            snapshot.Channel.Link == LinkState.Connected
            && snapshot.Channel.Age is { } age
            && age > _staleTimeout,
            PlcCommsAlarms.Stale,
            "PLC process data is stale.",
            now);
    }

    private void Sync(ref bool active, bool shouldBeActive, string id, string description, DateTimeOffset now)
    {
        if (active == shouldBeActive)
        {
            return;
        }

        active = shouldBeActive;
        PlcCommsAlarms.Set(_alarms, id, description, shouldBeActive, now);
    }
}
