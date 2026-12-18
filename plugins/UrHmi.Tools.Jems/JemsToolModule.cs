using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed class JemsToolModule : IToolModule
{
    private readonly Func<JemsConfiguration, IJemsAuthClient> _createClient;
    private readonly object _gate = new();
    private IJemsAuthClient? _client;

    public JemsToolModule()
        : this(_ => new HttpJemsAuthClient())
    {
    }

    internal JemsToolModule(Func<JemsConfiguration, IJemsAuthClient> createClient)
    {
        _createClient = createClient ?? (_ => new HttpJemsAuthClient());
    }

    public string Id => "jems";

    public string DisplayName => "JEMS";

    public IReadOnlyList<string> RequiredPlcTags => [];

    public bool ShowInToolManagement => false;

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = JemsConfigStore.LoadOrCreate();
        return new JemsViewModel(host, configuration, EnsureClient(configuration));
    }

    private IJemsAuthClient EnsureClient(JemsConfiguration configuration)
    {
        lock (_gate)
        {
            return _client ??= _createClient(configuration);
        }
    }
}
