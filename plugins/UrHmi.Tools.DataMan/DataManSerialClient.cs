using UrHmi.Domain;
using UrHmi.Domain.Process;

namespace UrHmi.Tools.DataMan;

internal sealed class DataManSerialClient : IDataManClient
{
    private readonly IDataManTransport _transport;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _observersGate = new();
    private readonly List<IObserver<DataManReading>> _observers = [];
    private DataManConfiguration _configuration;
    private DataManReading _current = DataManReading.Unavailable();
    private bool _disposed;

    public DataManSerialClient(DataManConfiguration configuration, IDataManTransport transport)
    {
        _configuration = configuration ?? DataManConfiguration.CreateDefault();
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public DataManReading Current
    {
        get
        {
            lock (_observersGate)
            {
                return _current;
            }
        }
    }

    public DataManConfiguration Configuration => _configuration;

    public void Start()
    {
        _gate.Wait();
        try
        {
            try
            {
                EnsureOpenLocked();
            }
            catch (Exception)
            {
                // LastError is already published; the HMI must stay up if COM is busy.
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> TriggerAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var sentOn = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureOpenLocked();
            _transport.DiscardInBuffer();
            _transport.Write(DataManProtocol.TriggerOn);
            sentOn = true;
            var raw = _transport.ReadUntilCr(TimeSpan.FromMilliseconds(_configuration.ReadTimeoutMs));
            var payload = DataManProtocol.Normalize(raw);
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new InvalidOperationException("DataMan returned an empty read.");
            }

            var now = DateTimeOffset.UtcNow;
            Publish(new DataManReading(
                new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Live(payload, now)));
            return payload;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Publish(DataManReading.Unavailable(ex.Message));
            throw;
        }
        finally
        {
            if (sentOn)
            {
                try
                {
                    _transport.Write(DataManProtocol.TriggerOff);
                }
                catch (Exception)
                {
                    // Keep the original trigger/read error; OFF is best-effort.
                }
            }

            _gate.Release();
        }
    }

    public void ApplyPortName(string portName)
    {
        if (!DataManConfiguration.IsValidPortName(portName))
        {
            throw new ArgumentException("serial.portName must be a COM port such as COM3.", nameof(portName));
        }

        var trimmed = portName.Trim();
        _gate.Wait();
        try
        {
            if (string.Equals(_configuration.PortName, trimmed, StringComparison.OrdinalIgnoreCase)
                && _transport.IsOpen)
            {
                return;
            }

            _configuration = _configuration with { PortName = trimmed };
            try
            {
                _transport.Open(_configuration);
                var now = DateTimeOffset.UtcNow;
                Publish(new DataManReading(
                    new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                    Current.SerialNumber));
            }
            catch (Exception ex)
            {
                var message = ex.InnerException is null
                    ? DataManPort.DescribeOpenFailure(_configuration.PortName, ex)
                    : ex.Message;
                Publish(DataManReading.Unavailable(message));
                throw new InvalidOperationException(message, ex);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public IDisposable Subscribe(IObserver<DataManReading> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_observersGate)
        {
            _observers.Add(observer);
        }

        observer.OnNext(Current);
        return new Unsub(this, observer);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _transport.Dispose();
        _gate.Dispose();
    }

    private void EnsureOpenLocked()
    {
        if (_transport.IsOpen)
        {
            return;
        }

        try
        {
            _transport.Open(_configuration);
            var now = DateTimeOffset.UtcNow;
            Publish(new DataManReading(
                new ChannelHealth(
                    BarcodeSnapshot.ChannelId,
                    LinkState.Connected,
                    now,
                    TimeSpan.Zero,
                    null),
                Current.SerialNumber));
        }
        catch (Exception ex)
        {
            var message = ex.InnerException is null
                ? DataManPort.DescribeOpenFailure(_configuration.PortName, ex)
                : ex.Message;
            Publish(DataManReading.Unavailable(message));
            throw new InvalidOperationException(message, ex);
        }
    }

    private void Publish(DataManReading reading)
    {
        IObserver<DataManReading>[] observers;
        lock (_observersGate)
        {
            _current = reading;
            observers = _observers.ToArray();
        }

        foreach (var observer in observers)
        {
            observer.OnNext(reading);
        }
    }

    private sealed class Unsub : IDisposable
    {
        private readonly DataManSerialClient _owner;
        private readonly IObserver<DataManReading> _observer;

        public Unsub(DataManSerialClient owner, IObserver<DataManReading> observer)
        {
            _owner = owner;
            _observer = observer;
        }

        public void Dispose()
        {
            lock (_owner._observersGate)
            {
                _owner._observers.Remove(_observer);
            }
        }
    }
}
