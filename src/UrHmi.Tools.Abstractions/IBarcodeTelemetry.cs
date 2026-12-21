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

    /// <summary>
    /// Acquire a code. Framing stays in the plugin; core only requests a scan
    /// (manual Tools Trigger or plugin-owned <c>scanner.trigger</c> / HMI_TriggerScanner).
    /// </summary>
    Task TriggerAsync(CancellationToken cancellationToken = default);
}
