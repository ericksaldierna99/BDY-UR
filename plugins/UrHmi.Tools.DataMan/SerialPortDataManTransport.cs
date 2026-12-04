using System.IO.Ports;

namespace UrHmi.Tools.DataMan;

internal sealed class SerialPortDataManTransport : IDataManTransport
{
    private SerialPort? _port;
    private string? _lastOpenError;
    private string _portName = DataManConfiguration.DefaultPortName;

    public bool IsOpen => _port is { IsOpen: true };

    public void Open(DataManConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _portName = configuration.PortName;
        Close();
        var devicePath = DataManPort.ToDevicePath(configuration.PortName);
        SerialPort? port = null;
        try
        {
            port = new SerialPort(
                devicePath,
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
            if (!port.IsOpen)
            {
                throw new InvalidOperationException(
                    $"SerialPort.Open() returned without opening {devicePath}.");
            }

            _lastOpenError = null;
            _port = port;
            port = null;
        }
        catch (Exception ex)
        {
            _lastOpenError = DataManPort.DescribeOpenFailure(configuration.PortName, ex);
            throw new InvalidOperationException(_lastOpenError, ex);
        }
        finally
        {
            port?.Dispose();
        }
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

    private SerialPort RequireOpen()
    {
        if (_port is { IsOpen: true } open)
        {
            return open;
        }

        throw new InvalidOperationException(
            _lastOpenError
            ?? $"{_portName} ({DataManPort.ToDevicePath(_portName)}) is not open in this process. Device Manager listing the port is not the same as Open() succeeding.");
    }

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
