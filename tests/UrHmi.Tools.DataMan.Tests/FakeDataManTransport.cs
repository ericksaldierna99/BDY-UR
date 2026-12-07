using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

internal sealed class FakeDataManTransport : IDataManTransport
{
    public Queue<string> Incoming { get; } = new();

    public List<byte[]> Written { get; } = [];

    public int OpenCalls { get; private set; }

    public string? LastHost { get; private set; }

    public int LastPort { get; private set; }

    public bool IsOpen { get; private set; }

    public Exception? OpenError { get; set; }

    public Exception? ReadError { get; set; }

    public void Open(DataManConfiguration configuration)
    {
        OpenCalls++;
        LastHost = configuration.Host;
        LastPort = configuration.Port;
        if (string.IsNullOrWhiteSpace(configuration.Host))
        {
            IsOpen = false;
            throw OpenError
                ?? new InvalidOperationException("DataMan host is not set. Enter the IP in Settings when it is provided. Default TCP port is 23 (Telnet).");
        }

        if (OpenError is not null)
        {
            IsOpen = false;
            throw OpenError;
        }

        IsOpen = true;
    }

    public void DiscardInBuffer()
    {
    }

    public void Write(ReadOnlySpan<byte> bytes) => Written.Add(bytes.ToArray());

    public string ReadUntilCr(TimeSpan timeout)
    {
        if (ReadError is not null)
        {
            throw ReadError;
        }

        if (Incoming.Count == 0)
        {
            throw new TimeoutException("No DataMan payload queued.");
        }

        return Incoming.Dequeue();
    }

    public void Dispose() => IsOpen = false;
}
