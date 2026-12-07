using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManProtocolTests
{
    [Fact]
    public void Tcp_trigger_is_pipe_pipe_gt_trigger_on_cr_lf()
    {
        byte[] expected =
        [
            (byte)'|', (byte)'|', (byte)'>',
            (byte)'T', (byte)'R', (byte)'I', (byte)'G', (byte)'G', (byte)'E', (byte)'R',
            (byte)' ',
            (byte)'O', (byte)'N',
            0x0D, 0x0A
        ];

        Assert.Equal(expected, DataManProtocol.Trigger);
        Assert.Equal("||>TRIGGER ON\r\n", DataManProtocol.Text.GetString(DataManProtocol.Trigger));
        Assert.DoesNotContain((byte)'+', DataManProtocol.Trigger);
        Assert.DoesNotContain("OFF", DataManProtocol.Text.GetString(DataManProtocol.Trigger), StringComparison.Ordinal);
    }

    [Fact]
    public void Normalize_strips_cr_lf_and_spaces()
    {
        Assert.Equal("ABC123", DataManProtocol.Normalize(" ABC123\r\n"));
        Assert.Equal("SN", DataManProtocol.Normalize("SN\0"));
    }

    [Theory]
    [InlineData("||>TRIGGER ON\r\nUNIT-17\r\n", "UNIT-17")]
    [InlineData("||>TRIGGER ON\nSN-9911\n", "SN-9911")]
    [InlineData("TRIGGER ON\nABC123", "ABC123")]
    [InlineData("ABC123\n", "ABC123")]
    [InlineData("ABC123", "ABC123")]
    [InlineData("||>TRIGGER ON", "")]
    [InlineData("||>TRIGGER ON\r\n", "")]
    public void ExtractSerial_strips_command_echo_and_terminators(string payload, string expected)
    {
        Assert.Equal(expected, DataManProtocol.ExtractSerial(payload));
    }
}
