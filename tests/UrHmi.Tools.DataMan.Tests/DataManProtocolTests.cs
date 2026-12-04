using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManProtocolTests
{
    [Fact]
    public void Serial_trigger_is_plus_then_cr_and_minus_then_cr()
    {
        Assert.Equal(new byte[] { (byte)'+', 0x0D }, DataManProtocol.TriggerOn);
        Assert.Equal(new byte[] { (byte)'-', 0x0D }, DataManProtocol.TriggerOff);
        Assert.Equal(0x0D, DataManProtocol.CarriageReturn);
        Assert.DoesNotContain((byte)'T', DataManProtocol.TriggerOn);
        Assert.DoesNotContain((byte)'T', DataManProtocol.TriggerOff);
    }

    [Fact]
    public void Normalize_strips_cr_lf_and_spaces()
    {
        Assert.Equal("ABC123", DataManProtocol.Normalize(" ABC123\r\n"));
        Assert.Equal("SN", DataManProtocol.Normalize("SN\0"));
    }
}
