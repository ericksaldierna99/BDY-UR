using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

public interface IToolCatalog
{
    IReadOnlyList<IToolModule> Discovered { get; }

    IReadOnlyList<IToolModule> Enabled { get; }

    IToolModule? Selected { get; }

    IReadOnlyList<IToolViewFactory> Views { get; }

    ITighteningTelemetry Tightening { get; }

    IBarcodeTelemetry Barcode { get; }

    IScrewingMeasurements Screwing { get; }

    IToolModule? FindEnabled(string id);
}
