using System.Net.Sockets;
using Microsoft.Extensions.Logging;

namespace UrHmi.Infrastructure.Plc;

internal sealed class EthernetIpClient : IAsyncDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(2);

    private readonly ILogger _logger;
    private readonly SemaphoreSlim _io = new(1, 1);
    private readonly byte _slot;
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private uint _sessionHandle;
    private long _senderContext;

    public EthernetIpClient(ILogger logger, byte slot)
    {
        _logger = logger;
        _slot = slot;
    }

    public bool IsConnected
    {
        get
        {
            lock (this)
            {
                return _tcp is { Connected: true } && _sessionHandle != 0;
            }
        }
    }

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DisconnectUnlockedAsync().ConfigureAwait(false);
            var tcp = new TcpClient { NoDelay = true };
            using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectCts.CancelAfter(ConnectTimeout);
            try
            {
                await tcp.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException or TimeoutException)
            {
                tcp.Dispose();
                throw new InvalidOperationException($"EtherNet/IP connect to {host}:{port} failed: {ex.Message}", ex);
            }

            _tcp = tcp;
            _stream = tcp.GetStream();
            var register = EthernetIpCodec.PackRegisterSession(NextContext());
            await SendRawUnlockedAsync(register, cancellationToken).ConfigureAwait(false);
            var (header, _) = await ReceiveUnlockedAsync(cancellationToken).ConfigureAwait(false);
            if (header.Command != EthernetIpProtocol.RegisterSession || header.Status != 0 || header.SessionHandle == 0)
            {
                await DisconnectUnlockedAsync().ConfigureAwait(false);
                throw new InvalidOperationException(
                    $"EtherNet/IP RegisterSession failed. status=0x{header.Status:X8} session={header.SessionHandle}.");
            }

            _sessionHandle = header.SessionHandle;
            _logger.LogInformation("EtherNet/IP session {Session} opened on {Host}:{Port}.", _sessionHandle, host, port);
        }
        finally
        {
            _io.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        await _io.WaitAsync().ConfigureAwait(false);
        try
        {
            await DisconnectUnlockedAsync().ConfigureAwait(false);
        }
        finally
        {
            _io.Release();
        }
    }

    public Task<CipServiceResult> ReadTagAsync(string tag, CancellationToken cancellationToken) =>
        SendEmbeddedAsync(EthernetIpCodec.PackReadTag(tag, 1), cancellationToken);

    public Task<CipServiceResult> WriteTagAsync(
        string tag,
        CipDataType type,
        object? value,
        CancellationToken cancellationToken) =>
        SendEmbeddedAsync(
            EthernetIpCodec.PackWriteTag(tag, type, EthernetIpCodec.EncodeValue(type, value), 1),
            cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
        _io.Dispose();
    }

    private async Task<CipServiceResult> SendEmbeddedAsync(byte[] embedded, CancellationToken cancellationToken)
    {
        await _io.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_stream is null || _sessionHandle == 0)
            {
                throw new InvalidOperationException("EtherNet/IP session is not connected.");
            }

            var cip = EthernetIpCodec.PackUnconnectedSend(embedded, _slot);
            var packet = EthernetIpCodec.PackSendRrData(_sessionHandle, NextContext(), cip);
            await SendRawUnlockedAsync(packet, cancellationToken).ConfigureAwait(false);
            var (header, payload) = await ReceiveUnlockedAsync(cancellationToken).ConfigureAwait(false);
            if (header.Command != EthernetIpProtocol.SendRrData)
            {
                throw new InvalidOperationException($"Unexpected EtherNet/IP command 0x{header.Command:X4}.");
            }

            if (header.Status != 0)
            {
                throw new InvalidOperationException($"EtherNet/IP SendRRData failed with status 0x{header.Status:X8}.");
            }

            var cipPayload = EthernetIpCodec.ParseSendRrDataCip(payload);
            return EthernetIpCodec.UnwrapUnconnectedSend(EthernetIpCodec.ParseCipService(cipPayload));
        }
        finally
        {
            _io.Release();
        }
    }

    private async Task SendRawUnlockedAsync(byte[] packet, CancellationToken cancellationToken)
    {
        if (_stream is null)
        {
            throw new InvalidOperationException("EtherNet/IP socket is closed.");
        }

        await _stream.WriteAsync(packet, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(EncapsulationHeader Header, byte[] Payload)> ReceiveUnlockedAsync(CancellationToken cancellationToken)
    {
        if (_stream is null)
        {
            throw new InvalidOperationException("EtherNet/IP socket is closed.");
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(RequestTimeout);
        var headerBuffer = await ReadExactAsync(_stream, EthernetIpProtocol.EncapsulationHeaderSize, timeoutCts.Token)
            .ConfigureAwait(false);
        var header = EthernetIpCodec.ParseHeader(headerBuffer);
        var payload = header.Length == 0
            ? []
            : await ReadExactAsync(_stream, header.Length, timeoutCts.Token).ConfigureAwait(false);
        return (header, payload);
    }

    private async Task DisconnectUnlockedAsync()
    {
        try
        {
            if (_stream is not null && _sessionHandle != 0)
            {
                var unregister = EthernetIpCodec.PackUnRegisterSession(_sessionHandle, NextContext());
                await _stream.WriteAsync(unregister).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "EtherNet/IP UnRegisterSession ignored during disconnect.");
        }

        _stream = null;
        _sessionHandle = 0;
        _tcp?.Dispose();
        _tcp = null;
    }

    private ulong NextContext() => (ulong)Interlocked.Increment(ref _senderContext);

    private static async Task<byte[]> ReadExactAsync(NetworkStream stream, int count, CancellationToken cancellationToken)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("EtherNet/IP socket closed while reading.");
            }

            offset += read;
        }

        return buffer;
    }
}
