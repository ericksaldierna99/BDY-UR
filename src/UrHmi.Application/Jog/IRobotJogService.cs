using UrHmi.Domain.Robot;

namespace UrHmi.Application.Jog;

public interface IRobotJogService
{
    IReadOnlyList<SavedJogPose> Slots { get; }

    Task ReloadAsync(CancellationToken cancellationToken = default);

    Task<JogResult> SaveCurrentAsync(int slot, RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<JogResult> GoToAsync(int slot, RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<JogResult> InitializeAsync(
        RobotSnapshot snapshot,
        Action<string>? progress = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Halt the loaded UR program via Dashboard Server <c>stop</c> on
    /// <c>robot.ip:29999</c>. Connects if the telemetry session is down.
    /// Does not require permission.
    /// </summary>
    Task<JogResult> StopProgramAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Move to Home: jog <c>process.homeSlot</c> (default Position 1) if saved,
    /// else the first saved jog pose, else <c>process.home</c> joints/TCP.
    /// </summary>
    Task<JogResult> GoHomeAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>
    /// After Initialize on Reset: set TCP base Z to
    /// <see cref="UrScriptCommands.ResetClearanceBaseZMeters"/> (XY and orientation
    /// unchanged), then Home, then wait until live RTDE pose matches Home.
    /// One URScript program on 30002 so Home cannot preempt the Z move.
    /// </summary>
    Task<JogResult> SetBaseZThenGoHomeAsync(
        RobotSnapshot snapshot,
        Func<RobotSnapshot> live,
        CancellationToken cancellationToken = default);

    bool IsFreedriveActive { get; }

    Task<JogResult> EnableFreedriveAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Close the held program socket immediately, then send <c>end_freedrive_mode()</c> in the background when linked.
    /// Does not require permission. Does not wait for the send.
    /// </summary>
    Task<JogResult> EndFreedriveAsync(RobotSnapshot snapshot, CancellationToken cancellationToken = default);

    /// <summary>Close the held URScript program socket without sending.</summary>
    void StopFreedrive();

    Task<JogResult> DeleteAsync(int slot, CancellationToken cancellationToken = default);
}
