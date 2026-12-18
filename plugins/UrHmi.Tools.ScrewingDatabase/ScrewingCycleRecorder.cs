using System.Globalization;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.ScrewingDatabase;

/// <summary>
/// Latches Spin torque/angle/depth onto the current <c>HMI_BOLT_TRACKER</c>
/// screw and writes the cell onto the DataMan SN row.
/// </summary>
internal sealed class ScrewingCycleRecorder : IDisposable
{
    private readonly ScrewingLog _log;
    private readonly object _gate = new();
    private IDisposable? _plcSub;
    private IDisposable? _barcodeSub;
    private IDisposable? _tighteningSub;
    private int _currentBolt;
    private bool _latched;
    private string? _serialNumber;
    private (double Torque, double Angle, double Depth)? _baseline;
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
            _plcSub ??= host.Plc.Subscribe(new DelegateObserver<PlcSnapshot>(OnPlc));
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
            _barcodeSub?.Dispose();
            _tighteningSub?.Dispose();
            _plcSub = null;
            _barcodeSub = null;
            _tighteningSub = null;
        }
    }

    internal void Apply(int bolt, string? serialNumber, TighteningSnapshot tightening)
    {
        ArgumentNullException.ThrowIfNull(tightening);
        var sample = TrySample(tightening);

        lock (_gate)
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
                _baseline = _lastSample;
                _latched = false;
            }

            if (!_latched
                && sample is { } values
                && (_baseline is null || _baseline != values))
            {
                Latch(bolt, values);
                _latched = true;
                _baseline = values;
            }

            _lastSample = sample;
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

    private void OnTightening(TighteningSnapshot snapshot) =>
        Apply(_currentBolt, _serialNumber, snapshot);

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

    private void Latch(int bolt, (double Torque, double Angle, double Depth) values)
    {
        _pending[bolt - 1] = values;
        if (string.IsNullOrWhiteSpace(_serialNumber))
        {
            return;
        }

        _log.RecordScrew(_serialNumber, bolt, values.Torque, values.Angle, values.Depth);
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
        _latched = false;
        _baseline = null;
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
