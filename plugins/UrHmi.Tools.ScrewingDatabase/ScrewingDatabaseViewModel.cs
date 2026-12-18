using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UrHmi.Tools.ScrewingDatabase;

public sealed partial class ScrewingDatabaseViewModel : ObservableObject, IDisposable
{
    private readonly ScrewingLog _log;
    private readonly SynchronizationContext? _ui;
    private readonly IDisposable _subscription;
    private int _disposed;

    public ScrewingDatabaseViewModel(ScrewingLog log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _ui = SynchronizationContext.Current;
        Rows = new ObservableCollection<ScrewingRowViewModel>(_log.Rows);
        _subscription = _log.Changes.Subscribe(new RowsObserver(this));
    }

    public string Title => ScrewingDatabaseToolModule.DisplayNameValue;

    public string Caption =>
        "One row per DataMan SN. Each Screw 1–17 cell shows Torque (Nm), Angle (°), and Final Insertion Depth (mm). Read-only log.";

    public ObservableCollection<ScrewingRowViewModel> Rows { get; }

    public IReadOnlyList<ScrewingRowViewModel> Snapshot => _log.Rows;

    public ScrewingRowViewModel RecordScrew(
        string serialNumber,
        int screwNumber,
        double torqueNm,
        double angleDeg,
        double depthMm) =>
        _log.RecordScrew(serialNumber, screwNumber, torqueNm, angleDeg, depthMm);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _subscription.Dispose();
    }

    private void ReplaceRows(IReadOnlyList<ScrewingRowViewModel> rows)
    {
        void Apply()
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (i < Rows.Count)
                {
                    if (!ReferenceEquals(Rows[i], rows[i]))
                    {
                        Rows[i] = rows[i];
                    }
                }
                else
                {
                    Rows.Add(rows[i]);
                }
            }

            while (Rows.Count > rows.Count)
            {
                Rows.RemoveAt(Rows.Count - 1);
            }
        }

        if (_ui is null || SynchronizationContext.Current == _ui)
        {
            Apply();
            return;
        }

        _ui.Post(_ => Apply(), null);
    }

    private sealed class RowsObserver : IObserver<IReadOnlyList<ScrewingRowViewModel>>
    {
        private readonly ScrewingDatabaseViewModel _owner;

        public RowsObserver(ScrewingDatabaseViewModel owner) => _owner = owner;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(IReadOnlyList<ScrewingRowViewModel> value) => _owner.ReplaceRows(value);
    }
}
