using UrHmi.Domain.Process;

namespace UrHmi.Tools.ScrewingDatabase;

/// <summary>
/// In-memory read-only log: one row per DataMan serial number, screws 1–17.
/// </summary>
public sealed class ScrewingLog
{
    public const string SampleSerialNumber = "TEST";

    private readonly object _gate = new();
    private readonly List<ScrewingRowViewModel> _rows = [];
    private readonly Dictionary<string, ScrewingRowViewModel> _bySerial = new(StringComparer.Ordinal);
    private readonly List<IObserver<IReadOnlyList<ScrewingRowViewModel>>> _observers = [];

    public IObservable<IReadOnlyList<ScrewingRowViewModel>> Changes { get; }

    public ScrewingLog()
    {
        Changes = new ChangeStream(this);
    }

    public IReadOnlyList<ScrewingRowViewModel> Rows
    {
        get
        {
            lock (_gate)
            {
                return _rows.ToArray();
            }
        }
    }

    public ScrewingRowViewModel EnsureRow(string serialNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serialNumber);
        var key = serialNumber.Trim();
        ScrewingRowViewModel row;
        var added = false;
        lock (_gate)
        {
            if (_bySerial.TryGetValue(key, out row!))
            {
                return row;
            }

            row = new ScrewingRowViewModel(key);
            _bySerial[key] = row;
            _rows.Add(row);
            added = true;
        }

        if (added)
        {
            Publish();
        }

        return row;
    }

    public IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber)
    {
        var key = (serialNumber ?? string.Empty).Trim();
        var values = new (double TorqueNm, double AngleDeg)[ScrewOverlayLayout.Count];
        if (key.Length == 0)
        {
            return values;
        }

        ScrewingRowViewModel? row;
        lock (_gate)
        {
            _bySerial.TryGetValue(key, out row);
        }

        if (row is null)
        {
            return values;
        }

        for (var i = 0; i < values.Length; i++)
        {
            var cell = row.Screws[i];
            values[i] = (cell.TorqueNm ?? 0, cell.AngleDeg ?? 0);
        }

        return values;
    }

    public ScrewingRowViewModel RecordScrew(
        string serialNumber,
        int screwNumber,
        double torqueNm,
        double angleDeg,
        double depthMm)
    {
        var row = EnsureRow(serialNumber);
        row.RecordScrew(screwNumber, torqueNm, angleDeg, depthMm);
        Publish();
        return row;
    }

    /// <summary>
    /// One visible sample row, SN exactly TEST, random torque/angle/depth on screws 1–17.
    /// Idempotent: does not replace an existing TEST row.
    /// </summary>
    public ScrewingRowViewModel SeedTestRow(Random? random = null)
    {
        lock (_gate)
        {
            if (_bySerial.TryGetValue(SampleSerialNumber, out var existing))
            {
                return existing;
            }
        }

        random ??= Random.Shared;
        for (var i = 1; i <= ScrewingDatabaseToolModule.ScrewCount; i++)
        {
            var torqueNm = Math.Round(1.70 + random.NextDouble() * 0.20, 2);
            var angleDeg = random.Next(700, 731);
            var depthMm = Math.Round(4.00 + random.NextDouble() * 0.20, 2);
            RecordScrew(SampleSerialNumber, i, torqueNm, angleDeg, depthMm);
        }

        return EnsureRow(SampleSerialNumber);
    }

    private void Publish()
    {
        IObserver<IReadOnlyList<ScrewingRowViewModel>>[] observers;
        IReadOnlyList<ScrewingRowViewModel> snapshot;
        lock (_gate)
        {
            observers = _observers.ToArray();
            snapshot = _rows.ToArray();
        }

        foreach (var observer in observers)
        {
            observer.OnNext(snapshot);
        }
    }

    private sealed class ChangeStream : IObservable<IReadOnlyList<ScrewingRowViewModel>>
    {
        private readonly ScrewingLog _owner;

        public ChangeStream(ScrewingLog owner) => _owner = owner;

        public IDisposable Subscribe(IObserver<IReadOnlyList<ScrewingRowViewModel>> observer)
        {
            ArgumentNullException.ThrowIfNull(observer);
            IReadOnlyList<ScrewingRowViewModel> snapshot;
            lock (_owner._gate)
            {
                _owner._observers.Add(observer);
                snapshot = _owner._rows.ToArray();
            }

            observer.OnNext(snapshot);
            return new Unsub(_owner, observer);
        }
    }

    private sealed class Unsub : IDisposable
    {
        private readonly ScrewingLog _owner;
        private readonly IObserver<IReadOnlyList<ScrewingRowViewModel>> _observer;

        public Unsub(ScrewingLog owner, IObserver<IReadOnlyList<ScrewingRowViewModel>> observer)
        {
            _owner = owner;
            _observer = observer;
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                _owner._observers.Remove(_observer);
            }
        }
    }
}
