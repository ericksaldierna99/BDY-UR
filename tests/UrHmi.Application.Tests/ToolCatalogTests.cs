using UrHmi.Application.Tools;
using UrHmi.Domain.Configuration;
using UrHmi.Domain.Process;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Application.Tests;

public sealed class ToolCatalogTests
{
    [Fact]
    public void Enabled_filters_discovered_modules_by_configuration()
    {
        var catalog = new ToolCatalog(
            [new FakeTool("alpha", "Alpha"), new FakeTool("beta", "Beta")],
            new ToolsConfiguration("beta", ["beta"]));

        Assert.Equal(2, catalog.Discovered.Count);
        var enabled = Assert.Single(catalog.Enabled);
        Assert.Equal("beta", enabled.Id);
        Assert.Equal("beta", catalog.Selected?.Id);
    }

    [Fact]
    public void Unknown_selected_id_does_not_throw()
    {
        var catalog = new ToolCatalog(
            [new FakeTool("alpha", "Alpha")],
            new ToolsConfiguration("missing", ["missing"]));

        Assert.Empty(catalog.Enabled);
        Assert.Null(catalog.Selected);
        Assert.Null(catalog.FindEnabled("alpha"));
    }

    [Fact]
    public void Empty_enabled_list_exposes_no_modules()
    {
        var catalog = new ToolCatalog(
            [new FakeTool("alpha", "Alpha")],
            new ToolsConfiguration(null, []));

        Assert.Empty(catalog.Enabled);
        Assert.Null(catalog.Selected);
    }

    [Fact]
    public void Views_are_kept_for_the_shell_to_resolve()
    {
        var factory = new FakeViewFactory();
        var catalog = new ToolCatalog(
            [new FakeTool("alpha", "Alpha")],
            new ToolsConfiguration("alpha", ["alpha"]),
            [factory]);

        Assert.Same(factory, Assert.Single(catalog.Views));
    }

    [Fact]
    public void Enabled_modules_are_activated_and_tightening_is_null_without_a_plugin()
    {
        var tool = new FakeTool("alpha", "Alpha");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("alpha", ["alpha"]));

        Assert.Equal(1, tool.ActivateCalls);
        Assert.Same(NullTighteningTelemetry.Instance, catalog.Tightening);
        Assert.Same(NullBarcodeTelemetry.Instance, catalog.Barcode);
        Assert.Same(NullScrewingMeasurements.Instance, catalog.Screwing);
    }

    [Fact]
    public void Enabled_tightening_module_is_exposed_without_naming_screwdriver()
    {
        var tool = new FakeTightening("cell-tool");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("cell-tool", ["cell-tool"]));

        Assert.Same(tool, catalog.Tightening);
        Assert.Equal(1, tool.ActivateCalls);
    }

    [Fact]
    public void Enabled_barcode_module_is_exposed_without_naming_dataman()
    {
        var tool = new FakeBarcode("cell-scanner");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("cell-scanner", ["cell-scanner"]));

        Assert.Same(tool, catalog.Barcode);
        Assert.Equal(1, tool.ActivateCalls);
        Assert.Same(NullTighteningTelemetry.Instance, catalog.Tightening);
        Assert.Same(NullScrewingMeasurements.Instance, catalog.Screwing);
    }

    [Fact]
    public void Enabled_screwing_module_is_exposed_without_naming_the_plugin()
    {
        var tool = new FakeScrewing("cell-log");
        var catalog = new ToolCatalog(
            [tool],
            new ToolsConfiguration("cell-log", ["cell-log"]));

        Assert.Same(tool, catalog.Screwing);
        Assert.Equal(1, tool.ActivateCalls);
    }

    [Fact]
    public void Catalog_does_not_depend_on_a_screwdriver_type()
    {
        var application = typeof(ToolCatalog).Assembly;
        Assert.DoesNotContain(
            application.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.Screwdriver");
        Assert.Null(application.GetType("UrHmi.Tools.Screwdriver.ScrewdriverToolModule"));
        Assert.DoesNotContain(
            application.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.DataMan");
        Assert.Null(application.GetType("UrHmi.Tools.DataMan.DataManToolModule"));
        Assert.DoesNotContain(
            application.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.Jems");
        Assert.DoesNotContain(
            application.GetReferencedAssemblies(),
            name => name.Name is "UrHmi.Tools.ScrewingDatabase");
        Assert.Null(application.GetType("UrHmi.Tools.ScrewingDatabase.ScrewingDatabaseToolModule"));
    }

    private sealed class FakeTool : IToolModule
    {
        public FakeTool(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        public string Id { get; }

        public string DisplayName { get; }

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int ActivateCalls { get; private set; }

        public object CreateViewModel(IToolHost host) => new object();

        public void Activate() => ActivateCalls++;
    }

    private sealed class FakeTightening : IToolModule, ITighteningTelemetry
    {
        public FakeTightening(string id) => Id = id;

        public string Id { get; }

        public string DisplayName => Id;

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int ActivateCalls { get; private set; }

        public TighteningSnapshot Current => TighteningSnapshot.Unavailable();

        public IObservable<TighteningSnapshot> Snapshots => NullTighteningTelemetry.Instance.Snapshots;

        public object CreateViewModel(IToolHost host) => new object();

        public void Activate() => ActivateCalls++;
    }

    private sealed class FakeBarcode : IToolModule, IBarcodeTelemetry
    {
        public FakeBarcode(string id) => Id = id;

        public string Id { get; }

        public string DisplayName => Id;

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int ActivateCalls { get; private set; }

        public BarcodeSnapshot Current => BarcodeSnapshot.Unavailable();

        public IObservable<BarcodeSnapshot> Snapshots => NullBarcodeTelemetry.Instance.Snapshots;

        public string Host => string.Empty;

        public int Port => 23;

        public string Model => "DM80-D2A48A";

        public void ApplyEndpoint(string host, int port)
        {
        }

        public Task TriggerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public object CreateViewModel(IToolHost host) => new object();

        public void Activate() => ActivateCalls++;
    }

    private sealed class FakeScrewing : IToolModule, IScrewingMeasurements
    {
        public FakeScrewing(string id) => Id = id;

        public string Id { get; }

        public string DisplayName => Id;

        public IReadOnlyList<string> RequiredPlcTags => [];

        public int ActivateCalls { get; private set; }

        public IReadOnlyList<(double TorqueNm, double AngleDeg)> ReadTorqueAndAngle(string serialNumber)
        {
            _ = serialNumber;
            return [];
        }

        public object CreateViewModel(IToolHost host) => new object();

        public void Activate() => ActivateCalls++;
    }

    private sealed class FakeViewFactory : IToolViewFactory
    {
        public Type ViewModelType => typeof(object);

        public Type ViewType => typeof(object);

        public object CreateView(object viewModel) => viewModel;
    }
}
