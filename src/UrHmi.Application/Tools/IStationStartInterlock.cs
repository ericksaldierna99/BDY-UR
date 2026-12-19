namespace UrHmi.Application.Tools;

/// <summary>
/// After Stop (Dashboard button or plugin <c>StopStationAsync</c>), Start stays
/// disabled until a full Reset completes.
/// </summary>
public interface IStationStartInterlock
{
    bool IsStartBlocked { get; }

    event EventHandler? Changed;

    void BlockAfterStop();

    void ReleaseAfterReset();
}
