using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// Cell scan source: CompactLogix <c>HMI_TriggerScanner</c> rising edge fires DataMan.
/// Manual Tools Trigger is a separate path and does not write station-ready bits.
/// </summary>
internal sealed class DataManScannerTrigger : IDisposable
{
    private readonly DataManToolModule _module;
    private readonly object _gate = new();
    private IDisposable? _subscription;
    private object? _previous;
    private int _scanning;
    private int _disposed;

    public DataManScannerTrigger(DataManToolModule module, IToolHost host)
    {
        _module = module;
        _subscription = host.Plc.Subscribe(new Observer(this));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _subscription?.Dispose();
        _subscription = null;
    }

    private void OnPlc(PlcSnapshot snapshot)
    {
        var current = ReadTrigger(snapshot);
        object? previous;
        lock (_gate)
        {
            previous = _previous;
            _previous = current;
        }

        if (!PlcOnEdge.IsRising(previous, current))
        {
            return;
        }

        _ = ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (Interlocked.Exchange(ref _scanning, 1) != 0)
        {
            return;
        }

        try
        {
            await _module.TriggerAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Dashboard keeps the last serial; JEMS writes not-ready if no new SN arrives.
        }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
    }

    private static object? ReadTrigger(PlcSnapshot snapshot)
    {
        if (snapshot.Tags.Value is null
            || !snapshot.Tags.Value.TryGetValue(PlcLogicalKeys.ScannerTrigger, out var tag)
            || tag.Freshness == Freshness.Unavailable)
        {
            return null;
        }

        return tag.Value;
    }

    private sealed class Observer(DataManScannerTrigger owner) : IObserver<PlcSnapshot>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(PlcSnapshot value) => owner.OnPlc(value);
    }
}
