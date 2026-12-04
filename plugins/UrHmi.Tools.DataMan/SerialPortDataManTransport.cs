using System.IO.Ports;

namespace UrHmi.Tools.DataMan;

internal sealed class SerialPortDataManTransport : IDataManTransport
{
    private SerialPort? _port;

    public bool IsOpen => _port is { IsOpen: true };

    public void Open(DataManConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        Close();
        var port = new SerialPort(
            configuration.PortName,
            configuration.BaudRate,
            Enum.Parse<Parity>(configuration.Parity, ignoreCase: true),
            configuration.DataBits,
            Enum.Parse<StopBits>(configuration.StopBits, ignoreCase: true))
        {
            Handshake = Handshake.None,
            NewLine = "\r",
            ReadTimeout = configuration.ReadTimeoutMs,
            WriteTimeout = configuration.ReadTimeoutMs,
            DtrEnable = true,
            RtsEnable = true
        };
        port.Open();
        _port = port;
    }

    public void DiscardInBuffer() => _port?.DiscardInBuffer();

    public void Write(ReadOnlySpan<byte> bytes)
    {
        var port = RequireOpen();
        var buffer = bytes.ToArray();
        port.Write(buffer, 0, buffer.Length);
    }

    public string ReadUntilCr(TimeSpan timeout)
    {
        var port = RequireOpen();
        var previous = port.ReadTimeout;
        port.ReadTimeout = timeout <= TimeSpan.Zero
            ? previous
            : (int)Math.Clamp(timeout.TotalMilliseconds, 1, int.MaxValue);
        try
        {
            return port.ReadTo("\r");
        }
        finally
        {
            port.ReadTimeout = previous;
        }
    }

    public void Dispose() => Close();

    private SerialPort RequireOpen() =>
        _port is { IsOpen: true } open
            ? open
            : throw new InvalidOperationException("DataMan serial port is not open.");

    private void Close()
    {
        if (_port is null)
        {
            return;
        }

        try
        {
            if (_port.IsOpen)
            {
                _port.Close();
            }
        }
        catch (IOException)
        {
        }
        finally
        {
            _port.Dispose();
            _port = null;
        }
    }
}
