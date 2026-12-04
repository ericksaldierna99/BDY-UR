using UrHmi.Domain;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManSerialClientTests
{
    [Fact]
    public void Start_opens_configured_com_port()
    {
        var transport = new FakeDataManTransport();
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);

        sut.Start();

        Assert.Equal(1, transport.OpenCalls);
        Assert.Equal("COM3", transport.LastPortName);
        Assert.True(transport.IsOpen);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
    }

    [Fact]
    public void Start_records_open_failure_without_throwing()
    {
        var transport = new FakeDataManTransport { OpenError = new IOException("port missing") };
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);

        sut.Start();

        Assert.Equal(LinkState.Disconnected, sut.Current.Channel.Link);
        Assert.Contains("COM3", sut.Current.Channel.LastError, StringComparison.Ordinal);
        Assert.Contains("port missing", sut.Current.Channel.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Trigger_writes_on_then_off_and_returns_payload_until_cr()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue(" SN-9911\r\n");
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        var payload = await sut.TriggerAsync();

        Assert.Equal("SN-9911", payload);
        Assert.Equal(2, transport.Written.Count);
        Assert.Equal(DataManProtocol.TriggerOn, transport.Written[0]);
        Assert.Equal(DataManProtocol.TriggerOff, transport.Written[1]);
        Assert.Equal("SN-9911", sut.Current.SerialNumber.Value);
        Assert.Equal(Freshness.Live, sut.Current.SerialNumber.Freshness);
    }

    [Fact]
    public async Task Trigger_when_open_fails_reports_access_denied_not_generic_not_open()
    {
        var transport = new FakeDataManTransport
        {
            OpenError = new UnauthorizedAccessException("Access to the port 'COM3' is denied.")
        };
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.TriggerAsync());

        Assert.Equal(2, transport.OpenCalls);
        Assert.Contains("in use", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("access", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("COM3", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("DataMan serial port is not open.", ex.Message, StringComparison.Ordinal);
        Assert.Contains("in use", sut.Current.Channel.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(transport.Written);
    }

    [Fact]
    public async Task Trigger_empty_payload_is_a_failed_read()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue("   \r");
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.TriggerAsync());

        Assert.Contains("empty", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(LinkState.Disconnected, sut.Current.Channel.Link);
        Assert.Equal(DataManProtocol.TriggerOn, transport.Written[0]);
        Assert.Equal(DataManProtocol.TriggerOff, transport.Written[1]);
    }

    [Fact]
    public async Task Trigger_sends_off_after_read_timeout()
    {
        var transport = new FakeDataManTransport
        {
            ReadError = new TimeoutException("No DataMan payload queued.")
        };
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => sut.TriggerAsync());

        Assert.Contains("payload", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, transport.Written.Count);
        Assert.Equal(DataManProtocol.TriggerOn, transport.Written[0]);
        Assert.Equal(DataManProtocol.TriggerOff, transport.Written[1]);
    }

    [Fact]
    public void Apply_port_name_reopens_the_transport()
    {
        var transport = new FakeDataManTransport();
        using var sut = new DataManSerialClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        sut.ApplyPortName("COM7");

        Assert.Equal("COM7", sut.Configuration.PortName);
        Assert.Equal("COM7", transport.LastPortName);
        Assert.Equal(2, transport.OpenCalls);
    }
}
