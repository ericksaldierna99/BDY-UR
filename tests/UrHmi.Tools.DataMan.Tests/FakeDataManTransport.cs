using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

internal sealed class FakeDataManTransport : IDataManTransport
{
    public Queue<string> Incoming { get; } = new();

    public List<byte[]> Written { get; } = [];

    public int OpenCalls { get; private set; }

    public string? LastPortName { get; private set; }

    public bool IsOpen { get; private set; }

    public Exception? OpenError { get; set; }

    public Exception? ReadError { get; set; }

    public void Open(DataManConfiguration configuration)
    {
        OpenCalls++;
        LastPortName = configuration.PortName;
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
