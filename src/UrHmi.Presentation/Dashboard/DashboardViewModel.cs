using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Application.Alarms;
using UrHmi.Application.Jog;
using UrHmi.Application.Observables;
using UrHmi.Application.Telemetry;
using UrHmi.Application.Tools;
using UrHmi.Domain;
using UrHmi.Domain.Alarms;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Indicators;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Presentation.Shell;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.Dashboard;

/// <summary>
/// Dashboard workspace ViewModel. Public so WPF <c>x:Type</c> DataTemplates can resolve it.
/// </summary>
public sealed partial class DashboardViewModel : ObservableObject, IDisposable
{
    private static readonly AlarmQuery ActiveQuery = new(null, null, null, null, null, IsActive: true);

    private readonly IRobotTelemetry _robot;
    private readonly IPlcTelemetry _plc;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAlarmStore _alarms;
    private readonly IRobotJogService _jog;
    private readonly IUserPrompt _prompt;
    private readonly ITighteningTelemetry _tightening;
    private readonly IBarcodeTelemetry _barcode;
    private readonly IStationStartInterlock _startInterlock;
    private readonly ScrewLimits _limits;
    private readonly ScrewOverlayBoard _overlay = new();
    private readonly IDisposable _robotSubscription;
    private readonly IDisposable _plcSubscription;
    private readonly IDisposable _tighteningSubscription;
    private readonly IDisposable _barcodeSubscription;
    private CancellationTokenSource? _deleteHoldCts;
    private int _disposed;

    public DashboardViewModel(
        IRobotTelemetry robot,
        IPlcTelemetry plc,
        IAlarmStore alarms,
        IRobotJogService jog,
        IUserPrompt prompt,
        IUiDispatcher dispatcher,
        HmiConfiguration? configuration = null,
        ITighteningTelemetry? tightening = null,
        IBarcodeTelemetry? barcode = null,
        IStationStartInterlock? startInterlock = null)
    {
        _robot = robot;
        _plc = plc;
        _dispatcher = dispatcher;
        _alarms = alarms;
        _jog = jog;
        _prompt = prompt;
        _limits = (configuration ?? HmiConfiguration.CreateDefault()).Process.ScrewLimits;
        _tightening = tightening ?? NullTighteningTelemetry.Instance;
        _barcode = barcode ?? NullBarcodeTelemetry.Instance;
        _startInterlock = startInterlock ?? new StationStartInterlock();
        _startInterlock.Changed += OnStartInterlockChanged;

        RobotConnection = IndicatorViewModel.Unavailable("Robot Connection");
        RobotMode = IndicatorViewModel.Unavailable("Robot Mode");
        SafetyStatus = IndicatorViewModel.Unavailable("Safety Status");
        ActiveFault = IndicatorViewModel.Unavailable("Active Fault");
        PlcConnection = IndicatorViewModel.Unavailable("PLC Connection");
        ActiveAlarms = IndicatorViewModel.Unavailable("Active Alarms");
        TcpPosition = IndicatorViewModel.Unavailable("TCP Position");
        TcpSpeed = IndicatorViewModel.Unavailable("TCP Speed");
        JogSlots = Enumerable.Range(1, SavedJogPose.SlotCount).Select(slot => new JogSlotItem(slot)).ToArray();
        Indicators =
        [
            RobotConnection,
            RobotMode,
            SafetyStatus,
            ActiveFault,
            PlcConnection,
            ActiveAlarms
        ];

        StationStatusText = "—";
        StationStatusCaption = "sin dato";
        ScrewTitleText = "Screw #—";
        SerialNumberText = "—";
        TorqueText = "—";
        AngleText = "—";
        DepthText = "—";
        Screws = Enumerable.Range(1, ScrewOverlayLayout.Count)
            .Select(number =>
            {
                var (left, top) = ScrewOverlayLayout.TopLeft(number);
                return new ScrewOverlayItem(number, left, top);
            })
            .ToArray();
        UphText = "—";
        CurrentCycleTimeText = "—";
        PreviousCycleTimeText = "—";

        ActiveAlarms.Command = OpenActiveAlarmsCommand;
        RobotConnection.Command = OpenRobotJogCommand;

        _jog.ReloadAsync().GetAwaiter().GetResult();
        RefreshJogCaptions();
        Apply(robot.Current, plc.Current, alarms.CountActiveAsync().GetAwaiter().GetResult());
        _robotSubscription = robot.Snapshots.Subscribe(new DelegateObserver<RobotSnapshot>(snapshot =>
            OnUi(() => Apply(snapshot, _plc.Current, _alarms.CountActiveAsync().GetAwaiter().GetResult()))));
        _plcSubscription = plc.Snapshots.Subscribe(new DelegateObserver<PlcSnapshot>(snapshot =>
            OnUi(() => Apply(_robot.Current, snapshot, _alarms.CountActiveAsync().GetAwaiter().GetResult()))));
        _tighteningSubscription = _tightening.Snapshots.Subscribe(new DelegateObserver<TighteningSnapshot>(_ =>
            OnUi(() => Apply(_robot.Current, _plc.Current, _alarms.CountActiveAsync().GetAwaiter().GetResult()))));
        _barcodeSubscription = _barcode.Snapshots.Subscribe(new DelegateObserver<BarcodeSnapshot>(_ =>
            OnUi(() => Apply(_robot.Current, _plc.Current, _alarms.CountActiveAsync().GetAwaiter().GetResult()))));
    }

    public IndicatorViewModel RobotConnection { get; }

    public IndicatorViewModel RobotMode { get; }

    public IndicatorViewModel SafetyStatus { get; }

    public IndicatorViewModel ActiveFault { get; }

    public IndicatorViewModel PlcConnection { get; }

    public IndicatorViewModel ActiveAlarms { get; }

    public IndicatorViewModel TcpPosition { get; }

    public IndicatorViewModel TcpSpeed { get; }

    public IReadOnlyList<IndicatorViewModel> Indicators { get; }

    public IReadOnlyList<JogSlotItem> JogSlots { get; }

    public IReadOnlyList<ScrewOverlayItem> Screws { get; }

    public string UphText { get; }

    public string CurrentCycleTimeText { get; }

    public string PreviousCycleTimeText { get; }

    public string ActiveAlarmsEmptyMessage => "No active alarms.";

    public ObservableCollection<ActiveAlarmRow> ActiveAlarmItems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActiveAlarms))]
    private bool _isActiveAlarmsDialogOpen;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenRobotJogCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenSavePositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCurrentPositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(GoToSavedPositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(InitializeRobotCommand))]
    [NotifyCanExecuteChangedFor(nameof(EnableFreedriveCommand))]
    [NotifyCanExecuteChangedFor(nameof(BeginDeleteHoldCommand))]
    private bool _isRobotConnected;

    [ObservableProperty]
    private bool _isRobotJogOpen;

    [ObservableProperty]
    private bool _isSavePositionOpen;

    [ObservableProperty]
    private int _selectedJogSlot = 1;

    [ObservableProperty]
    private string _selectedJogTitle = "Position 1";

    [ObservableProperty]
    private string _storedCoordinatesText = "No coordinates saved.";

    [ObservableProperty]
    private string _jogStatusText = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCurrentPositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(GoToSavedPositionCommand))]
    [NotifyCanExecuteChangedFor(nameof(InitializeRobotCommand))]
    [NotifyCanExecuteChangedFor(nameof(EnableFreedriveCommand))]
    [NotifyCanExecuteChangedFor(nameof(BeginDeleteHoldCommand))]
    private bool _isJogBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BeginDeleteHoldCommand))]
    private bool _hasSelectedSavedPose;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BeginDeleteHoldCommand))]
    private bool _isDeleteHolding;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FreedriveButtonText))]
    private bool _isFreedriveActive;

    [ObservableProperty]
    private double _deleteHoldProgress;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartStationCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopStationCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetStationCommand))]
    private bool _isStationRunning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartStationCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopStationCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetStationCommand))]
    private bool _isStationCommandBusy;

    [ObservableProperty]
    private string _stationStatusText = "—";

    [ObservableProperty]
    private string _stationStatusCaption = "sin dato";

    [ObservableProperty]
    private string _screwTitleText = "Screw #—";

    [ObservableProperty]
    private string _serialNumberText = "—";

    [ObservableProperty]
    private string _torqueText = "—";

    [ObservableProperty]
    private string _angleText = "—";

    [ObservableProperty]
    private string _depthText = "—";

    /// <summary>GPbo[2] via RTDE output_bit_registers0_to_31 bit 2. Grey when 0 or RTDE unavailable.</summary>
    [ObservableProperty]
    private bool _screwSuccessActive;

    /// <summary>GPbo[3] via RTDE output_bit_registers0_to_31 bit 3. Grey when 0 or RTDE unavailable.</summary>
    [ObservableProperty]
    private bool _screwFailedActive;

    public string ScrewSuccessText => "Screw Success";

    public string ScrewFailedText => "Screw failed";

    public string FreedriveButtonText => IsFreedriveActive ? "Disable freedrive" : "Enable freedrive";

    public TimeSpan DeleteHoldDuration { get; set; } = TimeSpan.FromSeconds(4);

    public bool HasNoActiveAlarms => ActiveAlarmItems.Count == 0;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CancelDeleteHold();
        _jog.StopFreedrive();
        _startInterlock.Changed -= OnStartInterlockChanged;
        _robotSubscription.Dispose();
        _plcSubscription.Dispose();
        _tighteningSubscription.Dispose();
        _barcodeSubscription.Dispose();
    }

    [RelayCommand]
    private void OpenActiveAlarms()
    {
        RefreshActiveAlarms();
        IsActiveAlarmsDialogOpen = true;
    }

    [RelayCommand]
    private void CloseActiveAlarms()
    {
        IsActiveAlarmsDialogOpen = false;
    }

    [RelayCommand(CanExecute = nameof(IsRobotConnected))]
    private void OpenRobotJog()
    {
        if (!IsRobotConnected)
        {
            return;
        }

        _jog.ReloadAsync().GetAwaiter().GetResult();
        RefreshJogCaptions();
        JogStatusText = string.Empty;
        IsRobotJogOpen = true;
    }

    [RelayCommand]
    private void CloseRobotJog()
    {
        CancelDeleteHold();
        IsSavePositionOpen = false;
        IsFreedriveActive = false;
        IsRobotJogOpen = false;
        _ = _jog.EndFreedriveAsync(_robot.Current);
    }

    [RelayCommand(CanExecute = nameof(IsRobotConnected))]
    private void OpenSavePosition(int slot)
    {
        if (!IsRobotConnected || slot is < 1 or > SavedJogPose.SlotCount)
        {
            return;
        }

        CancelDeleteHold();
        SelectedJogSlot = slot;
        SelectedJogTitle = $"Save position — Position {slot}";
        StoredCoordinatesText = UrScriptCommands.FormatStored(_jog.Slots[slot - 1]);
        JogStatusText = string.Empty;
        IsSavePositionOpen = true;
    }

    [RelayCommand]
    private void CloseSavePosition()
    {
        CancelDeleteHold();
        IsSavePositionOpen = false;
    }

    [RelayCommand]
    private void CloseTopDialog()
    {
        if (IsSavePositionOpen)
        {
            CancelDeleteHold();
            IsSavePositionOpen = false;
            return;
        }

        if (IsRobotJogOpen)
        {
            CloseRobotJog();
            return;
        }

        if (IsActiveAlarmsDialogOpen)
        {
            IsActiveAlarmsDialogOpen = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRunJogAction))]
    private async Task SaveCurrentPositionAsync()
    {
        var slot = SelectedJogSlot;
        var existing = _jog.Slots[slot - 1];
        if (existing.HasPose
            && !_prompt.Confirm("Save position", $"Replace saved Position {slot} with the current TCP and joints?"))
        {
            return;
        }

        await RunJogAsync(() => _jog.SaveCurrentAsync(slot, _robot.Current)).ConfigureAwait(false);
        await _dispatcher.InvokeAsync(() =>
        {
            StoredCoordinatesText = UrScriptCommands.FormatStored(_jog.Slots[slot - 1]);
            RefreshJogCaptions();
        }).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanRunJogAction))]
    private async Task GoToSavedPositionAsync()
    {
        var slot = SelectedJogSlot;
        if (!_jog.Slots[slot - 1].HasPose)
        {
            _prompt.Inform("Go to saved pose", $"Position {slot} has no saved coordinates.");
            return;
        }

        if (!_prompt.Confirm("Go to saved pose", $"Move the robot to Position {slot}?"))
        {
            return;
        }

        await RunJogAsync(() => _jog.GoToAsync(slot, _robot.Current)).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanRunJogAction))]
    private async Task InitializeRobotAsync()
    {
        if (!_prompt.Confirm(
                "Initialize robot",
                "Power on, wait until booting completes, release the brakes, and wait until the robot is active in normal mode?"))
        {
            return;
        }

        await RunJogAsync(() => _jog.InitializeAsync(
            _robot.Current,
            status => _dispatcher.Post(() => JogStatusText = status))).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanRunJogAction))]
    private async Task EnableFreedriveAsync()
    {
        if (IsFreedriveActive)
        {
            if (!_prompt.Confirm("Disable freedrive", "Exit freedrive_mode?"))
            {
                return;
            }

            await RunJogAsync(() => _jog.EndFreedriveAsync(_robot.Current)).ConfigureAwait(false);
        }
        else
        {
            if (!_prompt.Confirm(
                    "Enable freedrive",
                    "Enter freedrive_mode? The robot must be Remote and powered on with brakes released. It can then be moved by hand."))
            {
                return;
            }

            await RunJogAsync(() => _jog.EnableFreedriveAsync(_robot.Current)).ConfigureAwait(false);
        }

        await _dispatcher.InvokeAsync(() => IsFreedriveActive = _jog.IsFreedriveActive).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanBeginDeleteHold))]
    private async Task BeginDeleteHoldAsync()
    {
        if (!CanBeginDeleteHold())
        {
            return;
        }

        CancelDeleteHoldToken();
        var cts = new CancellationTokenSource();
        _deleteHoldCts = cts;
        await _dispatcher.InvokeAsync(() =>
        {
            IsDeleteHolding = true;
            DeleteHoldProgress = 0;
        }).ConfigureAwait(false);

        var started = Environment.TickCount64;
        var durationMs = Math.Max(1, DeleteHoldDuration.TotalMilliseconds);
        try
        {
            while (!cts.IsCancellationRequested)
            {
                var elapsed = Environment.TickCount64 - started;
                if (elapsed >= durationMs)
                {
                    break;
                }

                var progress = elapsed / durationMs;
                await _dispatcher.InvokeAsync(() => DeleteHoldProgress = progress).ConfigureAwait(false);
                var remaining = (int)Math.Min(50, durationMs - elapsed);
                await Task.Delay(Math.Max(1, remaining), cts.Token).ConfigureAwait(false);
            }

            cts.Token.ThrowIfCancellationRequested();
            var slot = SelectedJogSlot;
            await RunJogAsync(() => _jog.DeleteAsync(slot)).ConfigureAwait(false);
            await _dispatcher.InvokeAsync(() =>
            {
                StoredCoordinatesText = UrScriptCommands.FormatStored(_jog.Slots[slot - 1]);
                RefreshJogCaptions();
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (ReferenceEquals(_deleteHoldCts, cts))
            {
                _deleteHoldCts = null;
            }

            cts.Dispose();
            await _dispatcher.InvokeAsync(() =>
            {
                IsDeleteHolding = false;
                DeleteHoldProgress = 0;
            }).ConfigureAwait(false);
        }
    }

    [RelayCommand]
    private void CancelDeleteHold()
    {
        CancelDeleteHoldToken();
        IsDeleteHolding = false;
        DeleteHoldProgress = 0;
    }

    [RelayCommand(CanExecute = nameof(CanStartStation))]
    private Task StartStationAsync() =>
        RunStationCommandAsync(PlcLogicalKeys.ButtonStart, "Start");

    [RelayCommand(CanExecute = nameof(CanStopStation))]
    private Task StopStationAsync() =>
        RunStationCommandAsync(PlcLogicalKeys.ButtonStop, "Stop", stopRobot: true);

    internal TimeSpan ResetHoldAfterPlc { get; set; } = TimeSpan.FromSeconds(4);

    [RelayCommand(CanExecute = nameof(CanResetStation))]
    private async Task ResetStationAsync()
    {
        await _dispatcher.InvokeAsync(() => IsStationCommandBusy = true).ConfigureAwait(false);
        try
        {
            await StopUrProgramAsync().ConfigureAwait(false);
            var atHome = await InitializeSetZAndHomeAsync().ConfigureAwait(false);
            if (!atHome)
            {
                return;
            }

            await PulseStationAsync(PlcLogicalKeys.ButtonReset, "Reset").ConfigureAwait(false);
            if (ResetHoldAfterPlc > TimeSpan.Zero)
            {
                await Task.Delay(ResetHoldAfterPlc).ConfigureAwait(false);
            }

            _startInterlock.ReleaseAfterReset();
        }
        finally
        {
            await _dispatcher.InvokeAsync(() => IsStationCommandBusy = false).ConfigureAwait(false);
        }
    }

    private bool CanStartStation() =>
        !IsStationRunning && !IsStationCommandBusy && !_startInterlock.IsStartBlocked;

    private bool CanStopStation() => IsStationRunning && !IsStationCommandBusy;

    private bool CanResetStation() => !IsStationCommandBusy;

    private async Task RunStationCommandAsync(
        string logicalKey,
        string title,
        bool stopRobot = false)
    {
        await _dispatcher.InvokeAsync(() => IsStationCommandBusy = true).ConfigureAwait(false);
        try
        {
            await PulseStationAsync(logicalKey, title).ConfigureAwait(false);
            if (stopRobot)
            {
                await StopUrProgramAsync().ConfigureAwait(false);
                _startInterlock.BlockAfterStop();
            }
        }
        finally
        {
            await _dispatcher.InvokeAsync(() => IsStationCommandBusy = false).ConfigureAwait(false);
        }
    }

    private async Task PulseStationAsync(string logicalKey, string title)
    {
        try
        {
            var result = await _plc.WriteAsync(
                new PlcWriteRequest(
                    Guid.NewGuid().ToString("N"),
                    new Dictionary<string, object?>(StringComparer.Ordinal) { [logicalKey] = true }))
                .ConfigureAwait(false);
            if (result.Outcome != WriteOutcome.Accepted)
            {
                var message = string.IsNullOrWhiteSpace(result.Message)
                    ? $"{title} was not accepted by the PLC."
                    : result.Message;
                await _dispatcher.InvokeAsync(() => PlcConnection.ApplyLastError(message)).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            await _dispatcher.InvokeAsync(() => PlcConnection.ApplyLastError(ex.Message)).ConfigureAwait(false);
        }
    }

    private async Task StopUrProgramAsync()
    {
        var result = await _jog.StopProgramAsync(_robot.Current).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            await _dispatcher.InvokeAsync(() => RobotConnection.ApplyLastError(result.Message)).ConfigureAwait(false);
        }
    }

    private async Task<bool> InitializeSetZAndHomeAsync()
    {
        var snapshot = _robot.Current;
        var init = await _jog.InitializeAsync(snapshot).ConfigureAwait(false);
        if (!init.Succeeded)
        {
            await _dispatcher.InvokeAsync(() => RobotConnection.ApplyLastError(init.Message)).ConfigureAwait(false);
        }

        var home = await _jog.SetBaseZThenGoHomeAsync(snapshot, () => _robot.Current).ConfigureAwait(false);
        if (!home.Succeeded)
        {
            await _dispatcher.InvokeAsync(() => RobotConnection.ApplyLastError(home.Message)).ConfigureAwait(false);
            return false;
        }

        return true;
    }

    private bool CanRunJogAction() => IsRobotConnected && !IsJogBusy;

    private bool CanBeginDeleteHold() =>
        IsRobotConnected && !IsJogBusy && HasSelectedSavedPose && !IsDeleteHolding;

    private async Task RunJogAsync(Func<Task<JogResult>> action)
    {
        await _dispatcher.InvokeAsync(() => IsJogBusy = true).ConfigureAwait(false);
        try
        {
            var result = await action().ConfigureAwait(false);
            await _dispatcher.InvokeAsync(() =>
            {
                JogStatusText = result.Message;
                if (!result.Succeeded)
                {
                    _prompt.Inform("Robot JOG", result.Message);
                }
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await _dispatcher.InvokeAsync(() =>
            {
                JogStatusText = ex.Message;
                _prompt.Inform("Robot JOG", ex.Message);
            }).ConfigureAwait(false);
        }
        finally
        {
            await _dispatcher.InvokeAsync(() => IsJogBusy = false).ConfigureAwait(false);
        }
    }

    private void Apply(RobotSnapshot robot, PlcSnapshot plc, int activeAlarms)
    {
        var connection = RobotDashboardProjection.ProjectConnection(robot.Dashboard, robot.Rtde);
        RobotConnection.Apply(connection.Text, connection.Kind, Freshness.Live);
        IsRobotConnected = RobotJogService.IsLinked(robot);
        if (!IsRobotConnected && (IsRobotJogOpen || IsSavePositionOpen))
        {
            CancelDeleteHold();
            _jog.StopFreedrive();
            IsFreedriveActive = false;
            IsSavePositionOpen = false;
            IsRobotJogOpen = false;
            JogStatusText = "Robot is disconnected.";
        }

        RobotMode.Apply(
            RobotDashboardProjection.FormatTimed(robot.RobotMode.Value, robot.RobotMode.Freshness),
            robot.RobotMode.Freshness == Freshness.Unavailable
                ? IndicatorKind.Normal
                : RobotDashboardProjection.KindForRobotMode(robot.RobotMode.Value),
            robot.RobotMode.Freshness);

        SafetyStatus.Apply(
            RobotDashboardProjection.FormatTimed(robot.SafetyStatus.Value, robot.SafetyStatus.Freshness),
            robot.SafetyStatus.Freshness == Freshness.Unavailable
                ? IndicatorKind.Normal
                : RobotDashboardProjection.KindForSafety(robot.SafetyStatus.Value),
            robot.SafetyStatus.Freshness);

        ActiveFault.Apply(
            RobotDashboardProjection.FormatTimed(robot.ActiveFault.Value, robot.ActiveFault.Freshness),
            robot.ActiveFault.Freshness == Freshness.Unavailable
                ? IndicatorKind.Normal
                : RobotDashboardProjection.KindForActiveFault(robot.ActiveFault.Value),
            robot.ActiveFault.Freshness);

        PlcConnection.ApplyFromConnection(plc.Channel);
        ApplyStationStatus(plc);
        ApplyScrewOverlay(robot, plc, _tightening.Current);
        ApplySerialNumber(_barcode.Current);
        IsStationRunning = IsProcessRunning(plc);
        var alarmKind = activeAlarms > 0 ? IndicatorKind.Warning : IndicatorKind.Normal;
        ActiveAlarms.Apply(activeAlarms.ToString(), alarmKind, Freshness.Live);
        TcpPosition.Apply(
            RobotDashboardProjection.FormatTcpPosition(robot.TcpPosition),
            IndicatorKind.Normal,
            robot.TcpPosition.Freshness);
        TcpSpeed.Apply(
            RobotDashboardProjection.FormatTcpSpeed(robot.TcpSpeed),
            IndicatorKind.Normal,
            robot.TcpSpeed.Freshness);

        if (IsActiveAlarmsDialogOpen)
        {
            RefreshActiveAlarms();
        }
    }

    private void RefreshActiveAlarms()
    {
        var records = _alarms.QueryAsync(ActiveQuery).GetAwaiter().GetResult();
        var rows = ActiveAlarmList.Project(records);
        ActiveAlarmItems.Clear();
        foreach (var row in rows)
        {
            ActiveAlarmItems.Add(row);
        }

        OnPropertyChanged(nameof(HasNoActiveAlarms));
    }

    private void RefreshJogCaptions()
    {
        foreach (var item in JogSlots)
        {
            var pose = _jog.Slots[item.Slot - 1];
            item.Caption = pose.HasPose ? "saved" : "empty";
            item.IsSaved = pose.HasPose;
        }

        HasSelectedSavedPose = SelectedJogSlot is >= 1 and <= SavedJogPose.SlotCount
            && _jog.Slots[SelectedJogSlot - 1].HasPose;
    }

    partial void OnSelectedJogSlotChanged(int value) => RefreshJogCaptions();

    private void CancelDeleteHoldToken() => _deleteHoldCts?.Cancel();

    private void ApplyStationStatus(PlcSnapshot plc)
    {
        if (plc.Tags.Value is not null
            && plc.Tags.Value.TryGetValue(PlcLogicalKeys.ProcessTracker, out var tracker)
            && tracker.Value is not null
            && tracker.Freshness != Freshness.Unavailable)
        {
            StationStatusText = StationTracker.Format(tracker.Value);
            StationStatusCaption = IndicatorViewModel.CaptionFor(tracker.Freshness);
            return;
        }

        StationStatusText = "—";
        StationStatusCaption = IndicatorViewModel.CaptionFor(Freshness.Unavailable);
    }

    private void ApplyScrewOverlay(RobotSnapshot robot, PlcSnapshot plc, TighteningSnapshot tightening)
    {
        var bolt = ReadBolt(plc);
        ScrewTitleText = bolt is >= 0 ? $"Screw #{bolt}" : "Screw #—";
        TorqueText = FormatMetric(tightening.TorqueNm, "0.00");
        AngleText = FormatMetric(tightening.AngleDeg, "0.0");
        DepthText = FormatMetric(tightening.DepthMm, "0.00");
        ScrewSuccessActive = ScrewOverlayGpbo.SuccessActive(robot.OutputBitRegisters0To31);
        ScrewFailedActive = ScrewOverlayGpbo.FailedActive(robot.OutputBitRegisters0To31);
        _overlay.Apply(bolt ?? 0, tightening, _limits);
        for (var i = 0; i < Screws.Count; i++)
        {
            Screws[i].Kind = _overlay.Kinds[i];
        }
    }

    private void ApplySerialNumber(BarcodeSnapshot barcode)
    {
        if (barcode.SerialNumber.Freshness == Freshness.Unavailable
            || string.IsNullOrWhiteSpace(barcode.SerialNumber.Value))
        {
            SerialNumberText = "—";
            return;
        }

        SerialNumberText = barcode.SerialNumber.Value;
    }

    private static int? ReadBolt(PlcSnapshot plc)
    {
        if (plc.Tags.Value is null
            || !plc.Tags.Value.TryGetValue(PlcLogicalKeys.ProcessBolt, out var tag)
            || tag.Value is null
            || tag.Freshness == Freshness.Unavailable)
        {
            return null;
        }

        return Convert.ToInt32(tag.Value, CultureInfo.InvariantCulture);
    }

    private static string FormatMetric(TimedValue<double> value, string format)
    {
        if (value.Freshness == Freshness.Unavailable || value.LastValidUtc is null)
        {
            return "—";
        }

        return value.Value.ToString(format, CultureInfo.InvariantCulture);
    }

    private static bool IsProcessRunning(PlcSnapshot plc)
    {
        if (plc.Tags.Value is null
            || !plc.Tags.Value.TryGetValue(PlcLogicalKeys.ProcessRunning, out var tag)
            || tag.Value is null)
        {
            return false;
        }

        return tag.Value is bool flag ? flag : Convert.ToBoolean(tag.Value);
    }

    private void OnStartInterlockChanged(object? sender, EventArgs e) =>
        OnUi(() => StartStationCommand.NotifyCanExecuteChanged());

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
