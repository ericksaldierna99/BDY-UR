namespace UrHmi.Tools.Abstractions;

public interface IToolModule
{
    string Id { get; }

    string DisplayName { get; }

    IReadOnlyList<string> RequiredPlcTags { get; }

    object CreateViewModel(IToolHost host);

    /// <summary>
    /// Start background clients so Dashboard can read telemetry without
    /// opening the tool workspace. Default is a no-op.
    /// </summary>
    void Activate()
    {
    }
}
