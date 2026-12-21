using Microsoft.Extensions.Hosting;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tools;

/// <summary>
/// Attaches catalog barcode/tightening telemetry to <see cref="IToolHost"/> after
/// plugins load, then lets enabled modules subscribe without opening a workspace.
/// </summary>
public sealed class ToolPluginHostBinder : IHostedService
{
    public ToolPluginHostBinder(IToolHost host, IToolCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(catalog);

        host.AttachTelemetry(catalog.Barcode, catalog.Tightening);
        host.AttachScrewing(catalog.Screwing);
        foreach (var module in catalog.Enabled)
        {
            module.AttachHost(host);
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
