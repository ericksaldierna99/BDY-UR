using UrHmi.Domain;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManClientTests
{
    [Fact]
    public void Start_without_host_records_not_configured()
    {
        var transport = new FakeDataManTransport();
        var configuration = DataManConfiguration.CreateDefault() with { Host = string.Empty };
        using var sut = new DataManClient(configuration, transport);

        sut.Start();

        Assert.Equal(1, transport.OpenCalls);
        Assert.Equal(string.Empty, transport.LastHost);
        Assert.Equal(23, transport.LastPort);
        Assert.False(transport.IsOpen);
        Assert.Equal(LinkState.Disconnected, sut.Current.Channel.Link);
        Assert.Contains("not set", sut.Current.Channel.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("23", sut.Current.Channel.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void Start_uses_default_cell_host_on_port_23()
    {
        var transport = new FakeDataManTransport();
        using var sut = new DataManClient(DataManConfiguration.CreateDefault(), transport);

        sut.Start();

        Assert.Equal("192.168.111.6", transport.LastHost);
        Assert.Equal(23, transport.LastPort);
        Assert.True(transport.IsOpen);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
    }

    [Fact]
    public void Start_opens_configured_tcp_endpoint()
    {
        var transport = new FakeDataManTransport();
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);

        sut.Start();

        Assert.Equal(1, transport.OpenCalls);
        Assert.Equal("127.0.0.1", transport.LastHost);
        Assert.Equal(23, transport.LastPort);
        Assert.True(transport.IsOpen);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
    }

    [Fact]
    public void Start_records_open_failure_without_throwing()
    {
        var transport = new FakeDataManTransport { OpenError = new IOException("connection refused") };
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);

        sut.Start();

        Assert.Equal(LinkState.Disconnected, sut.Current.Channel.Link);
        Assert.Contains("127.0.0.1", sut.Current.Channel.LastError, StringComparison.Ordinal);
        Assert.Contains("connection refused", sut.Current.Channel.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Trigger_writes_tcp_command_and_returns_payload()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue(" SN-9911\r\n");
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var payload = await sut.TriggerAsync();

        Assert.Equal("SN-9911", payload);
        Assert.Equal(DataManProtocol.Trigger, Assert.Single(transport.Written));
        Assert.Equal("SN-9911", sut.Current.SerialNumber.Value);
        Assert.Equal(Freshness.Live, sut.Current.SerialNumber.Freshness);
    }

    [Fact]
    public async Task Trigger_strips_command_echo_then_reads_sn()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue("||>TRIGGER ON");
        transport.Incoming.Enqueue("UNIT-44");
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var payload = await sut.TriggerAsync();

        Assert.Equal("UNIT-44", payload);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
    }

    [Fact]
    public async Task Trigger_accepts_lf_only_and_unterminated_payload()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue("PCB-88");
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var payload = await sut.TriggerAsync();

        Assert.Equal("PCB-88", payload);
    }

    [Fact]
    public async Task Trigger_when_host_missing_does_not_send_frames()
    {
        var transport = new FakeDataManTransport();
        var configuration = DataManConfiguration.CreateDefault() with { Host = string.Empty };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.TriggerAsync());

        Assert.Contains("not set", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(transport.Written);
    }

    [Fact]
    public async Task Trigger_empty_payload_is_a_failed_read()
    {
        var transport = new FakeDataManTransport();
        transport.Incoming.Enqueue("   \r");
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.TriggerAsync());

        Assert.Contains("empty", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
        Assert.Equal(DataManProtocol.Trigger, Assert.Single(transport.Written));
    }

    [Fact]
    public async Task Trigger_timeout_without_bytes_keeps_tcp_link()
    {
        var transport = new FakeDataManTransport();
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.TriggerAsync());

        Assert.Contains("empty", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("waiting for CR", ex.Message, StringComparison.Ordinal);
        Assert.Equal(LinkState.Connected, sut.Current.Channel.Link);
        var frame = Assert.Single(transport.Written);
        Assert.Equal(DataManProtocol.Trigger, frame);
        Assert.DoesNotContain((byte)'+', frame);
        Assert.DoesNotContain((byte)'-', frame);
    }

    [Fact]
    public void Apply_endpoint_reopens_the_transport()
    {
        var transport = new FakeDataManTransport();
        var configuration = DataManConfiguration.CreateDefault() with { Host = "127.0.0.1" };
        using var sut = new DataManClient(configuration, transport);
        sut.Start();

        sut.ApplyEndpoint("127.0.0.2", 23);

        Assert.Equal("127.0.0.2", sut.Configuration.Host);
        Assert.Equal(23, sut.Configuration.Port);
        Assert.Equal("127.0.0.2", transport.LastHost);
        Assert.Equal(2, transport.OpenCalls);
    }

    [Fact]
    public void Apply_endpoint_coerces_invalid_port_to_23()
    {
        var transport = new FakeDataManTransport();
        using var sut = new DataManClient(DataManConfiguration.CreateDefault(), transport);
        sut.Start();

        sut.ApplyEndpoint("192.168.111.6", 0);

        Assert.Equal(23, sut.Configuration.Port);
        Assert.Equal(23, transport.LastPort);
    }
}
