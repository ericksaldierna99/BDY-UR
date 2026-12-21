using UrHmi.Domain.Configuration;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public sealed class ToolCatalog : IToolCatalog
{
    public ToolCatalog(
        IReadOnlyList<IToolModule> discovered,
        ToolsConfiguration configuration,
        IReadOnlyList<IToolViewFactory>? views = null)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        ArgumentNullException.ThrowIfNull(configuration);

        Discovered = discovered;
        Views = views ?? [];
        var enabledIds = new HashSet<string>(configuration.Enabled, StringComparer.Ordinal);
        Enabled = discovered
            .Where(module => enabledIds.Contains(module.Id))
            .ToArray();
        Selected = FindEnabled(configuration.SelectedId);
        foreach (var module in Enabled)
        {
            module.Activate();
        }

        Tightening = Enabled.OfType<ITighteningTelemetry>().FirstOrDefault()
            ?? NullTighteningTelemetry.Instance;
        Barcode = Enabled.OfType<IBarcodeTelemetry>().FirstOrDefault()
            ?? NullBarcodeTelemetry.Instance;
        Screwing = Enabled.OfType<IScrewingMeasurements>().FirstOrDefault()
            ?? NullScrewingMeasurements.Instance;
    }

    public IReadOnlyList<IToolModule> Discovered { get; }

    public IReadOnlyList<IToolModule> Enabled { get; }

    public IToolModule? Selected { get; }

    public IReadOnlyList<IToolViewFactory> Views { get; }

    public ITighteningTelemetry Tightening { get; }

    public IBarcodeTelemetry Barcode { get; }

    public IScrewingMeasurements Screwing { get; }

    public IToolModule? FindEnabled(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return Enabled.FirstOrDefault(module =>
            string.Equals(module.Id, id, StringComparison.Ordinal));
    }
}
