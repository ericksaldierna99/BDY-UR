using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

/// <summary>
/// After DataMan publishes a serial from <c>HMI_TriggerScanner</c>, GET JEMS info
/// and pulse <c>HMI_UnitReady</c> or <c>HMI_UnitNotReady</c> from RouteStep vs
/// InQueueRouteStepName. Ready also POSTs Start Wip then Auto Assemble with the
/// WipId from that Get info (cached UserToken cookie, same as Get info).
/// </summary>
internal sealed class JemsStationGate : IDisposable
{
    private readonly IToolHost _host;
    private readonly IJemsAuthClient _auth;
    private readonly Func<JemsConfiguration> _load;
    private readonly JemsUserSession _session;
    private readonly IJemsPrompt _prompt;
    private readonly object _gate = new();
    private readonly List<IDisposable> _subscriptions = [];
    private object? _previous;
    private DateTimeOffset? _armedUtc;
    private int _busy;
    private int _disposed;

    public JemsStationGate(
        IToolHost host,
        IJemsAuthClient auth,
        Func<JemsConfiguration>? load = null,
        JemsUserSession? session = null,
        IJemsPrompt? prompt = null)
    {
        _host = host;
        _auth = auth;
        _load = load ?? (() => JemsConfigStore.LoadOrCreate());
        _session = session ?? new JemsUserSession(auth, _load);
        _prompt = prompt ?? NullJemsPrompt.Instance;
        _subscriptions.Add(host.Plc.Subscribe(new PlcObserver(this)));
        if (host.Barcode is { } barcode)
        {
            _subscriptions.Add(barcode.Snapshots.Subscribe(new BarcodeObserver(this)));
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
    }

    private void OnPlc(PlcSnapshot snapshot)
    {
        var current = ReadTrigger(snapshot);
        lock (_gate)
        {
            var previous = _previous;
            _previous = current;
            if (!PlcOnEdge.IsRising(previous, current))
            {
                return;
            }

            _armedUtc = snapshot.ProducedUtc;
        }
    }

    private void OnBarcode(BarcodeSnapshot snapshot)
    {
        DateTimeOffset armed;
        lock (_gate)
        {
            if (_armedUtc is null)
            {
                return;
            }

            armed = _armedUtc.Value;
        }

        var serial = snapshot.SerialNumber;
        if (serial.Freshness == Freshness.Unavailable
            || string.IsNullOrWhiteSpace(serial.Value)
            || serial.LastValidUtc is null
            || serial.LastValidUtc < armed)
        {
            return;
        }

        lock (_gate)
        {
            _armedUtc = null;
        }

        _ = EvaluateAsync(serial.Value.Trim());
    }

    private async Task EvaluateAsync(string serialNumber)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return;
        }

        try
        {
            var ready = false;
            var getInfoBody = string.Empty;
            try
            {
                (ready, getInfoBody) = await IsReadyAsync(serialNumber).ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            if (ready)
            {
                await StartThenAutoAssembleAsync(getInfoBody).ConfigureAwait(false);
                await _host.WritePlcAsync(
                        new PlcWriteRequest(
                            Guid.NewGuid().ToString("N"),
                            new Dictionary<string, object?>(StringComparer.Ordinal)
                            {
                                [PlcLogicalKeys.ScannerUnitReady] = true
                            }))
                    .ConfigureAwait(false);
                return;
            }

            await AnnounceNotReadyAndStopAsync().ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task<(bool Ready, string Body)> IsReadyAsync(string serialNumber)
    {
        var configuration = _load();
        var token = await _session.GetTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            return (false, string.Empty);
        }

        var result = await _auth
            .GetWipInformationAsync(configuration.GetWipUrl, serialNumber, token)
            .ConfigureAwait(false);
        var body = result.Body ?? string.Empty;
        var popup = JemsViewModel.ClassifyGetInfoPopup(
            result.Succeeded,
            serialNumber,
            body,
            configuration.RouteStep);
        return (popup == JemsViewModel.ReadyPopup, body);
    }

    private async Task StartThenAutoAssembleAsync(string getInfoBody)
    {
        try
        {
            if (!JemsViewModel.TryFindWipId(getInfoBody, out var wipId)
                || string.IsNullOrWhiteSpace(wipId))
            {
                return;
            }

            var token = await _session.GetTokenAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(token))
            {
                return;
            }

            var configuration = _load();
            var start = await _auth
                .StartWipAsync(configuration.StartWipUrl, wipId, token)
                .ConfigureAwait(false);
            if (!start.Succeeded)
            {
                return;
            }

            await _auth
                .AutoAssembleWipAsync(configuration.AutoAssembleWipUrl, wipId, token)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    private async Task AnnounceNotReadyAndStopAsync()
    {
        try
        {
            await _host.WritePlcAsync(
                    new PlcWriteRequest(
                        Guid.NewGuid().ToString("N"),
                        new Dictionary<string, object?>(StringComparer.Ordinal)
                        {
                            [PlcLogicalKeys.ScannerUnitNotReady] = true
                        }))
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
        }

        _prompt.ShowUnitNotReady();
        await _host.StopStationAsync().ConfigureAwait(false);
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

    private sealed class PlcObserver(JemsStationGate owner) : IObserver<PlcSnapshot>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(PlcSnapshot value) => owner.OnPlc(value);
    }

    private sealed class BarcodeObserver(JemsStationGate owner) : IObserver<BarcodeSnapshot>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(BarcodeSnapshot value) => owner.OnBarcode(value);
    }
}
