using UrHmi.Domain;
using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Domain.Tests;

public sealed class ScrewOverlayGpboTests
{
    [Fact]
    public void Unpacks_gpbo_bits_2_and_3_from_output_bit_registers()
    {
        Assert.Equal("output_bit_registers0_to_31", DefaultRtdeOutputs.OutputBitRegisters0To31);
        Assert.Contains(DefaultRtdeOutputs.OutputBitRegisters0To31, DefaultRtdeOutputs.Keys);
        Assert.Equal("output_bit_register_2", DefaultRtdeOutputs.OutputBitRegister2);
        Assert.Equal("output_bit_register_3", DefaultRtdeOutputs.OutputBitRegister3);
        var recipes = DefaultRtdeOutputs.CreateRecipeCandidates("default");
        Assert.Equal(3, recipes.Count);
        Assert.Contains(DefaultRtdeOutputs.OutputBitRegisters0To31, recipes[0].OutputKeys);
        Assert.DoesNotContain(DefaultRtdeOutputs.OutputBitRegister2, recipes[0].OutputKeys);
        Assert.Contains(DefaultRtdeOutputs.OutputBitRegister2, recipes[1].OutputKeys);
        Assert.Contains(DefaultRtdeOutputs.OutputBitRegister3, recipes[1].OutputKeys);
        Assert.DoesNotContain(DefaultRtdeOutputs.OutputBitRegisters0To31, recipes[2].OutputKeys);
        Assert.True(DefaultRtdeOutputs.NegotiatedScrewRegisters([DefaultRtdeOutputs.OutputBitRegisters0To31]));
        Assert.True(DefaultRtdeOutputs.NegotiatedScrewRegisters([DefaultRtdeOutputs.OutputBitRegister2]));
        Assert.False(DefaultRtdeOutputs.NegotiatedScrewRegisters([DefaultRtdeOutputs.ActualTcpPose]));
        Assert.Equal(2, ScrewOverlayGpbo.SuccessBit);
        Assert.Equal(3, ScrewOverlayGpbo.FailedBit);

        var now = DateTimeOffset.UtcNow;
        var none = TimedValue<uint>.Live(0, now);
        Assert.False(ScrewOverlayGpbo.SuccessActive(none));
        Assert.False(ScrewOverlayGpbo.FailedActive(none));

        var success = TimedValue<uint>.Live(1u << 2, now);
        Assert.True(ScrewOverlayGpbo.SuccessActive(success));
        Assert.False(ScrewOverlayGpbo.FailedActive(success));

        var failed = TimedValue<uint>.Live(1u << 3, now);
        Assert.False(ScrewOverlayGpbo.SuccessActive(failed));
        Assert.True(ScrewOverlayGpbo.FailedActive(failed));

        var both = TimedValue<uint>.Live((1u << 2) | (1u << 3), now);
        Assert.True(ScrewOverlayGpbo.SuccessActive(both));
        Assert.True(ScrewOverlayGpbo.FailedActive(both));

        var otherBits = TimedValue<uint>.Live((1u << 0) | (1u << 1) | (1u << 4), now);
        Assert.False(ScrewOverlayGpbo.SuccessActive(otherBits));
        Assert.False(ScrewOverlayGpbo.FailedActive(otherBits));
    }

    [Fact]
    public void Grey_when_rtde_is_unavailable_or_stale()
    {
        var now = DateTimeOffset.UtcNow;
        var lit = (1u << 2) | (1u << 3);

        Assert.False(ScrewOverlayGpbo.SuccessActive(TimedValue<uint>.Unavailable()));
        Assert.False(ScrewOverlayGpbo.FailedActive(TimedValue<uint>.Unavailable()));

        var stale = new TimedValue<uint>(lit, now, Freshness.Stale);
        Assert.False(ScrewOverlayGpbo.SuccessActive(stale));
        Assert.False(ScrewOverlayGpbo.FailedActive(stale));
    }
}
