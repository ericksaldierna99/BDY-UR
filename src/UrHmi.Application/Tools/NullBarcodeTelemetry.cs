using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class NullBarcodeTelemetry : IBarcodeTelemetry
{
    public static NullBarcodeTelemetry Instance { get; } = new();

    public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

    public IObservable<BarcodeSnapshot> Snapshots => Never.Instance;

    public string Host => string.Empty;

    public int Port => 23;

    public string Model => "—";

    public void ApplyEndpoint(string host, int port)
    {
    }

    public Task TriggerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    private sealed class Never : IObservable<BarcodeSnapshot>
    {
        public static readonly Never Instance = new();

        public IDisposable Subscribe(IObserver<BarcodeSnapshot> observer) => Empty.Instance;
    }

    private sealed class Empty : IDisposable
    {
        public static readonly Empty Instance = new();

        public void Dispose()
        {
        }
    }
}
