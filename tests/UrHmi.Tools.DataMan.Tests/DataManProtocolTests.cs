using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManProtocolTests
{
    [Fact]
    public void Tcp_trigger_is_pipe_pipe_gt_trigger_off_cr_lf()
    {
        byte[] expected =
        [
            (byte)'|', (byte)'|', (byte)'>',
            (byte)'T', (byte)'R', (byte)'I', (byte)'G', (byte)'G', (byte)'E', (byte)'R',
            (byte)' ',
            (byte)'O', (byte)'F', (byte)'F',
            0x0D, 0x0A
        ];

        Assert.Equal(expected, DataManProtocol.Trigger);
        Assert.Equal("||>TRIGGER OFF\r\n", DataManProtocol.Text.GetString(DataManProtocol.Trigger));
        Assert.DoesNotContain((byte)'+', DataManProtocol.Trigger);
    }

    [Fact]
    public void Normalize_strips_cr_lf_and_spaces()
    {
        Assert.Equal("ABC123", DataManProtocol.Normalize(" ABC123\r\n"));
        Assert.Equal("SN", DataManProtocol.Normalize("SN\0"));
    }
}
