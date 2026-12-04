using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class NullBarcodeTelemetry : IBarcodeTelemetry
{
    public static NullBarcodeTelemetry Instance { get; } = new();

    public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

    public IObservable<BarcodeSnapshot> Snapshots => Never.Instance;

    public string PortName => "—";

    public string Model => "—";

    public void ApplyPortName(string portName)
    {
    }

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
