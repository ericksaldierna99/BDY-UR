namespace UrHmi.Tools.DataMan;

public sealed class NullDataManClient : IDataManClient
{
    public static NullDataManClient Instance { get; } = new();

    public DataManReading Current => DataManReading.Unavailable();

    public DataManConfiguration Configuration => DataManConfiguration.CreateDefault();

    public void Start()
    {
    }

    public Task<string> TriggerAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<string>(new InvalidOperationException("DataMan TCP client is not configured."));

    public void ApplyEndpoint(string host, int port)
    {
    }

    public IDisposable Subscribe(IObserver<DataManReading> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        observer.OnNext(Current);
        return Empty.Instance;
    }

    public void Dispose()
    {
    }

    private sealed class Empty : IDisposable
    {
        public static readonly Empty Instance = new();

        public void Dispose()
        {
        }
    }
}
