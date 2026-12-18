using UrHmi.Application.Telemetry;
using UrHmi.Domain;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Tests;

public sealed class RobotSnapshotAggregatorTests
{
    private static readonly TimeSpan DashboardStale = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RtdeStale = TimeSpan.FromMilliseconds(200);

    [Fact]
    public void Disconnect_keeps_last_process_values_and_marks_them_stale()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.Parse("2026-10-29T12:00:00Z");
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.RobotMode, DefaultRtdeOutputs.ActualTcpPose, DefaultRtdeOutputs.RuntimeState]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.RobotMode] = 7,
            [DefaultRtdeOutputs.RuntimeState] = 2u,
            [DefaultRtdeOutputs.ActualTcpPose] = new[] { 0.1, 0.2, 0.3, 0.0, 0.0, 0.0 }
        }));

        var live = aggregator.Build(now, DashboardStale, RtdeStale);
        Assert.Equal("RUNNING", live.RobotMode.Value);
        Assert.Equal("PLAYING", live.ProgramStatus.Value);
        Assert.Equal(Freshness.Live, live.RobotMode.Freshness);
        Assert.Equal(0.1, live.TcpPosition.Value?.X);

        aggregator.SetRtdeHealth(ChannelHealth.Disconnected(ChannelIds.RobotRtde, "socket closed"));
        var after = aggregator.Build(now.AddSeconds(1), DashboardStale, RtdeStale);

        Assert.Equal(LinkState.Disconnected, after.Rtde.Link);
        Assert.Equal("RUNNING", after.RobotMode.Value);
        Assert.Equal("PLAYING", after.ProgramStatus.Value);
        Assert.Equal(Freshness.Stale, after.RobotMode.Freshness);
        Assert.Equal(Freshness.Stale, after.ProgramStatus.Freshness);
        Assert.Equal(0.1, after.TcpPosition.Value?.X);
        Assert.NotEqual("STOPPED", after.RobotMode.Value, StringComparer.OrdinalIgnoreCase);
        Assert.NotEqual("stopped", after.ProgramStatus.Value, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Open_socket_with_late_sample_is_stale_not_disconnected()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.Parse("2026-10-29T12:00:00Z");
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.ActualTcpSpeed]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.ActualTcpSpeed] = new[] { 0.3, 0.4, 0.0, 0.0, 0.0, 0.0 }
        }));

        var stale = aggregator.Build(now.AddMilliseconds(250), DashboardStale, RtdeStale);

        Assert.Equal(LinkState.Connected, stale.Rtde.Link);
        Assert.Equal(Freshness.Stale, stale.TcpSpeed.Freshness);
        Assert.Equal(0.5, stale.TcpSpeed.Value);
    }

    [Fact]
    public void Rejected_pose_key_stays_unavailable_and_is_not_filled_with_zeros()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.RobotMode]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.RobotMode] = 5
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);

        Assert.Equal("IDLE", snapshot.RobotMode.Value);
        Assert.Equal(Freshness.Unavailable, snapshot.TcpPosition.Freshness);
        Assert.Null(snapshot.TcpPosition.Value);
        Assert.Equal(Freshness.Unavailable, snapshot.TcpSpeed.Freshness);
    }

    [Fact]
    public void Protective_stop_is_safety_data_not_active_fault()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.SafetyStatus, DefaultRtdeOutputs.SafetyStatusBits]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.SafetyStatus] = 3,
            [DefaultRtdeOutputs.SafetyStatusBits] = 1u << 2
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);

        Assert.Equal("PROTECTIVE_STOP", snapshot.SafetyStatus.Value);
        Assert.Null(snapshot.ActiveFault.Value);
        Assert.Equal(Freshness.Live, snapshot.ActiveFault.Freshness);
    }

    [Fact]
    public void Identified_fault_fills_active_fault()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.SafetyStatus]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.SafetyStatus] = 9
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);

        Assert.Equal("FAULT", snapshot.SafetyStatus.Value);
        Assert.Equal("FAULT", snapshot.ActiveFault.Value);
    }

    [Fact]
    public void Dashboard_fills_mode_when_rtde_did_not_negotiate_it()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.ActualTcpPose]);
        aggregator.ApplyDashboard("RUNNING", "NORMAL", "PLAYING", "Program running", now);

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);

        Assert.Equal("RUNNING", snapshot.RobotMode.Value);
        Assert.Equal("NORMAL", snapshot.SafetyStatus.Value);
        Assert.Equal("PLAYING", snapshot.ProgramStatus.Value);
    }

    [Fact]
    public void Actual_q_fills_live_joint_positions()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.ActualQ]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.ActualQ] = new[] { 0.1, -0.2, 0.3, 0.4, 0.5, 0.6 }
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);

        Assert.Equal(Freshness.Live, snapshot.JointPositions.Freshness);
        Assert.Equal(0.1, snapshot.JointPositions.Value?.J1);
        Assert.Equal(0.6, snapshot.JointPositions.Value?.J6);
    }

    [Fact]
    public void Output_bit_registers_unpack_uint32_and_stay_unavailable_when_missing()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.OutputBitRegisters0To31]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));

        var missing = aggregator.Build(now, DashboardStale, RtdeStale);
        Assert.Equal(Freshness.Unavailable, missing.OutputBitRegisters0To31.Freshness);
        Assert.False(ScrewOverlayGpbo.SuccessActive(missing.OutputBitRegisters0To31));
        Assert.False(ScrewOverlayGpbo.FailedActive(missing.OutputBitRegisters0To31));

        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.OutputBitRegisters0To31] = (1u << 2) | (1u << 3)
        }));

        var live = aggregator.Build(now, DashboardStale, RtdeStale);
        Assert.Equal(Freshness.Live, live.OutputBitRegisters0To31.Freshness);
        Assert.Equal((1u << 2) | (1u << 3), live.OutputBitRegisters0To31.Value);
        Assert.True(ScrewOverlayGpbo.SuccessActive(live.OutputBitRegisters0To31));
        Assert.True(ScrewOverlayGpbo.FailedActive(live.OutputBitRegisters0To31));

        aggregator.SetRtdeHealth(ChannelHealth.Disconnected(ChannelIds.RobotRtde, "socket closed"));
        var after = aggregator.Build(now.AddSeconds(1), DashboardStale, RtdeStale);
        Assert.Equal(Freshness.Stale, after.OutputBitRegisters0To31.Freshness);
        Assert.False(ScrewOverlayGpbo.SuccessActive(after.OutputBitRegisters0To31));
        Assert.False(ScrewOverlayGpbo.FailedActive(after.OutputBitRegisters0To31));
    }

    [Fact]
    public void Individual_bool_registers_2_and_3_merge_into_gpbo_bits()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.OutputBitRegister2, DefaultRtdeOutputs.OutputBitRegister3]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.OutputBitRegister2] = true,
            [DefaultRtdeOutputs.OutputBitRegister3] = false
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);
        Assert.True(ScrewOverlayGpbo.SuccessActive(snapshot.OutputBitRegisters0To31));
        Assert.False(ScrewOverlayGpbo.FailedActive(snapshot.OutputBitRegisters0To31));

        aggregator.ApplyRtdeFrame(Frame(now.AddMilliseconds(10), new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.OutputBitRegister2] = false,
            [DefaultRtdeOutputs.OutputBitRegister3] = true
        }));
        snapshot = aggregator.Build(now.AddMilliseconds(10), DashboardStale, RtdeStale);
        Assert.False(ScrewOverlayGpbo.SuccessActive(snapshot.OutputBitRegisters0To31));
        Assert.True(ScrewOverlayGpbo.FailedActive(snapshot.OutputBitRegisters0To31));
    }

    [Fact]
    public void Packed_uint32_accepts_ulong_payload()
    {
        var aggregator = new RobotSnapshotAggregator();
        var now = DateTimeOffset.UtcNow;
        aggregator.SetRtdeKeys([DefaultRtdeOutputs.OutputBitRegisters0To31]);
        aggregator.SetRtdeHealth(Connected(ChannelIds.RobotRtde, now));
        aggregator.ApplyRtdeFrame(Frame(now, new Dictionary<string, object?>
        {
            [DefaultRtdeOutputs.OutputBitRegisters0To31] = (ulong)(1u << 2)
        }));

        var snapshot = aggregator.Build(now, DashboardStale, RtdeStale);
        Assert.True(ScrewOverlayGpbo.SuccessActive(snapshot.OutputBitRegisters0To31));
        Assert.False(ScrewOverlayGpbo.FailedActive(snapshot.OutputBitRegisters0To31));
    }

    private static ChannelHealth Connected(string channelId, DateTimeOffset now) =>
        new(channelId, LinkState.Connected, now, TimeSpan.Zero, null);

    private static RtdeFrame Frame(DateTimeOffset now, Dictionary<string, object?> values) =>
        new(now, values);
}
