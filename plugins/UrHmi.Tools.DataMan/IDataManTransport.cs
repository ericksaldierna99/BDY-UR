namespace UrHmi.Tools.DataMan;

internal interface IDataManTransport : IDisposable
{
    bool IsOpen { get; }

    void Open(DataManConfiguration configuration);

    void DiscardInBuffer();

    void Write(ReadOnlySpan<byte> bytes);

    string ReadUntilCr(TimeSpan timeout);
}
