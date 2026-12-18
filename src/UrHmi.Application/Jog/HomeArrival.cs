using UrHmi.Domain;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Jog;

/// <summary>
/// Home confirm for Reset: live RTDE pose vs the Home target. Dashboard
/// <c>robotmode</c> is not used — RUNNING does not mean the arm is at Home.
/// </summary>
public static class HomeArrival
{
    public const double JointToleranceRad = 0.03;

    public const double TcpToleranceM = 0.010;

    public static bool Matches(RobotSnapshot snapshot, HomePose home)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(home);

        if (home.Joints is { } joints)
        {
            return snapshot.JointPositions.Freshness == Freshness.Live
                && snapshot.JointPositions.Value is { } live
                && JointsNear(live, joints);
        }

        if (home.Tcp is { } tcp)
        {
            return snapshot.TcpPosition.Freshness == Freshness.Live
                && snapshot.TcpPosition.Value is { } live
                && TcpNear(live, tcp);
        }

        return false;
    }

    private static bool JointsNear(JointPose live, JointPose home) =>
        AngleDelta(live.J1, home.J1) <= JointToleranceRad
        && AngleDelta(live.J2, home.J2) <= JointToleranceRad
        && AngleDelta(live.J3, home.J3) <= JointToleranceRad
        && AngleDelta(live.J4, home.J4) <= JointToleranceRad
        && AngleDelta(live.J5, home.J5) <= JointToleranceRad
        && AngleDelta(live.J6, home.J6) <= JointToleranceRad;

    private static bool TcpNear(TcpPose live, TcpPose home)
    {
        var dx = live.X - home.X;
        var dy = live.Y - home.Y;
        var dz = live.Z - home.Z;
        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) <= TcpToleranceM;
    }

    private static double AngleDelta(double a, double b)
    {
        var delta = Math.Abs(a - b) % (Math.PI * 2);
        if (delta > Math.PI)
        {
            delta = (Math.PI * 2) - delta;
        }

        return delta;
    }
}
