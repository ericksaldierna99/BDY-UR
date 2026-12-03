using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class NullTighteningTelemetry : ITighteningTelemetry
{
    public static NullTighteningTelemetry Instance { get; } = new();

    public TighteningSnapshot Current => TighteningSnapshot.Unavailable();

    public IObservable<TighteningSnapshot> Snapshots => Never.Instance;

    private sealed class Never : IObservable<TighteningSnapshot>
    {
        public static readonly Never Instance = new();

        public IDisposable Subscribe(IObserver<TighteningSnapshot> observer) => Empty.Instance;
    }

    private sealed class Empty : IDisposable
    {
        public static readonly Empty Instance = new();

        public void Dispose()
        {
        }
    }
}
