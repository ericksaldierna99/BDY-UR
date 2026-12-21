using UrHmi.Domain.Plc;
using UrHmi.Domain.Ports;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Tools.Abstractions;

public interface IToolHost
{
    IObservable<PlcSnapshot> Plc { get; }

    IObservable<RobotSnapshot> Robot { get; }

    IAlarmSink Alarms { get; }

    /// <summary>
    /// Last DataMan serial from the barcode plugin, when one is loaded.
    /// Default is null so existing hosts and tests do not break.
    /// </summary>
    IBarcodeTelemetry? Barcode => null;

    /// <summary>
    /// Live Spin torque/angle/depth from the tightening plugin, when one is loaded.
    /// Default is null so existing hosts and tests do not break.
    /// </summary>
    ITighteningTelemetry? Tightening => null;

    /// <summary>
    /// Saved Screwing Database torque/angle, when that plugin is loaded.
    /// Default is null so existing hosts and tests do not break.
    /// </summary>
    IScrewingMeasurements? Screwing => null;

    /// <summary>Settings pass window used for Complete Wip limit strings.</summary>
    ScrewLimits ScrewLimits => ScrewLimits.CreateDefault();

    /// <summary>
    /// Settings Skip JEMS. When true, after a scan serial the station gate
    /// writes <c>HMI_UnitReady</c> and does not call Get info / Start /
    /// AutoAssemble / Complete. Default false. Existing hosts no-op the setter.
    /// </summary>
    bool SkipJems { get => false; set { } }

    Task<WriteResult> WritePlcAsync(PlcWriteRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Same sequence as the Dashboard Stop button: pulse <c>button.stop</c>
    /// then Dashboard Server <c>stop</c> on 29999. Default is a no-op so
    /// existing hosts and tests do not break.
    /// </summary>
    Task StopStationAsync(CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    /// <summary>
    /// Attaches barcode/tightening telemetry after the tool catalog is built.
    /// Default is a no-op so existing hosts do not break.
    /// </summary>
    void AttachTelemetry(IBarcodeTelemetry barcode, ITighteningTelemetry tightening)
    {
    }

    /// <summary>
    /// Attaches Screwing Database measurements after the tool catalog is built.
    /// Default is a no-op so existing hosts do not break.
    /// </summary>
    void AttachScrewing(IScrewingMeasurements measurements)
    {
    }
}
