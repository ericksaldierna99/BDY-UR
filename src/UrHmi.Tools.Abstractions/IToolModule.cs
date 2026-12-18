namespace UrHmi.Tools.Abstractions;

public interface IToolModule
{
    string Id { get; }

    string DisplayName { get; }

    IReadOnlyList<string> RequiredPlcTags { get; }

    /// <summary>
    /// When false, Tool Management omits the module from its list. Dedicated
    /// left-nav workspace pages still host the plugin. Default is true.
    /// </summary>
    bool ShowInToolManagement => true;

    object CreateViewModel(IToolHost host);

    /// <summary>
    /// Start background clients so Dashboard can read telemetry without
    /// opening the tool workspace. Default is a no-op.
    /// </summary>
    void Activate()
    {
    }

    /// <summary>
    /// Called after the host has barcode/tightening attached so a plugin can
    /// subscribe without opening its workspace. Default is a no-op.
    /// </summary>
    void AttachHost(IToolHost host)
    {
    }
}
