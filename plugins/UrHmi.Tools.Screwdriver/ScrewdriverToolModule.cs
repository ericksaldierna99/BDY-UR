using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Screwdriver;

public sealed class ScrewdriverToolModule : IToolModule, ITighteningTelemetry
{
    private readonly Func<ScrewdriverConfiguration, ISpinBridgeClient> _createClient;
    private readonly object _gate = new();
    private readonly List<IObserver<TighteningSnapshot>> _observers = [];
    private ISpinBridgeClient? _client;

    public ScrewdriverToolModule()
        : this(CreateLiveClient)
    {
    }

    internal ScrewdriverToolModule(Func<ScrewdriverConfiguration, ISpinBridgeClient> createClient)
    {
        _createClient = createClient ?? CreateLiveClient;
        Snapshots = new SnapshotStream(this);
    }

    public string Id => "screwdriver";

    public string DisplayName => "Atornillado";

    public IReadOnlyList<string> RequiredPlcTags => ScrewdriverTags.Required;

    public TighteningSnapshot Current
    {
        get
        {
            lock (_gate)
            {
                return Map(_client?.Current ?? SpinBridgeReading.Unavailable());
            }
        }
    }

    public IObservable<TighteningSnapshot> Snapshots { get; }

    public void Activate() => EnsureClient();

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = ScrewdriverConfigStore.LoadOrCreate();
        var client = EnsureClient(configuration);
        return new ScrewdriverViewModel(host, configuration, client);
    }

    internal static ISpinBridgeClient CreateLiveClient(ScrewdriverConfiguration configuration)
    {
        var client = new SpinBridgeOpcUaClient(configuration);
        client.Start();
        return client;
    }

    private ISpinBridgeClient EnsureClient(ScrewdriverConfiguration? configuration = null)
    {
        lock (_gate)
        {
            if (_client is not null)
            {
                return _client;
            }

            var loaded = configuration ?? ScrewdriverConfigStore.LoadOrCreate();
            _client = _createClient(loaded);
            _client.Subscribe(new ReadingObserver(this));
            return _client;
        }
    }

    private void Publish(SpinBridgeReading reading)
    {
        var snapshot = Map(reading);
        IObserver<TighteningSnapshot>[] observers;
        lock (_gate)
        {
            observers = _observers.ToArray();
        }

        foreach (var observer in observers)
        {
            observer.OnNext(snapshot);
        }
    }

    private static TighteningSnapshot Map(SpinBridgeReading reading) =>
        new(reading.Channel, reading.TorqueNm, reading.AngleDeg, reading.DepthMm);

    private sealed class ReadingObserver : IObserver<SpinBridgeReading>
    {
        private readonly ScrewdriverToolModule _owner;

        public ReadingObserver(ScrewdriverToolModule owner) => _owner = owner;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(SpinBridgeReading value) => _owner.Publish(value);
    }

    private sealed class SnapshotStream : IObservable<TighteningSnapshot>
    {
        private readonly ScrewdriverToolModule _owner;

        public SnapshotStream(ScrewdriverToolModule owner) => _owner = owner;

        public IDisposable Subscribe(IObserver<TighteningSnapshot> observer)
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
        private readonly ScrewdriverToolModule _owner;
        private readonly IObserver<TighteningSnapshot> _observer;

        public Unsub(ScrewdriverToolModule owner, IObserver<TighteningSnapshot> observer)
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
