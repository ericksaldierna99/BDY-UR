namespace UrHmi.Application.Tools;

public sealed class StationStartInterlock : IStationStartInterlock
{
    private readonly object _gate = new();
    private bool _blocked;

    public bool IsStartBlocked
    {
        get
        {
            lock (_gate)
            {
                return _blocked;
            }
        }
    }

    public event EventHandler? Changed;

    public void BlockAfterStop() => Set(blocked: true);

    public void ReleaseAfterReset() => Set(blocked: false);

    private void Set(bool blocked)
    {
        lock (_gate)
        {
            if (_blocked == blocked)
            {
                return;
            }

            _blocked = blocked;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
