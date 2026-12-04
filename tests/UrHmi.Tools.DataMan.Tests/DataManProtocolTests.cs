using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManProtocolTests
{
    [Fact]
    public void Native_trigger_is_T_then_CR()
    {
        Assert.Equal(new byte[] { (byte)'T', 0x0D }, DataManProtocol.NativeTrigger);
        Assert.Equal(0x0D, DataManProtocol.CarriageReturn);
    }

    [Fact]
    public void Normalize_strips_cr_lf_and_spaces()
    {
        Assert.Equal("ABC123", DataManProtocol.Normalize(" ABC123\r\n"));
        Assert.Equal("SN", DataManProtocol.Normalize("SN\0"));
    }
}
