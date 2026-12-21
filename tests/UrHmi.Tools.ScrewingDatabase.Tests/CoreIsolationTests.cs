namespace UrHmi.Tools.ScrewingDatabase.Tests;

public sealed class CoreIsolationTests
{
    [Fact]
    public void Core_projects_do_not_reference_the_screwing_database_plugin()
    {
        var root = FindRepoRoot();
        var coreProjects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        Assert.NotEmpty(coreProjects);

        foreach (var project in coreProjects)
        {
            var text = File.ReadAllText(project);
            Assert.DoesNotContain("UrHmi.Tools.ScrewingDatabase", text);
        }
    }

    [Fact]
    public void Log_ui_is_read_only_and_scrolls_horizontally()
    {
        var root = FindRepoRoot();
        var xaml = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase.Ui", "Views", "ScrewingDatabasePluginView.xaml"));
        var code = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase.Ui", "Views", "ScrewingDatabasePluginView.xaml.cs"));
        var cell = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase", "ScrewCellViewModel.cs"));
        var recorder = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase", "ScrewingCycleRecorder.cs"));
        var hmiJson = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "hmi.json"));
        var domainConfig = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Configuration", "HmiConfiguration.cs"));

        Assert.Contains("IsReadOnly\" Value=\"True\"", xaml, StringComparison.Ordinal);
        Assert.Contains("CanUserAddRows\" Value=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Contains("CanUserDeleteRows\" Value=\"False\"", xaml, StringComparison.Ordinal);
        Assert.Contains("HorizontalScrollBarVisibility\" Value=\"Visible\"", xaml, StringComparison.Ordinal);
        Assert.Contains("FrozenColumnCount\" Value=\"1\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Header = \"SN\"", code, StringComparison.Ordinal);
        Assert.Contains("Screw ", code, StringComparison.Ordinal);
        Assert.Contains("Screws[{index}].TorqueText", code, StringComparison.Ordinal);
        Assert.Contains("Screws[{index}].AngleText", code, StringComparison.Ordinal);
        Assert.Contains("Screws[{index}].DepthText", code, StringComparison.Ordinal);
        Assert.Contains(" Nm", cell, StringComparison.Ordinal);
        Assert.Contains(" °", cell, StringComparison.Ordinal);
        Assert.Contains(" mm", cell, StringComparison.Ordinal);
        Assert.Contains("ScrewOverlayGpbo.SuccessActive", recorder, StringComparison.Ordinal);
        Assert.Contains("ScrewOverlayGpbo.FailedActive", recorder, StringComparison.Ordinal);
        Assert.Contains("StopStationAsync", recorder, StringComparison.Ordinal);
        Assert.Contains("FailedZeros", recorder, StringComparison.Ordinal);
        Assert.DoesNotContain("DashboardViewModel", recorder, StringComparison.Ordinal);
        Assert.Contains("\"screwing-database\"", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("ScrewingDatabase", domainConfig, StringComparison.Ordinal);
        foreach (var file in Directory.GetFiles(
            Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase"),
            "*.cs",
            SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("password", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("userToken", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Plugin_lives_outside_src()
    {
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase", "UrHmi.Tools.ScrewingDatabase.csproj")));
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.ScrewingDatabase.Ui", "UrHmi.Tools.ScrewingDatabase.Ui.csproj")));
        Assert.False(File.Exists(Path.Combine(root, "src", "UrHmi.Tools.ScrewingDatabase", "UrHmi.Tools.ScrewingDatabase.csproj")));
        Assert.False(Directory.Exists(Path.Combine(root, "src", "UrHmi.Tools.ScrewingDatabase.Ui")));
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UrHmi.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate UrHmi.slnx from " + AppContext.BaseDirectory);
    }
}
