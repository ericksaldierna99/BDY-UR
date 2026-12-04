using UrHmi.Domain.Process;

namespace UrHmi.Tools.Abstractions;

/// <summary>
/// Optional tool-module surface for the last scanned serial number.
/// Implemented by the DataMan plugin; Dashboard and Settings bind this, not serial types.
/// </summary>
public interface IBarcodeTelemetry
{
    BarcodeSnapshot Current { get; }

    IObservable<BarcodeSnapshot> Snapshots { get; }

    string PortName { get; }

    string Model { get; }

    /// <summary>Persist a new COM port in plugin config. Serial framing stays in the plugin.</summary>
    void ApplyPortName(string portName);
}
