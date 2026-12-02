using Microsoft.Extensions.Logging;
using UrHmi.Domain;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Infrastructure.Observables;

namespace UrHmi.Infrastructure.Plc;

public sealed class PlaceholderPlcChannel : IPlcChannel
{
    private readonly ILogger<PlaceholderPlcChannel> _logger;
    private ChannelHealth _health = ChannelHealth.Disconnected(ChannelIds.Plc);

    public PlaceholderPlcChannel(ILogger<PlaceholderPlcChannel> logger)
    {
        _logger = logger;
    }

    public ChannelHealth Health => _health;

    public IObservable<PlcSnapshot> Snapshots => NeverObservable<PlcSnapshot>.Instance;

    public Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "PLC channel placeholder: transport is not EtherNet/IP. {Host}:{Port} was not opened.",
            host,
            port);
        _health = ChannelHealth.Disconnected(ChannelIds.Plc, "PLC transport is not implemented.");
        return Task.CompletedTask;
    }

    public Task DisconnectAsync()
    {
        _health = ChannelHealth.Disconnected(ChannelIds.Plc);
        return Task.CompletedTask;
    }

    public Task ReadProcessAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<WriteResult> WriteAsync(PlcWriteRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(new WriteResult(
            WriteOutcome.Rejected,
            request.CorrelationId,
            "PLC writes require plc.transport=ethernetip."));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
