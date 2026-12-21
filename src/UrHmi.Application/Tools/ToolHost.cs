using UrHmi.Application.Authorization;
using UrHmi.Application.Jog;
using UrHmi.Application.Telemetry;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class ToolHost : IToolHost
{
    private readonly IPlcChannel _channel;
    private readonly IAuthorizationService _authorization;
    private readonly IRobotTelemetry _robot;
    private readonly IRobotJogService? _jog;
    private readonly IStationStartInterlock? _startInterlock;
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public ToolHost(
        IPlcTelemetry plc,
        IRobotTelemetry robot,
        IAlarmSink alarms,
        IPlcChannel channel,
        IAuthorizationService authorization,
        IRobotJogService? jog = null,
        IStationStartInterlock? startInterlock = null,
        HmiConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(plc);
        ArgumentNullException.ThrowIfNull(robot);
        ArgumentNullException.ThrowIfNull(alarms);
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(authorization);

        Plc = plc.Snapshots;
        Robot = robot.Snapshots;
        Alarms = alarms;
        _channel = channel;
        _authorization = authorization;
        _robot = robot;
        _jog = jog;
        _startInterlock = startInterlock;
        ScrewLimits = configuration?.Process.ScrewLimits ?? ScrewLimits.CreateDefault();
        SkipJems = configuration?.Process.SkipJems ?? false;
    }

    public IObservable<PlcSnapshot> Plc { get; }

    public IObservable<RobotSnapshot> Robot { get; }

    public IAlarmSink Alarms { get; }

    public IBarcodeTelemetry? Barcode { get; private set; }

    public ITighteningTelemetry? Tightening { get; private set; }

    public IScrewingMeasurements? Screwing { get; private set; }

    public ScrewLimits ScrewLimits { get; }

    public bool SkipJems { get; set; }

    public void AttachTelemetry(IBarcodeTelemetry barcode, ITighteningTelemetry tightening)
    {
        ArgumentNullException.ThrowIfNull(barcode);
        ArgumentNullException.ThrowIfNull(tightening);
        Barcode = barcode;
        Tightening = tightening;
    }

    public void AttachScrewing(IScrewingMeasurements measurements)
    {
        ArgumentNullException.ThrowIfNull(measurements);
        Screwing = measurements;
    }

    public async Task<WriteResult> WritePlcAsync(
        PlcWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_authorization.HasProcessChangePermission())
        {
            return new WriteResult(
                WriteOutcome.Rejected,
                request.CorrelationId,
                "Process changes require permission.");
        }

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await _channel.WriteAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    public async Task StopStationAsync(CancellationToken cancellationToken = default)
    {
        await WritePlcAsync(
                new PlcWriteRequest(
                    Guid.NewGuid().ToString("N"),
                    new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        [PlcLogicalKeys.ButtonStop] = true
                    }),
                cancellationToken)
            .ConfigureAwait(false);

        if (_jog is not null)
        {
            await _jog.StopProgramAsync(_robot.Current, cancellationToken).ConfigureAwait(false);
        }

        _startInterlock?.BlockAfterStop();
    }
}
