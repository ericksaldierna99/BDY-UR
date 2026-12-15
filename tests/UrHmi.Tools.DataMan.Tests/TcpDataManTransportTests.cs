using System.Net;
using System.Net.Sockets;
using System.Text;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class TcpDataManTransportTests
{
    [Fact]
    public void ReadReply_stops_on_lf_without_waiting_for_cr()
    {
        using var host = new LoopbackTelnet();
        using var transport = host.Connect();

        host.Send("UNIT-LF\n");

        Assert.Equal("UNIT-LF", transport.ReadReply(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void ReadReply_returns_unterminated_bytes_on_timeout()
    {
        using var host = new LoopbackTelnet();
        using var transport = host.Connect();

        host.Send("UNIT-NOTERM");

        Assert.Equal("UNIT-NOTERM", transport.ReadReply(TimeSpan.FromMilliseconds(400)));
    }

    [Fact]
    public void ReadReply_timeout_without_bytes_is_empty_not_waiting_for_cr()
    {
        using var host = new LoopbackTelnet();
        using var transport = host.Connect();

        var payload = transport.ReadReply(TimeSpan.FromMilliseconds(250));

        Assert.Equal(string.Empty, payload);
    }

    private sealed class LoopbackTelnet : IDisposable
    {
        private readonly TcpListener _listener;
        private TcpClient? _peer;

        public LoopbackTelnet()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        }

        public int Port { get; }

        public TcpDataManTransport Connect()
        {
            var transport = new TcpDataManTransport();
            var accept = _listener.AcceptTcpClientAsync();
            transport.Open(DataManConfiguration.CreateDefault() with
            {
                Host = IPAddress.Loopback.ToString(),
                Port = Port,
                ConnectTimeoutMs = 2000,
                ReadTimeoutMs = 2000
            });
            _peer = accept.GetAwaiter().GetResult();
            return transport;
        }

        public void Send(string text)
        {
            var stream = _peer?.GetStream() ?? throw new InvalidOperationException("Loopback peer is not connected.");
            var bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        public void Dispose()
        {
            _peer?.Dispose();
            _listener.Stop();
        }
    }
}
