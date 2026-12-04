using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManPortTests
{
    [Fact]
    public void Com3_is_passed_without_win32_prefix()
    {
        Assert.Equal("COM3", DataManPort.ToSerialPortName("COM3"));
        Assert.Equal("COM3", DataManPort.ToSerialPortName("com3"));
        Assert.Equal("COM3", DataManPort.ToSerialPortName(@"\\.\COM3"));
        Assert.Equal("COM9", DataManPort.ToSerialPortName("COM9"));
    }

    [Fact]
    public void Com10_and_above_use_win32_prefix()
    {
        Assert.Equal(@"\\.\COM10", DataManPort.ToSerialPortName("COM10"));
        Assert.Equal(@"\\.\COM12", DataManPort.ToSerialPortName("COM12"));
        Assert.Equal(@"\\.\COM12", DataManPort.ToSerialPortName(@"\\.\COM12"));
    }

    [Fact]
    public void Access_denied_is_not_a_generic_not_open()
    {
        var message = DataManPort.DescribeOpenFailure(
            "COM3",
            new UnauthorizedAccessException("Access to the port 'COM3' is denied."));

        Assert.Contains("COM3", message, StringComparison.Ordinal);
        Assert.Contains("in use", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("DataMan Setup Tool", message, StringComparison.Ordinal);
        Assert.DoesNotContain(@"\\.\", message, StringComparison.Ordinal);
        Assert.DoesNotContain("DataMan serial port is not open.", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_port_mentions_this_process()
    {
        var message = DataManPort.DescribeOpenFailure(
            "COM3",
            new FileNotFoundException("Could not find file 'COM3'."));

        Assert.Contains("was not found for this process", message, StringComparison.Ordinal);
        Assert.Contains("Device Manager", message, StringComparison.Ordinal);
        Assert.DoesNotContain(@"\\.\", message, StringComparison.Ordinal);
    }
}
