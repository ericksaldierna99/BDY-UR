namespace UrHmi.Domain.Robot;

/// <summary>
/// RTDE output keys requested for UR12e PolyScope 5.25.2. Missing keys stay Unavailable.
/// Frequency 10 Hz is an HMI decision; the controller may stream faster internally.
/// </summary>
public static class DefaultRtdeOutputs
{
    public const string Timestamp = "timestamp";
    public const string ActualTcpPose = "actual_TCP_pose";
    public const string ActualQ = "actual_q";
    public const string ActualTcpSpeed = "actual_TCP_speed";
    public const string RobotMode = "robot_mode";
    public const string SafetyStatus = "safety_status";
    public const string RuntimeState = "runtime_state";
    public const string RobotStatusBits = "robot_status_bits";
    public const string SafetyStatusBits = "safety_status_bits";
    public const string OutputBitRegisters0To31 = "output_bit_registers0_to_31";
    public const string OutputBitRegister2 = "output_bit_register_2";
    public const string OutputBitRegister3 = "output_bit_register_3";

    public const double FrequencyHz = 10.0;

    public static readonly IReadOnlyList<string> CoreKeys =
    [
        Timestamp,
        ActualTcpPose,
        ActualQ,
        ActualTcpSpeed,
        RobotMode,
        SafetyStatus,
        RuntimeState,
        RobotStatusBits,
        SafetyStatusBits
    ];

    public static readonly IReadOnlyList<string> Keys = [..CoreKeys, OutputBitRegisters0To31];

    public static RtdeRecipe CreateRecipe(string recipeId) =>
        CreateRecipeCandidates(recipeId)[0];

    /// <summary>
    /// RTDE v2 rejects the whole SETUP_OUTPUTS recipe (id 0) if any key is NOT_FOUND.
    /// Packed GPbo 0–31 first; individual BOOL 2/3 next (some 5.x firmwares); core last so pose still streams.
    /// </summary>
    public static IReadOnlyList<RtdeRecipe> CreateRecipeCandidates(string recipeId)
    {
        var id = string.IsNullOrWhiteSpace(recipeId) ? "default" : recipeId;
        return
        [
            new(id, [..CoreKeys, OutputBitRegisters0To31], FrequencyHz),
            new(id, [..CoreKeys, OutputBitRegister2, OutputBitRegister3], FrequencyHz),
            new(id, CoreKeys, FrequencyHz)
        ];
    }

    public static bool NegotiatedScrewRegisters(IEnumerable<string> negotiatedKeys)
    {
        foreach (var key in negotiatedKeys)
        {
            if (key is OutputBitRegisters0To31 or OutputBitRegister2 or OutputBitRegister3)
            {
                return true;
            }
        }

        return false;
    }
}
