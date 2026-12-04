namespace UrHmi.Tools.DataMan;

public interface IDataManClient : IObservable<DataManReading>, IDisposable
{
    DataManReading Current { get; }

    DataManConfiguration Configuration { get; }

    void Start();

    Task<string> TriggerAsync(CancellationToken cancellationToken = default);

    void ApplyPortName(string portName);
}
