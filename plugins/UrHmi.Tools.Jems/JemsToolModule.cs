using UrHmi.Tools.Abstractions;

namespace UrHmi.Tools.Jems;

public sealed class JemsToolModule : IToolModule
{
    private readonly Func<JemsConfiguration, IJemsAuthClient> _createClient;

    public JemsToolModule()
        : this(_ => new StubJemsAuthClient())
    {
    }

    internal JemsToolModule(Func<JemsConfiguration, IJemsAuthClient> createClient)
    {
        _createClient = createClient ?? (_ => new StubJemsAuthClient());
    }

    public string Id => "jems";

    public string DisplayName => "JEMS";

    public IReadOnlyList<string> RequiredPlcTags => [];

    public object CreateViewModel(IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var configuration = JemsConfigStore.LoadOrCreate();
        var client = _createClient(configuration);
        return new JemsViewModel(host, configuration, client);
    }
}
