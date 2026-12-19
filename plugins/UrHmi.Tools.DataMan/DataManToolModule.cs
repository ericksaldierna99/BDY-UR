using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.DataMan;

public sealed class DataManToolModule : IToolModule, IBarcodeTelemetry
{
    private readonly Func<DataManConfiguration, IDataManClient> _createClient;
    private readonly object _gate = new();
    private readonly List<IObserver<BarcodeSnapshot>> _observers = [];
    private IDataManClient? _client;
    private DataManScannerTrigger? _scannerTrigger;
    private DataManConfiguration _configuration = DataManConfiguration.CreateDefault();

    public DataManToolModule()
        : this(CreateLiveClient)
    {
    }

    internal DataManToolModule(Func<DataManConfiguration, IDataManClient> createClient)
    {
        _createClient = createClient ?? CreateLiveClient;
        Snapshots = new SnapshotStream(this);
    }

    public string Id => "dataman";

    public string DisplayName => "DataMan";

    public IReadOnlyList<string> RequiredPlcTags => [];

    public string Host
    {
        get
        {
            lock (_gate)
            {
                return (_client?.Configuration ?? _configuration).Host;
            }
        }
    }

    public int Port
    {
        get
        {
            lock (_gate)
            {
                return (_client?.Configuration ?? _configuration).Port;
            }
        }
    }

    public string Model
    {
        get
        {
            lock (_gate)
            {
                return (_client?.Configuration ?? _configuration).ToolModel;
            }
        }
    }

    public BarcodeSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return Map(_client?.Current ?? DataManReading.Unavailable());
            }
        }
    }

    public IObservable<BarcodeSnapshot> Snapshots { get; }

    public void Activate() => EnsureClient();

    public void AttachHost(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        EnsureClient();
        lock (_gate)
        {
            _scannerTrigger?.Dispose();
            _scannerTrigger = new DataManScannerTrigger(this, host);
        }
    }

    public Task TriggerAsync(CancellationToken cancellationToken = default)
    {
        var client = EnsureClient();
        return client.TriggerAsync(cancellationToken);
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

        var client = EnsureClient();
        var updated = client.Configuration with { Host = host?.Trim() ?? string.Empty, Port = port };
        DataManConfigStore.Save(updated, DataManConfigStore.ResolvePath());
        client.ApplyEndpoint(updated.Host, updated.Port);
        lock (_gate)
        {
            _configuration = updated;
        }
    }

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = DataManConfigStore.LoadOrCreate();
        var client = EnsureClient(configuration);
        return new DataManViewModel(host, client.Configuration, client);
    }

    internal static IDataManClient CreateLiveClient(DataManConfiguration configuration)
    {
        var client = new DataManClient(configuration, new TcpDataManTransport());
        client.Start();
        return client;
    }

    private IDataManClient EnsureClient(DataManConfiguration? configuration = null)
    {
        lock (_gate)
        {
            if (_client is not null)
            {
                return _client;
            }

            var loaded = configuration ?? DataManConfigStore.LoadOrCreate();
            _configuration = loaded;
            _client = _createClient(loaded);
            _client.Subscribe(new ReadingObserver(this));
            return _client;
        }
    }

    private void Publish(DataManReading reading)
    {
        var snapshot = Map(reading);
        IObserver<BarcodeSnapshot>[] observers;
        lock (_gate)
        {
            observers = _observers.ToArray();
        }

        foreach (var observer in observers)
        {
            observer.OnNext(snapshot);
        }
    }

    private static BarcodeSnapshot Map(DataManReading reading) =>
        new(reading.Channel, reading.SerialNumber);

    private sealed class ReadingObserver : IObserver<DataManReading>
    {
        private readonly DataManToolModule _owner;

        public ReadingObserver(DataManToolModule owner) => _owner = owner;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(DataManReading value) => _owner.Publish(value);
    }

    private sealed class SnapshotStream : IObservable<BarcodeSnapshot>
    {
        private readonly DataManToolModule _owner;

        public SnapshotStream(DataManToolModule owner) => _owner = owner;

        public IDisposable Subscribe(IObserver<BarcodeSnapshot> observer)
        {
            ArgumentNullException.ThrowIfNull(observer);
            _owner.EnsureClient();
            lock (_owner._gate)
            {
                _owner._observers.Add(observer);
            }

            observer.OnNext(_owner.Current);
            return new Unsub(_owner, observer);
        }
    }

    private sealed class Unsub : IDisposable
    {
        private readonly DataManToolModule _owner;
        private readonly IObserver<BarcodeSnapshot> _observer;

        public Unsub(DataManToolModule owner, IObserver<BarcodeSnapshot> observer)
        {
            _owner = owner;
            _observer = observer;
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                _owner._observers.Remove(_observer);
            }
        }
    }
}
