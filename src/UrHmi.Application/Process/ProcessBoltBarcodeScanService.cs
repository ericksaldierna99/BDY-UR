using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UrHmi.Application.Observables;
using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Process;

/// <summary>
/// On each 0→1 edge of <c>process.bolt</c> (<c>HMI_BOLT_TRACKER</c>), request a barcode scan.
/// TCP framing stays in the tool plugin. Manual Tools Trigger is separate.
/// </summary>
public sealed class ProcessBoltBarcodeScanService : IHostedService, IDisposable
{
    private readonly IPlcTelemetry _plc;
    private readonly IBarcodeTelemetry _barcode;
    private readonly ILogger<ProcessBoltBarcodeScanService> _logger;
    private readonly object _gate = new();
    private IDisposable? _subscription;
    private int? _previousBolt;
    private int _disposed;

    public ProcessBoltBarcodeScanService(
        IPlcTelemetry plc,
        IBarcodeTelemetry barcode,
        ILogger<ProcessBoltBarcodeScanService> logger)
    {
        ArgumentNullException.ThrowIfNull(plc);
        ArgumentNullException.ThrowIfNull(barcode);
        ArgumentNullException.ThrowIfNull(logger);
        _plc = plc;
        _barcode = barcode;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _subscription ??= _plc.Snapshots.Subscribe(new DelegateObserver<PlcSnapshot>(OnPlc));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        DisposeSubscription();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        DisposeSubscription();
    }

    private void OnPlc(PlcSnapshot snapshot)
    {
        var bolt = ReadBolt(snapshot);
        int? previous;
        lock (_gate)
        {
            previous = _previousBolt;
            _previousBolt = bolt;
        }

        if (!ProcessBoltScanEdge.IsRisingToOne(previous, bolt))
        {
            return;
        }

        _ = ScanAsync();
    }

    private async Task ScanAsync()
    {
        try
        {
            await _barcode.TriggerAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Barcode trigger on process.bolt 0→1 failed.");
        }
    }

    private void DisposeSubscription()
    {
        lock (_gate)
        {
            _subscription?.Dispose();
            _subscription = null;
        }
    }

    private static int? ReadBolt(PlcSnapshot plc)
    {
        if (plc.Tags.Value is null
            || !plc.Tags.Value.TryGetValue(PlcLogicalKeys.ProcessBolt, out var tag)
            || tag.Value is null
            || tag.Freshness == Freshness.Unavailable)
        {
            return null;
        }

        try
        {
            return Convert.ToInt32(tag.Value, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
        {
            return null;
        }
    }
}
