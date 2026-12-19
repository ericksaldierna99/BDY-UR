using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManToolModuleTests
{
    [Fact]
    public void Module_identity_stays_in_the_plugin()
    {
        var module = new DataManToolModule(_ => NullDataManClient.Instance);

        Assert.Equal("dataman", module.Id);
        Assert.Equal("DataMan", module.DisplayName);
        Assert.Empty(module.RequiredPlcTags);
        Assert.IsAssignableFrom<IBarcodeTelemetry>(module);
        Assert.False(typeof(IToolViewFactory).IsAssignableFrom(typeof(DataManToolModule)));
    }

    [Fact]
    public void CreateViewModel_returns_the_plugin_view_model()
    {
        var module = new DataManToolModule(_ => NullDataManClient.Instance);

        using var vm = Assert.IsType<DataManViewModel>(module.CreateViewModel(new FakeHost()));

        Assert.Equal("Cognex DataMan", vm.Title);
        Assert.Equal("192.168.111.6", vm.HostText);
        Assert.Equal("23", vm.PortText);
        Assert.Equal("DM80-D2A48A", vm.ToolModel);
        Assert.Contains("TRIGGER ON", vm.MapNotice, StringComparison.Ordinal);
    }

    [Fact]
    public void Activate_exposes_barcode_without_opening_the_tool_view()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var module = new DataManToolModule(_ => new FeedDataManClient(feed));
        var barcode = Assert.IsAssignableFrom<IBarcodeTelemetry>(module);

        module.Activate();
        var now = DateTimeOffset.UtcNow;
        feed.Publish(new DataManReading(
            new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<string>.Live("UNIT-17", now)));

        Assert.Equal("UNIT-17", barcode.Current.SerialNumber.Value);
        Assert.Equal("192.168.111.6", barcode.Host);
        Assert.Equal(23, barcode.Port);
        Assert.Null(module.GetType().Assembly.GetType("UrHmi.Presentation.Dashboard.DashboardViewModel"));
    }

    [Fact]
    public async Task TriggerAsync_forwards_to_the_plugin_client()
    {
        var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
        var client = new FeedDataManClient(feed);
        var module = new DataManToolModule(_ => client);
        var barcode = Assert.IsAssignableFrom<IBarcodeTelemetry>(module);

        await barcode.TriggerAsync();

        Assert.Equal(1, client.TriggerCalls);
    }
}

internal sealed class FakeHost : IToolHost, IAlarmSink
{
    public IObservable<PlcSnapshot> Plc { get; } = new SnapshotFeed<PlcSnapshot>(PlcSnapshot.Empty(DateTimeOffset.UtcNow));

    public IObservable<RobotSnapshot> Robot { get; } = new SnapshotFeed<RobotSnapshot>(RobotSnapshot.Empty(DateTimeOffset.UtcNow));

    public IAlarmSink Alarms => this;

    public Task<WriteResult> WritePlcAsync(PlcWriteRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(new WriteResult(WriteOutcome.Rejected, request.CorrelationId, "unused"));

    void IAlarmSink.Raise(AlarmRecord alarm)
    {
    }

    void IAlarmSink.Clear(string alarmId, DateTimeOffset clearedUtc)
    {
    }
}

internal sealed class FeedDataManClient : IDataManClient
{
    private readonly SnapshotFeed<DataManReading> _feed;
    private DataManConfiguration _configuration = DataManConfiguration.CreateDefault();

    public FeedDataManClient(SnapshotFeed<DataManReading> feed) => _feed = feed;

    public DataManReading Current => _feed.Current;

    public DataManConfiguration Configuration => _configuration;

    public void Start()
    {
    }

    public int TriggerCalls { get; private set; }

    public bool ThrowOnTrigger { get; init; }

    public Task<string> TriggerAsync(CancellationToken cancellationToken = default)
    {
        TriggerCalls++;
        if (ThrowOnTrigger)
        {
            return Task.FromException<string>(new InvalidOperationException("scanner down"));
        }

        var value = _feed.Current.SerialNumber.Value ?? "TRIGGERED";
        return Task.FromResult(value);
    }

    public void ApplyEndpoint(string host, int port) =>
        _configuration = _configuration with { Host = host, Port = port };

    public IDisposable Subscribe(IObserver<DataManReading> observer) => _feed.Subscribe(observer);

    public void Dispose()
    {
    }
}

internal sealed class SnapshotFeed<T> : IObservable<T>
{
    private readonly List<IObserver<T>> _observers = [];

    public SnapshotFeed(T current) => Current = current;

    public T Current { get; private set; }

    public void Publish(T value)
    {
        Current = value;
        foreach (var observer in _observers.ToArray())
        {
            observer.OnNext(value);
        }
    }

    public IDisposable Subscribe(IObserver<T> observer)
    {
        _observers.Add(observer);
        observer.OnNext(Current);
        return new Unsub(this, observer);
    }

    private sealed class Unsub : IDisposable
    {
        private readonly SnapshotFeed<T> _owner;
        private readonly IObserver<T> _observer;

        public Unsub(SnapshotFeed<T> owner, IObserver<T> observer)
        {
            _owner = owner;
            _observer = observer;
        }

        public void Dispose() => _owner._observers.Remove(_observer);
    }
}
