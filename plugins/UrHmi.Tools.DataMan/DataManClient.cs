using System.Diagnostics;
using System.Text;
using UrHmi.Domain;
using UrHmi.Domain.Process;

namespace UrHmi.Tools.DataMan;

internal sealed class DataManClient : IDataManClient
{
    private readonly IDataManTransport _transport;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _observersGate = new();
    private readonly List<IObserver<DataManReading>> _observers = [];
    private DataManConfiguration _configuration;
    private DataManReading _current = DataManReading.Unavailable();
    private bool _disposed;

    public DataManClient(DataManConfiguration configuration, IDataManTransport transport)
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
                // LastError is already published; the HMI must stay up if TCP is down.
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
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            EnsureOpenLocked();
            _transport.DiscardInBuffer();
            _transport.Write(DataManProtocol.Trigger);
            var payload = ReadSerialLocked();
            if (string.IsNullOrWhiteSpace(payload))
            {
                throw new InvalidOperationException(
                    $"DataMan {_configuration.EndpointDisplay} returned an empty read after TRIGGER ON.");
            }

            var now = DateTimeOffset.UtcNow;
            Publish(new DataManReading(
                new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Live(payload, now)));
            return payload;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            PublishReadFailure(ex.Message);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void ApplyEndpoint(string host, int port)
    {
        if (!DataManConfiguration.IsValidHost(host))
        {
            throw new ArgumentException(
                "tcp.host must be empty, an IP, or a host name — not a COM port.",
                nameof(host));
        }

        if (!DataManConfiguration.IsValidPort(port))
        {
            port = DataManConfiguration.DefaultPort;
        }

        var trimmed = host?.Trim() ?? string.Empty;
        _gate.Wait();
        try
        {
            if (string.Equals(_configuration.Host, trimmed, StringComparison.OrdinalIgnoreCase)
                && _configuration.Port == port
                && _transport.IsOpen)
            {
                return;
            }

            _configuration = _configuration with { Host = trimmed, Port = port };
            EnsureOpenLocked(force: true);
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

    private string ReadSerialLocked()
    {
        var budget = TimeSpan.FromMilliseconds(Math.Max(1, _configuration.ReadTimeoutMs));
        var clock = Stopwatch.StartNew();
        var gathered = new StringBuilder();
        while (clock.Elapsed < budget)
        {
            var remaining = budget - clock.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                break;
            }

            var chunk = _transport.ReadReply(remaining);
            if (chunk.Length == 0)
            {
                break;
            }

            if (gathered.Length > 0)
            {
                gathered.Append('\n');
            }

            gathered.Append(chunk);
            var serial = DataManProtocol.ExtractSerial(gathered.ToString());
            if (serial.Length > 0)
            {
                return serial;
            }
        }

        return DataManProtocol.ExtractSerial(gathered.ToString());
    }

    private void PublishReadFailure(string message)
    {
        var now = DateTimeOffset.UtcNow;
        if (_transport.IsOpen)
        {
            Publish(new DataManReading(
                new ChannelHealth(
                    BarcodeSnapshot.ChannelId,
                    LinkState.Connected,
                    now,
                    TimeSpan.Zero,
                    message),
                Current.SerialNumber.Freshness == Freshness.Unavailable
                    ? TimedValue<string>.Unavailable()
                    : Current.SerialNumber));
            return;
        }

        Publish(DataManReading.Unavailable(message));
    }

    private void EnsureOpenLocked(bool force = false)
    {
        if (!force && _transport.IsOpen)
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
                ? DataManEndpoint.DescribeOpenFailure(_configuration, ex)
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
        private readonly DataManClient _owner;
        private readonly IObserver<DataManReading> _observer;

        public Unsub(DataManClient owner, IObserver<DataManReading> observer)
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
