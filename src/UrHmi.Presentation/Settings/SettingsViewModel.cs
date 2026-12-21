using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Application.Observables;
using UrHmi.Application.Telemetry;
using UrHmi.Application.Tools;
using UrHmi.Domain;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Shell;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Settings;

public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly IRobotChannelControl _robotControl;
    private readonly IUiDispatcher _dispatcher;
    private readonly IBarcodeTelemetry _barcode;
    private readonly IToolHost? _host;
    private readonly IConfigStore? _configStore;
    private readonly IDisposable _robotSubscription;
    private int _disposed;
    private bool _endpointReady;

    public SettingsViewModel(
        HmiConfiguration configuration,
        IRobotTelemetry robot,
        IRobotChannelControl robotControl,
        IUiDispatcher dispatcher,
        IBarcodeTelemetry? barcode = null,
        IToolHost? host = null,
        IConfigStore? configStore = null)
    {
        Configuration = configuration;
        _robotControl = robotControl;
        _dispatcher = dispatcher;
        _barcode = barcode ?? NullBarcodeTelemetry.Instance;
        _host = host;
        _configStore = configStore;
        SafeModeMessage = configuration.SafeMode
            ? "Started in safe mode: configuration was missing, invalid, or contained sensitive keys."
            : null;
        ApplySnapshot(robot.Current);
        ProbeSummary = configuration.SafeMode || string.IsNullOrWhiteSpace(configuration.Robot.Ip)
            ? "robot.ip is not set; Test connection will not open sockets."
            : "Use Test connection to sample Dashboard Server and RTDE, or Reconnect to restart both channels.";
        DataManModelText = _barcode.Model;
        DataManHostText = _barcode.Host;
        DataManTcpPortText = _barcode.Port.ToString(CultureInfo.InvariantCulture);
        SkipJems = host?.SkipJems ?? configuration.Process.SkipJems;
        _endpointReady = true;
        _robotSubscription = robot.Snapshots.Subscribe(new DelegateObserver<RobotSnapshot>(snapshot =>
            OnUi(() => ApplySnapshot(snapshot))));
    }

    public string Title => "Settings";

    public HmiConfiguration Configuration { get; }

    public string? SafeModeMessage { get; }

    public string RobotIp => string.IsNullOrWhiteSpace(Configuration.Robot.Ip)
        ? "(not set)"
        : Configuration.Robot.Ip;

    public int DashboardPort => Configuration.Robot.Dashboard.Port;

    public int RtdePort => Configuration.Robot.Rtde.Port;

    public string PlcIp => string.IsNullOrWhiteSpace(Configuration.Plc.Ip)
        ? "(not set)"
        : Configuration.Plc.Ip;

    public string PlcTransport => Configuration.Plc.Transport;

    public string DataManModelText { get; }

    public string TorqueMinText => FormatLimit(Limits.TorqueNmMin, "0.00");

    public string TorqueMaxText => FormatLimit(Limits.TorqueNmMax, "0.00");

    public string AngleMinText => FormatLimit(Limits.AngleDegMin, "0.0");

    public string AngleMaxText => FormatLimit(Limits.AngleDegMax, "0.0");

    public string DepthMinText => FormatLimit(Limits.DepthMmMin, "0.00");

    public string DepthMaxText => FormatLimit(Limits.DepthMmMax, "0.00");

    private ScrewLimits Limits => Configuration.Process.ScrewLimits;

    public string Notice =>
        "Connection diagnostics are available. Applying IP/interval edits, permissions, and secret storage are not in this phase. Secrets are not stored in JSON.";

    [ObservableProperty]
    private string _dashboardLinkText = LinkState.Disconnected.ToString();

    [ObservableProperty]
    private string _dashboardAgeText = "—";

    [ObservableProperty]
    private string _dashboardErrorText = "—";

    [ObservableProperty]
    private string _rtdeLinkText = LinkState.Disconnected.ToString();

    [ObservableProperty]
    private string _rtdeAgeText = "—";

    [ObservableProperty]
    private string _rtdeErrorText = "—";

    [ObservableProperty]
    private string _polyscopeVersionText = "—";

    [ObservableProperty]
    private string _rtdeKeysText = "—";

    [ObservableProperty]
    private string _probeSummary = string.Empty;

    [ObservableProperty]
    private string _dataManHostText = string.Empty;

    [ObservableProperty]
    private string _dataManTcpPortText = "23";

    [ObservableProperty]
    private string? _dataManEndpointError;

    [ObservableProperty]
    private bool _skipJems;

    [ObservableProperty]
    private string? _skipJemsError;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestConnectionCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReconnectCommand))]
    private bool _isBusy;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _robotSubscription.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanRunDiagnostics))]
    private async Task TestConnectionAsync()
    {
        await RunDiagnosticsAsync(() => _robotControl.ProbeAsync()).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanRunDiagnostics))]
    private async Task ReconnectAsync()
    {
        await RunDiagnosticsAsync(() => _robotControl.ReconnectAsync()).ConfigureAwait(false);
    }

    private bool CanRunDiagnostics() => !IsBusy;

    private async Task RunDiagnosticsAsync(Func<Task> action)
    {
        await _dispatcher.InvokeAsync(() => IsBusy = true).ConfigureAwait(false);
        try
        {
            await action().ConfigureAwait(false);
            var probe = await _robotControl.ProbeAsync().ConfigureAwait(false);
            await _dispatcher.InvokeAsync(() => ApplyProbe(probe)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _dispatcher.InvokeAsync(() => ProbeSummary = ex.Message).ConfigureAwait(false);
        }
        finally
        {
            await _dispatcher.InvokeAsync(() => IsBusy = false).ConfigureAwait(false);
        }
    }

    private void ApplySnapshot(RobotSnapshot snapshot)
    {
        DashboardLinkText = snapshot.Dashboard.Link.ToString();
        DashboardAgeText = RobotDashboardProjection.FormatAge(snapshot.Dashboard.Age);
        DashboardErrorText = string.IsNullOrWhiteSpace(snapshot.Dashboard.LastError)
            ? "—"
            : snapshot.Dashboard.LastError;
        RtdeLinkText = snapshot.Rtde.Link.ToString();
        RtdeAgeText = RobotDashboardProjection.FormatAge(snapshot.Rtde.Age);
        RtdeErrorText = string.IsNullOrWhiteSpace(snapshot.Rtde.LastError)
            ? "—"
            : snapshot.Rtde.LastError;
        PolyscopeVersionText = string.IsNullOrWhiteSpace(_robotControl.PolyscopeVersion)
            ? "—"
            : _robotControl.PolyscopeVersion;
    }

    private void ApplyProbe(RobotChannelProbe probe)
    {
        DashboardLinkText = probe.Dashboard.Link.ToString();
        DashboardAgeText = RobotDashboardProjection.FormatAge(probe.Dashboard.Age);
        DashboardErrorText = string.IsNullOrWhiteSpace(probe.Dashboard.LastError) ? "—" : probe.Dashboard.LastError;
        RtdeLinkText = probe.Rtde.Link.ToString();
        RtdeAgeText = RobotDashboardProjection.FormatAge(probe.Rtde.Age);
        RtdeErrorText = string.IsNullOrWhiteSpace(probe.Rtde.LastError) ? "—" : probe.Rtde.LastError;
        PolyscopeVersionText = string.IsNullOrWhiteSpace(probe.PolyscopeVersion) ? "—" : probe.PolyscopeVersion;
        RtdeKeysText = probe.RtdeNegotiatedKeys.Count == 0 && probe.RtdeRejectedKeys.Count == 0
            ? "—"
            : $"ok: {string.Join(", ", probe.RtdeNegotiatedKeys)}; unavailable: {string.Join(", ", probe.RtdeRejectedKeys)}";
        ProbeSummary = probe.Summary;
    }

    partial void OnSkipJemsChanged(bool value)
    {
        if (!_endpointReady)
        {
            return;
        }

        if (_host is not null)
        {
            _host.SkipJems = value;
        }

        _ = PersistSkipJemsAsync(value);
    }

    private async Task PersistSkipJemsAsync(bool skip)
    {
        if (_configStore is null)
        {
            return;
        }

        try
        {
            var current = await _configStore.LoadAsync().ConfigureAwait(false);
            if (current.Process.SkipJems == skip)
            {
                await _dispatcher.InvokeAsync(() => SkipJemsError = null).ConfigureAwait(false);
                return;
            }

            await _configStore
                .SaveAsync(current with { Process = current.Process with { SkipJems = skip } })
                .ConfigureAwait(false);
            await _dispatcher.InvokeAsync(() => SkipJemsError = null).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _dispatcher.InvokeAsync(() => SkipJemsError = ex.Message).ConfigureAwait(false);
        }
    }

    partial void OnDataManHostTextChanged(string value) => TryApplyEndpoint();

    partial void OnDataManTcpPortTextChanged(string value) => TryApplyEndpoint();

    private void TryApplyEndpoint()
    {
        if (!_endpointReady)
        {
            return;
        }

        if (!int.TryParse(DataManTcpPortText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port)
            || port is < 1 or > 65535)
        {
            port = 23;
            if (!string.Equals(DataManTcpPortText, "23", StringComparison.Ordinal))
            {
                DataManTcpPortText = "23";
                return;
            }
        }

        try
        {
            _barcode.ApplyEndpoint(DataManHostText, port);
            DataManEndpointError = null;
        }
        catch (Exception ex)
        {
            DataManEndpointError = ex.Message;
        }
    }

    private static string FormatLimit(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);

    private void OnUi(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
            return;
        }

        _dispatcher.Post(action);
    }
}
