using System.Globalization;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.ScrewingDatabase;

/// <summary>
/// Writes one cell per screw onto the DataMan SN row. Spin torque/angle/depth
/// are stored only on a rising GPbo[2] (Screw Success). A rising GPbo[3]
/// (Screw Failed) writes 0/0/0 for the current screw and runs the same Stop
/// as the Dashboard Stop button.
/// </summary>
internal sealed class ScrewingCycleRecorder : IDisposable
{
    internal static readonly (double Torque, double Angle, double Depth) FailedZeros = (0, 0, 0);

    private readonly ScrewingLog _log;
    private readonly object _gate = new();
    private IToolHost? _host;
    private IDisposable? _plcSub;
    private IDisposable? _robotSub;
    private IDisposable? _barcodeSub;
    private IDisposable? _tighteningSub;
    private int _currentBolt;
    private bool _robotPrimed;
    private bool _successWasActive;
    private bool _failedWasActive;
    private bool _awaitingSuccessSample;
    private string? _serialNumber;
    private (double Torque, double Angle, double Depth)? _lastSample;
    private readonly (double Torque, double Angle, double Depth)?[] _pending =
        new (double Torque, double Angle, double Depth)?[ScrewOverlayLayout.Count];
    private int _disposed;

    public ScrewingCycleRecorder(ScrewingLog log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public void Bind(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        lock (_gate)
        {
            _host = host;
            _plcSub ??= host.Plc.Subscribe(new DelegateObserver<PlcSnapshot>(OnPlc));
            _robotSub ??= host.Robot.Subscribe(new DelegateObserver<RobotSnapshot>(OnRobot));
            if (host.Barcode is { } barcode)
            {
                _barcodeSub ??= barcode.Snapshots.Subscribe(new DelegateObserver<BarcodeSnapshot>(OnBarcode));
                OnBarcode(barcode.Current);
            }

            if (host.Tightening is { } tightening)
            {
                _tighteningSub ??= tightening.Snapshots.Subscribe(
                    new DelegateObserver<TighteningSnapshot>(OnTightening));
                OnTightening(tightening.Current);
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        lock (_gate)
        {
            _plcSub?.Dispose();
            _robotSub?.Dispose();
            _barcodeSub?.Dispose();
            _tighteningSub?.Dispose();
            _plcSub = null;
            _robotSub = null;
            _barcodeSub = null;
            _tighteningSub = null;
            _host = null;
        }
    }

    internal void Apply(int bolt, string? serialNumber, TighteningSnapshot tightening)
    {
        ArgumentNullException.ThrowIfNull(tightening);
        var sample = TrySample(tightening);

        lock (_gate)
        {
            Track(bolt, serialNumber, sample);
        }
    }

    private void OnPlc(PlcSnapshot snapshot) =>
        Apply(ReadBolt(snapshot) ?? 0, _serialNumber, LastTightening());

    private void OnBarcode(BarcodeSnapshot snapshot)
    {
        if (snapshot.SerialNumber.Freshness == Freshness.Unavailable
            || string.IsNullOrWhiteSpace(snapshot.SerialNumber.Value))
        {
            return;
        }

        Apply(_currentBolt, snapshot.SerialNumber.Value, LastTightening());
    }

    private void OnTightening(TighteningSnapshot snapshot)
    {
        var sample = TrySample(snapshot);
        bool latchSuccess;
        int bolt;
        lock (_gate)
        {
            Track(_currentBolt, _serialNumber, sample);
            latchSuccess = _awaitingSuccessSample && sample is not null && _currentBolt is >= 1 and <= ScrewOverlayLayout.Count;
            if (latchSuccess)
            {
                _awaitingSuccessSample = false;
            }

            bolt = _currentBolt;
        }

        if (latchSuccess && sample is { } values)
        {
            Latch(bolt, values);
        }
    }

    private void OnRobot(RobotSnapshot snapshot)
    {
        var success = ScrewOverlayGpbo.SuccessActive(snapshot.OutputBitRegisters0To31);
        var failed = ScrewOverlayGpbo.FailedActive(snapshot.OutputBitRegisters0To31);
        var stop = false;
        int bolt;
        (double Torque, double Angle, double Depth)? successValues = null;
        var writeZeros = false;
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
            bolt = _currentBolt;

            if (failEdge)
            {
                _awaitingSuccessSample = false;
                if (bolt is >= 1 and <= ScrewOverlayLayout.Count)
                {
                    writeZeros = true;
                }

                stop = true;
            }
            else if (successEdge && bolt is >= 1 and <= ScrewOverlayLayout.Count)
            {
                if (_lastSample is { } sample)
                {
                    successValues = sample;
                    _awaitingSuccessSample = false;
                }
                else
                {
                    _awaitingSuccessSample = true;
                }
            }
        }

        if (writeZeros)
        {
            Latch(bolt, FailedZeros);
        }
        else if (successValues is { } values)
        {
            Latch(bolt, values);
        }

        if (stop)
        {
            StopStation();
        }
    }

    private void Track(
        int bolt,
        string? serialNumber,
        (double Torque, double Angle, double Depth)? sample)
    {
        if (!string.IsNullOrWhiteSpace(serialNumber)
            && !string.Equals(_serialNumber, serialNumber.Trim(), StringComparison.Ordinal))
        {
            _serialNumber = serialNumber.Trim();
            FlushPending();
        }

        if (bolt is < 1 or > ScrewOverlayLayout.Count)
        {
            if (_currentBolt != 0)
            {
                ResetCycle();
            }

            _lastSample = sample;
            return;
        }

        if (bolt != _currentBolt)
        {
            if (bolt == 1 && _currentBolt > 1)
            {
                ResetCycle();
            }

            _currentBolt = bolt;
            _awaitingSuccessSample = false;
        }

        _lastSample = sample;
    }

    private void Latch(int bolt, (double Torque, double Angle, double Depth) values)
    {
        lock (_gate)
        {
            _pending[bolt - 1] = values;
            if (string.IsNullOrWhiteSpace(_serialNumber))
            {
                return;
            }

            _log.RecordScrew(_serialNumber, bolt, values.Torque, values.Angle, values.Depth);
        }
    }

    private void FlushPending()
    {
        if (string.IsNullOrWhiteSpace(_serialNumber))
        {
            return;
        }

        for (var i = 0; i < _pending.Length; i++)
        {
            if (_pending[i] is not { } values)
            {
                continue;
            }

            _log.RecordScrew(_serialNumber, i + 1, values.Torque, values.Angle, values.Depth);
        }
    }

    private void ResetCycle()
    {
        Array.Clear(_pending);
        _currentBolt = 0;
        _awaitingSuccessSample = false;
    }

    private void StopStation()
    {
        var host = _host;
        if (host is null)
        {
            return;
        }

        _ = StopStationAsync(host);
    }

    private static async Task StopStationAsync(IToolHost host)
    {
        try
        {
            await host.StopStationAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    private TighteningSnapshot LastTightening()
    {
        if (_lastSample is { } values)
        {
            var now = DateTimeOffset.UtcNow;
            return new TighteningSnapshot(
                new ChannelHealth(TighteningSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<double>.Live(values.Torque, now),
                TimedValue<double>.Live(values.Angle, now),
                TimedValue<double>.Live(values.Depth, now));
        }

        return TighteningSnapshot.Unavailable();
    }

    private static (double Torque, double Angle, double Depth)? TrySample(TighteningSnapshot tightening)
    {
        if (!IsPresent(tightening.TorqueNm)
            || !IsPresent(tightening.AngleDeg)
            || !IsPresent(tightening.DepthMm))
        {
            return null;
        }

        return (tightening.TorqueNm.Value, tightening.AngleDeg.Value, tightening.DepthMm.Value);
    }

    private static bool IsPresent(TimedValue<double> value) =>
        value.LastValidUtc is not null && value.Freshness != Freshness.Unavailable;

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

    private sealed class DelegateObserver<T> : IObserver<T>
    {
        private readonly Action<T> _onNext;

        public DelegateObserver(Action<T> onNext) => _onNext = onNext;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(T value) => _onNext(value);
    }
}
