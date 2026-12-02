using UrHmi.Domain.Plc;

namespace UrHmi.Domain.Ports;

/// <summary>
/// Sole PLC boundary. EtherNet/IP CIP is the CompactLogix implementation of this port.
/// </summary>
public interface IPlcChannel : IAsyncDisposable
{
    ChannelHealth Health { get; }

    IObservable<PlcSnapshot> Snapshots { get; }

    Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default);

    Task DisconnectAsync();

    Task ReadProcessAsync(CancellationToken cancellationToken = default);

    Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default);
}
