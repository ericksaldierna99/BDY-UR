using UrHmi.Application.Jog;
using UrHmi.Domain;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Tests;

public sealed class HomeArrivalTests
{
    [Fact]
    public void Live_joints_within_tolerance_match_home()
    {
        var home = new JointPose(0.1, -1.5, 1.5, -1.5, -1.5, 0);
        var live = new JointPose(0.11, -1.49, 1.51, -1.51, -1.49, 0.01);

        Assert.True(HomeArrival.Matches(Snapshot(joints: live), new HomePose(home, null)));
    }

    [Fact]
    public void Stale_or_missing_rtde_does_not_confirm_home()
    {
        var home = new JointPose(0.1, -1.5, 1.5, -1.5, -1.5, 0);

        Assert.False(HomeArrival.Matches(Snapshot(joints: home, jointFreshness: Freshness.Stale), new HomePose(home, null)));
        Assert.False(HomeArrival.Matches(Snapshot(), new HomePose(home, null)));
    }

    [Fact]
    public void Live_tcp_within_tolerance_matches_tcp_home()
    {
        var home = new TcpPose(0.4, -0.1, 0.25, 0, 3, 0);
        var live = new TcpPose(0.405, -0.102, 0.248, 1, 2, 3);

        Assert.True(HomeArrival.Matches(Snapshot(tcp: live), new HomePose(null, home)));
        Assert.False(HomeArrival.Matches(Snapshot(tcp: new TcpPose(0.6, -0.1, 0.25, 0, 3, 0)), new HomePose(null, home)));
    }

    private static RobotSnapshot Snapshot(
        TcpPose? tcp = null,
        JointPose? joints = null,
        Freshness jointFreshness = Freshness.Live)
    {
        var now = DateTimeOffset.UtcNow;
        return new RobotSnapshot(
            now,
            new ChannelHealth(ChannelIds.RobotDashboard, LinkState.Connected, now, TimeSpan.Zero, null),
            new ChannelHealth(ChannelIds.RobotRtde, LinkState.Connected, now, TimeSpan.Zero, null),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            TimedValue<string>.Unavailable(),
            tcp is null ? TimedValue<TcpPose>.Unavailable() : TimedValue<TcpPose>.Live(tcp, now),
            joints is null
                ? TimedValue<JointPose>.Unavailable()
                : new TimedValue<JointPose>(joints, now, jointFreshness),
            TimedValue<double>.Unavailable(),
            now,
            TimedValue<uint>.Unavailable());
    }
}
