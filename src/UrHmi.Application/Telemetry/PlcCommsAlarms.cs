using UrHmi.Domain.Alarms;
using UrHmi.Domain.Ports;

namespace UrHmi.Application.Telemetry;

internal static class PlcCommsAlarms
{
    public const string Link = "comms.plc.link";
    public const string Stale = "comms.plc.stale";
    public const string Category = "comunicación";

    public static void Set(IAlarmSink sink, string alarmId, string description, bool down, DateTimeOffset now)
    {
        if (down)
        {
            sink.Raise(new AlarmRecord(
                alarmId,
                now,
                null,
                AlarmOrigin.PlcCommunication,
                Category,
                description,
                IsActive: true,
                Duration: null));
        }
        else
        {
            sink.Clear(alarmId, now);
        }
    }
}
