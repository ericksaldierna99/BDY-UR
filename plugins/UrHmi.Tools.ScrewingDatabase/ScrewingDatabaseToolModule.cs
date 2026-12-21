using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.ScrewingDatabase;

public sealed class ScrewingDatabaseToolModule : IToolModule, IScrewingMeasurements
{
    public const string ModuleId = "screwing-database";
    public const string DisplayNameValue = "Screwing Database";
    public const int ScrewCount = ScrewOverlayLayout.Count;

    private readonly object _gate = new();
    private readonly ScrewingLog _log = new();
    private ScrewingCycleRecorder? _recorder;

    public ScrewingDatabaseToolModule()
    {
        _log.SeedTestRow();
    }

    public string Id => ModuleId;

    public string DisplayName => DisplayNameValue;

    public IReadOnlyList<string> RequiredPlcTags => [];

    public bool ShowInToolManagement => false;

    internal ScrewingLog Log => _log;

    public IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber) =>
        _log.ReadTorqueAndAngle(serialNumber);

    public void AttachHost(IToolHost host) => EnsureRecorder(host);

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        EnsureRecorder(host);
        return new ScrewingDatabaseViewModel(_log);
    }

    private void EnsureRecorder(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        lock (_gate)
        {
            _recorder ??= new ScrewingCycleRecorder(_log);
            _recorder.Bind(host);
        }
    }
}
