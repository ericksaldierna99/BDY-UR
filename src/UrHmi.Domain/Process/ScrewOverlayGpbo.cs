namespace UrHmi.Domain.Process;

/// <summary>
/// Maps UR general-purpose boolean output registers onto the dashboard overlay lamps.
/// <c>write_output_boolean_register(2/3)</c> is GPbo[2]/GPbo[3], bits 2 and 3 of
/// RTDE <c>output_bit_registers0_to_31</c>. Grey unless that RTDE key is live and the bit is 1.
/// </summary>
public static class ScrewOverlayGpbo
{
    public const int SuccessBit = 2;

    public const int FailedBit = 3;

    public static bool SuccessActive(TimedValue<uint> registers) => IsLiveBit(registers, SuccessBit);

    public static bool FailedActive(TimedValue<uint> registers) => IsLiveBit(registers, FailedBit);

    public static bool IsLiveBit(TimedValue<uint> registers, int bit)
    {
        if (bit is < 0 or > 31)
        {
            return false;
        }

        if (registers.Freshness != Freshness.Live)
        {
            return false;
        }

        return (registers.Value & (1u << bit)) != 0;
    }
}
