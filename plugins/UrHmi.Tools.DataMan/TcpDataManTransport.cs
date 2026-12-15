using System.Net.Sockets;

namespace UrHmi.Tools.DataMan;

internal sealed class TcpDataManTransport : IDataManTransport
{
    private TcpClient? _client;
    private NetworkStream? _stream;
    private string? _lastOpenError;
    private string _endpoint = DataManConfiguration.CreateDefault().EndpointDisplay;

    public bool IsOpen => _client is { Connected: true } && _stream is not null;

    public void Open(DataManConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _endpoint = configuration.EndpointDisplay;
        Close();
        if (string.IsNullOrWhiteSpace(configuration.Host))
        {
            _lastOpenError = DataManEndpoint.DescribeOpenFailure(
                configuration,
                new InvalidOperationException("host is empty"));
            throw new InvalidOperationException(_lastOpenError);
        }

        TcpClient? client = null;
        try
        {
            client = new TcpClient { NoDelay = true };
            var connect = client.ConnectAsync(configuration.Host.Trim(), configuration.Port);
            if (!connect.Wait(TimeSpan.FromMilliseconds(configuration.ConnectTimeoutMs)))
            {
                throw new TimeoutException($"Connect to {_endpoint} timed out.");
            }

            connect.GetAwaiter().GetResult();
            var stream = client.GetStream();
            stream.ReadTimeout = configuration.ReadTimeoutMs;
            stream.WriteTimeout = configuration.ReadTimeoutMs;
            _lastOpenError = null;
            _stream = stream;
            _client = client;
            client = null;
        }
        catch (Exception ex)
        {
            var inner = ex is AggregateException aggregate ? aggregate.GetBaseException() : ex;
            _lastOpenError = DataManEndpoint.DescribeOpenFailure(configuration, inner);
            throw new InvalidOperationException(_lastOpenError, inner);
        }
        finally
        {
            client?.Dispose();
        }
    }

    public void DiscardInBuffer()
    {
        var stream = _stream;
        if (stream is null || !stream.DataAvailable)
        {
            return;
        }

        while (stream.DataAvailable)
        {
            if (stream.ReadByte() < 0)
            {
                break;
            }
        }
    }

    public void Write(ReadOnlySpan<byte> bytes)
    {
        var stream = RequireOpen();
        stream.Write(bytes);
    }

    public string ReadReply(TimeSpan timeout)
    {
        var stream = RequireOpen();
        var previous = stream.ReadTimeout;
        var deadline = DateTime.UtcNow + (timeout <= TimeSpan.Zero ? TimeSpan.FromMilliseconds(1) : timeout);
        try
        {
            var buffer = new MemoryStream();
            var one = new byte[1];
            while (true)
            {
                var remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    break;
                }

                stream.ReadTimeout = (int)Math.Clamp(remaining.TotalMilliseconds, 1, int.MaxValue);
                int read;
                try
                {
                    read = stream.Read(one, 0, 1);
                }
                catch (IOException ex) when (IsTimeout(ex))
                {
                    break;
                }

                if (read == 0)
                {
                    break;
                }

                if (one[0] is DataManProtocol.CarriageReturn or DataManProtocol.LineFeed)
                {
                    if (buffer.Length == 0)
                    {
                        continue;
                    }

                    break;
                }

                buffer.WriteByte(one[0]);
            }

            return DataManProtocol.Text.GetString(buffer.ToArray());
        }
        finally
        {
            stream.ReadTimeout = previous;
        }
    }

    public void Dispose() => Close();

    private NetworkStream RequireOpen()
    {
        if (_stream is not null && _client is { Connected: true })
        {
            return _stream;
        }

        throw new InvalidOperationException(
            _lastOpenError
            ?? $"{_endpoint} is not connected. Device listing the reader is not the same as this process opening TCP.");
    }

    private static bool IsTimeout(IOException exception) =>
        exception.InnerException is SocketException socket
        && socket.SocketErrorCode is SocketError.TimedOut or SocketError.WouldBlock;

    private void Close()
    {
        try
        {
            _stream?.Dispose();
        }
        catch (IOException)
        {
        }
        finally
        {
            _stream = null;
        }

        try
        {
            _client?.Dispose();
        }
        catch (IOException)
        {
        }
        finally
        {
            _client = null;
        }
    }
}
