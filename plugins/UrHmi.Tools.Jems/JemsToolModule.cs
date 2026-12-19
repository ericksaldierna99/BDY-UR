using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed class JemsToolModule : IToolModule
{
    private readonly Func<JemsConfiguration, IJemsAuthClient> _createClient;
    private readonly IJemsPrompt? _prompt;
    private readonly object _gate = new();
    private IJemsAuthClient? _client;
    private JemsUserSession? _session;
    private JemsStationGate? _stationGate;

    public JemsToolModule()
        : this(_ => new HttpJemsAuthClient())
    {
    }

    internal JemsToolModule(Func<JemsConfiguration, IJemsAuthClient> createClient, IJemsPrompt? prompt = null)
    {
        _createClient = createClient ?? (_ => new HttpJemsAuthClient());
        _prompt = prompt;
    }

    public string Id => "jems";

    public string DisplayName => "JEMS";

    public IReadOnlyList<string> RequiredPlcTags => [];

    public bool ShowInToolManagement => false;

    public void AttachHost(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = JemsConfigStore.LoadOrCreate();
        lock (_gate)
        {
            var client = EnsureClient(configuration);
            var session = EnsureSession(client);
            _stationGate?.Dispose();
            _stationGate = new JemsStationGate(
                host,
                client,
                () => JemsConfigStore.LoadOrCreate(),
                session,
                _prompt ?? JemsPrompts.Current);
            _ = session.SignInAtStartupAsync();
        }
    }

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = JemsConfigStore.LoadOrCreate();
        var client = EnsureClient(configuration);
        JemsUserSession session;
        lock (_gate)
        {
            session = EnsureSession(client);
        }

        return new JemsViewModel(host, configuration, client, configDirectory: null, prompt: null, session: session);
    }

    private IJemsAuthClient EnsureClient(JemsConfiguration configuration)
    {
        lock (_gate)
        {
            return _client ??= _createClient(configuration);
        }
    }

    private JemsUserSession EnsureSession(IJemsAuthClient client)
    {
        return _session ??= new JemsUserSession(
            client,
            () => JemsConfigStore.LoadOrCreate(),
            _prompt ?? JemsPrompts.Current);
    }
}
