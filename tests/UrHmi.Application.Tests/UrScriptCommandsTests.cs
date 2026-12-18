using UrHmi.Application.Jog;
using UrHmi.Domain.Robot;

namespace UrHmi.Application.Tests;

public sealed class UrScriptCommandsTests
{
    [Fact]
    public void MoveJ_formats_radians_and_trailing_newline()
    {
        var joints = new JointPose(0.1, -0.2, 0.3, -0.4, 1.570796, 0);

        var script = UrScriptCommands.MoveJ(joints);

        Assert.Equal("movej([0.1, -0.2, 0.3, -0.4, 1.570796, 0], a=1, v=0.25)\n", script);
    }

    [Fact]
    public void MoveL_formats_pose_vector()
    {
        var pose = new TcpPose(0.4, -0.15, 0.25, 0, 3.141593, 0);

        var script = UrScriptCommands.MoveL(pose);

        Assert.Equal("movel(p[0.4, -0.15, 0.25, 0, 3.141593, 0], a=0.5, v=0.15)\n", script);
    }

    [Fact]
    public void EnableFreedrive_is_a_looping_program_so_mode_stays_active()
    {
        var script = UrScriptCommands.EnableFreedrive();

        Assert.Contains("def start_freedrive():", script, StringComparison.Ordinal);
        Assert.Contains("freedrive_mode()", script, StringComparison.Ordinal);
        Assert.Contains("while True:", script, StringComparison.Ordinal);
        Assert.Contains("sync()", script, StringComparison.Ordinal);
        Assert.Contains("end\nstart_freedrive()\n", script, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"^freedrive_mode\(\)\n$", script);
    }

    [Fact]
    public void SetBaseZThen_assigns_absolute_base_z_then_home()
    {
        var home = UrScriptCommands.MoveJ(new JointPose(0.1, -0.2, 0.3, -0.4, 1.570796, 0));

        var script = UrScriptCommands.SetBaseZThen(UrScriptCommands.ResetClearanceBaseZMeters, home);

        Assert.Equal(0.250, UrScriptCommands.ResetClearanceBaseZMeters);
        Assert.Contains("get_actual_tcp_pose()", script, StringComparison.Ordinal);
        Assert.Contains("pose[2] = 0.250", script, StringComparison.Ordinal);
        Assert.DoesNotContain("pose[2] = pose[2] +", script, StringComparison.Ordinal);
        Assert.Contains("movel(pose, a=0.5, v=0.15)", script, StringComparison.Ordinal);
        Assert.Contains("movej([0.1, -0.2, 0.3, -0.4, 1.570796, 0], a=1, v=0.25)", script, StringComparison.Ordinal);
        Assert.Contains("reset_z_home()", script, StringComparison.Ordinal);
        Assert.DoesNotContain("pose_trans", script, StringComparison.Ordinal);
        Assert.DoesNotContain("pose[0]", script, StringComparison.Ordinal);
        Assert.DoesNotContain("pose[1]", script, StringComparison.Ordinal);
    }

    [Fact]
    public void DisableFreedrive_is_end_freedrive_mode()
    {
        Assert.Equal("end_freedrive_mode()\n", UrScriptCommands.DisableFreedrive());
    }

    [Fact]
    public void FormatStored_empty_slot_has_no_coordinates()
    {
        var text = UrScriptCommands.FormatStored(new SavedJogPose(3, null, null, null));

        Assert.Equal("No coordinates saved.", text);
    }

    [Fact]
    public void FormatStored_includes_tcp_and_joints()
    {
        var pose = new SavedJogPose(
            1,
            new TcpPose(0.1, 0.2, 0.3, 0, 0, 0),
            new JointPose(0, 0, 0, 0, 0, 0),
            DateTimeOffset.UtcNow);

        var text = UrScriptCommands.FormatStored(pose);

        Assert.Contains("TCP", text, StringComparison.Ordinal);
        Assert.Contains("X=0.100", text, StringComparison.Ordinal);
        Assert.Contains("Joints", text, StringComparison.Ordinal);
        Assert.Contains(pose.Joints!.ToDisplayString(), text, StringComparison.Ordinal);
    }
}
