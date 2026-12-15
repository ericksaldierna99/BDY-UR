using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Domain;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.DataMan;

public sealed partial class DataManViewModel : ObservableObject, IDisposable
{
    private readonly IDataManClient _client;
    private readonly SynchronizationContext? _ui;
    private readonly IDisposable _subscription;
    private int _disposed;

    public DataManViewModel(
        IToolHost host,
        DataManConfiguration? configuration = null,
        IDataManClient? client = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ui = SynchronizationContext.Current;
        Configuration = configuration ?? DataManConfiguration.CreateDefault();
        _client = client ?? NullDataManClient.Instance;
        Apply(_client.Current);
        _subscription = _client.Subscribe(new ReadingObserver(this));
    }

    public DataManConfiguration Configuration { get; }

    public string Title => "Cognex DataMan";

    public string ToolModel => Configuration.ToolModel;

    public string HostText =>
        string.IsNullOrWhiteSpace(_client.Configuration.Host) ? "—" : _client.Configuration.Host;

    public string PortText => _client.Configuration.Port.ToString(CultureInfo.InvariantCulture);

    public string MapNotice =>
        $"DM80-D2A48A Telnet {_client.Configuration.EndpointDisplay}. Trigger writes ||>TRIGGER ON then CR LF and reads until LF or timeout. Core projects do not reference this assembly.";

    [ObservableProperty]
    private string _linkText = LinkState.Disconnected.ToString();

    [ObservableProperty]
    private string _linkErrorText = "—";

    [ObservableProperty]
    private string _acquiredData = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TriggerCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _commandStatus = "Press Trigger to acquire a code.";

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _subscription.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanTrigger))]
    private async Task TriggerAsync()
    {
        IsBusy = true;
        CommandStatus = "Triggering…";
        try
        {
            var payload = await _client.TriggerAsync().ConfigureAwait(false);
            Post(() =>
            {
                AcquiredData = payload;
                CommandStatus = "Read complete.";
            });
        }
        catch (Exception ex)
        {
            Post(() => CommandStatus = ex.Message);
        }
        finally
        {
            Post(() => IsBusy = false);
        }
    }

    private bool CanTrigger() => !IsBusy;

    private void Apply(DataManReading reading)
    {
        LinkText = reading.Channel.Link.ToString();
        LinkErrorText = string.IsNullOrWhiteSpace(reading.Channel.LastError)
            ? "—"
            : reading.Channel.LastError;
        if (reading.SerialNumber.Freshness != Freshness.Unavailable
            && !string.IsNullOrWhiteSpace(reading.SerialNumber.Value))
        {
            AcquiredData = reading.SerialNumber.Value;
        }
    }

    private void Post(Action action)
    {
        if (_ui is null)
        {
            action();
            return;
        }

        _ui.Post(_ => action(), null);
    }

    private sealed class ReadingObserver : IObserver<DataManReading>
    {
        private readonly DataManViewModel _owner;

        public ReadingObserver(DataManViewModel owner) => _owner = owner;

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(DataManReading value) => _owner.Post(() => _owner.Apply(value));
    }
}
