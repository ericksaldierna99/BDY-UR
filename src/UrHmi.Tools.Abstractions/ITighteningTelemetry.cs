using UrHmi.Domain.Process;

namespace UrHmi.Tools.Abstractions;

/// <summary>
/// Optional tool-module surface for live tightening samples.
/// Implemented by the screwdriver plugin; Dashboard binds this, not Spin types.
/// </summary>
public interface ITighteningTelemetry
{
    TighteningSnapshot Current { get; }

    IObservable<TighteningSnapshot> Snapshots { get; }
}
