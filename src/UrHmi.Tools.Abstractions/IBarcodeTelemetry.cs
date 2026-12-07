using UrHmi.Domain.Process;

namespace UrHmi.Tools.Abstractions;

/// <summary>
/// Optional tool-module surface for the last scanned serial number.
/// Implemented by the DataMan plugin; Dashboard and Settings bind this, not TCP types.
/// </summary>
public interface IBarcodeTelemetry
{
    BarcodeSnapshot Current { get; }

    IObservable<BarcodeSnapshot> Snapshots { get; }

    string Host { get; }

    int Port { get; }

    string Model { get; }

    /// <summary>Persist host/port in plugin config. TCP framing stays in the plugin.</summary>
    void ApplyEndpoint(string host, int port);
}
