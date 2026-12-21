using System.Globalization;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

/// <summary>
/// After DataMan publishes a serial from <c>HMI_TriggerScanner</c>, GET JEMS info
/// and write <c>HMI_UnitReady</c> (held 3 s) or pulse <c>HMI_UnitNotReady</c>
/// from RouteStep vs InQueueRouteStepName. After the ready hold, POSTs Start
/// Wip, waits for that answer, then Auto Assemble, waits for that answer,
/// using the WipId from that scan's Get info (cached UserToken cookie).
/// Ready units always pulse <c>HMI_UnitReady</c>. Scan / Get info / RouteStep
/// missing or slow shows a timeout popup naming that step. After Auto Assemble,
/// a rising GPbo[2] on screw 17 POSTs Complete Wip for that cycle's SN/WipId.
/// Settings Skip JEMS: after the DataMan SN, pulse UnitReady only — no Get info,
/// RouteStep, UnitNotReady, Start Wip, Auto Assemble, or Complete Wip.
/// </summary>
internal sealed class JemsStationGate : IDisposable
{
    internal static readonly TimeSpan DefaultScanTimeout = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan DefaultGetInfoTimeout = TimeSpan.FromSeconds(5);

    private readonly IToolHost _host;
    private readonly IJemsAuthClient _auth;
    private readonly Func<JemsConfiguration> _load;
    private readonly JemsUserSession _session;
    private readonly IJemsPrompt _prompt;
    private readonly object _gate = new();
    private readonly List<IDisposable> _subscriptions = [];
    private object? _previous;
    private DateTimeOffset? _armedUtc;
    private string? _queuedSerial;
    private string? _cycleSerial;
    private string? _cycleWipId;
    private int _currentBolt;
    private bool _robotPrimed;
    private bool _successWasActive;
    private bool _failedWasActive;
    private CancellationTokenSource? _scanWait;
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
        _subscriptions.Add(host.Robot.Subscribe(new RobotObserver(this)));
        if (host.Barcode is { } barcode)
        {
            _subscriptions.Add(barcode.Snapshots.Subscribe(new BarcodeObserver(this)));
        }
    }

    internal TimeSpan ScanTimeout { get; set; } = DefaultScanTimeout;

    internal TimeSpan GetInfoTimeout { get; set; } = DefaultGetInfoTimeout;

    internal bool IsBusy => Volatile.Read(ref _busy) != 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        lock (_gate)
        {
            CancelScanWait_NoLock();
        }

        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }

        _subscriptions.Clear();
    }

    private void OnPlc(PlcSnapshot snapshot)
    {
        var bolt = ReadBolt(snapshot);
        var current = ReadTrigger(snapshot);
        DateTimeOffset armed;
        CancellationTokenSource wait;
        lock (_gate)
        {
            if (bolt is { } number)
            {
                _currentBolt = number;
            }

            var previous = _previous;
            _previous = current;
            if (!PlcOnEdge.IsRising(previous, current))
            {
                return;
            }

            _armedUtc = snapshot.ProducedUtc;
            armed = _armedUtc.Value;
            CancelScanWait_NoLock();
            wait = new CancellationTokenSource();
            _scanWait = wait;
        }

        _ = WatchScanAsync(armed, wait);
        TryQueue(_host.Barcode?.Current);
    }

    private void OnRobot(RobotSnapshot snapshot)
    {
        var success = ScrewOverlayGpbo.SuccessActive(snapshot.OutputBitRegisters0To31);
        var failed = ScrewOverlayGpbo.FailedActive(snapshot.OutputBitRegisters0To31);
        string? serial = null;
        string? wipId = null;
        lock (_gate)
        {
            if (!_robotPrimed)
            {
                _successWasActive = success;
                _failedWasActive = failed;
                _robotPrimed = true;
                return;
            }

            var failEdge = failed && !_failedWasActive;
            var successEdge = success && !_successWasActive;
            _successWasActive = success;
            _failedWasActive = failed;
            if (failEdge)
            {
                _cycleSerial = null;
                _cycleWipId = null;
                return;
            }

            if (!successEdge
                || _currentBolt != ScrewOverlayLayout.Count
                || string.IsNullOrWhiteSpace(_cycleWipId)
                || string.IsNullOrWhiteSpace(_cycleSerial))
            {
                return;
            }

            serial = _cycleSerial;
            wipId = _cycleWipId;
            _cycleSerial = null;
            _cycleWipId = null;
        }

        _ = CompleteWipAsync(serial!, wipId!);
    }

    private void OnBarcode(BarcodeSnapshot snapshot) => TryQueue(snapshot);

    private void TryQueue(BarcodeSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        var serial = snapshot.SerialNumber;
        if (serial.Freshness == Freshness.Unavailable
            || string.IsNullOrWhiteSpace(serial.Value)
            || serial.LastValidUtc is null)
        {
            return;
        }

        var value = serial.Value.Trim();
        lock (_gate)
        {
            if (_armedUtc is null || serial.LastValidUtc < _armedUtc)
            {
                return;
            }

            _armedUtc = null;
            CancelScanWait_NoLock();
            _queuedSerial = value;
        }

        _ = PumpAsync();
    }

    private async Task WatchScanAsync(DateTimeOffset armed, CancellationTokenSource wait)
    {
        try
        {
            await Task.Delay(ScanTimeout, wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        lock (_gate)
        {
            if (_armedUtc != armed)
            {
                return;
            }

            _armedUtc = null;
            CancelScanWait_NoLock();
        }

        _prompt.Show(JemsViewModel.ScanTimeoutPopup);
    }

    private async Task PumpAsync()
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return;
        }

        try
        {
            while (true)
            {
                string? serial;
                lock (_gate)
                {
                    serial = _queuedSerial;
                    _queuedSerial = null;
                }

                if (serial is null)
                {
                    return;
                }

                await EvaluateAsync(serial).ConfigureAwait(false);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
            var more = false;
            lock (_gate)
            {
                more = _queuedSerial is not null;
            }

            if (more)
            {
                _ = PumpAsync();
            }
        }
    }

    private async Task EvaluateAsync(string serialNumber)
    {
        lock (_gate)
        {
            _cycleSerial = null;
            _cycleWipId = null;
        }

        if (_host.SkipJems)
        {
            await WriteUnitReadyAsync().ConfigureAwait(false);
            return;
        }

        var configuration = _load();
        if (string.IsNullOrWhiteSpace(configuration.RouteStep))
        {
            _prompt.Show(JemsViewModel.RouteStepTimeoutPopup);
            return;
        }

        string getInfoBody;
        try
        {
            var (ready, body, timeout) = await IsReadyAsync(serialNumber, configuration).ConfigureAwait(false);
            if (timeout is not null)
            {
                _prompt.Show(timeout);
                return;
            }

            if (!ready)
            {
                await AnnounceNotReadyAndStopAsync().ConfigureAwait(false);
                return;
            }

            getInfoBody = body;
        }
        catch (Exception)
        {
            _prompt.Show(JemsViewModel.GetInfoTimeoutPopup);
            return;
        }

        await WriteUnitReadyAsync().ConfigureAwait(false);
        await StartThenAutoAssembleAsync(serialNumber, getInfoBody).ConfigureAwait(false);
    }

    private async Task<(bool Ready, string Body, string? Timeout)> IsReadyAsync(
        string serialNumber,
        JemsConfiguration configuration)
    {
        var token = await _session.GetTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            return (false, string.Empty, JemsViewModel.GetInfoTimeoutPopup);
        }

        JemsHttpResult result;
        try
        {
            using var timeout = new CancellationTokenSource(GetInfoTimeout);
            result = await _auth
                .GetWipInformationAsync(configuration.GetWipUrl, serialNumber, token, timeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return (false, string.Empty, JemsViewModel.GetInfoTimeoutPopup);
        }

        var body = result.Body ?? string.Empty;
        var popup = JemsViewModel.ClassifyGetInfoPopup(
            result.Succeeded,
            serialNumber,
            body,
            configuration.RouteStep);
        if (popup == JemsViewModel.ReadyPopup)
        {
            return (true, body, null);
        }

        if (popup == JemsViewModel.NotReadyPopup)
        {
            return (false, body, null);
        }

        if (!result.Succeeded || string.IsNullOrWhiteSpace(body))
        {
            return (false, body, JemsViewModel.GetInfoTimeoutPopup);
        }

        return (false, body, JemsViewModel.RouteStepTimeoutPopup);
    }

    private async Task WriteUnitReadyAsync()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var result = await _host.WritePlcAsync(
                        new PlcWriteRequest(
                            Guid.NewGuid().ToString("N"),
                            new Dictionary<string, object?>(StringComparer.Ordinal)
                            {
                                [PlcLogicalKeys.ScannerUnitReady] = true
                            }))
                    .ConfigureAwait(false);
                if (result.Outcome is WriteOutcome.Accepted or WriteOutcome.Unconfirmed)
                {
                    return;
                }
            }
            catch (Exception)
            {
            }
        }
    }

    private async Task StartThenAutoAssembleAsync(string serialNumber, string getInfoBody)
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
            try
            {
                await _auth
                    .StartWipAsync(configuration.StartWipUrl, wipId, token)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            try
            {
                await _auth
                    .AutoAssembleWipAsync(configuration.AutoAssembleWipUrl, wipId, token)
                    .ConfigureAwait(false);
            }
            catch (Exception)
            {
            }

            lock (_gate)
            {
                _cycleSerial = serialNumber;
                _cycleWipId = wipId;
            }
        }
        catch (Exception)
        {
        }
    }

    private async Task CompleteWipAsync(string serialNumber, string wipId)
    {
        try
        {
            await Task.Yield();
            var token = await _session.GetTokenAsync().ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(token))
            {
                return;
            }

            var screws = _host.Screwing?.ReadTorqueAndAngle(serialNumber) ?? [];
            var configuration = _load();
            await _auth
                .CompleteWipAsync(
                    configuration.CompleteWipUrl,
                    wipId,
                    token,
                    screws,
                    _host.ScrewLimits)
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

    private void CancelScanWait_NoLock()
    {
        _scanWait?.Cancel();
        _scanWait?.Dispose();
        _scanWait = null;
    }

    private static int? ReadBolt(PlcSnapshot snapshot)
    {
        if (snapshot.Tags.Value is null
            || !snapshot.Tags.Value.TryGetValue(PlcLogicalKeys.ProcessBolt, out var tag)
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

    private sealed class RobotObserver(JemsStationGate owner) : IObserver<RobotSnapshot>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(RobotSnapshot value) => owner.OnRobot(value);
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
