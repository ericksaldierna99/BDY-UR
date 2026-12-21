namespace UrHmi.Tools.DataMan.Tests;

public sealed class CoreIsolationTests
{
    [Fact]
    public void Core_projects_do_not_reference_the_dataman_plugin()
    {
        var root = FindRepoRoot();
        var coreProjects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        Assert.NotEmpty(coreProjects);

        foreach (var project in coreProjects)
        {
            var text = File.ReadAllText(project);
            Assert.DoesNotContain("UrHmi.Tools.DataMan", text);
        }
    }

    [Fact]
    public void Tcp_endpoint_and_protocol_live_in_plugin_config_not_core()
    {
        var root = FindRepoRoot();
        var pluginJson = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "dataman.json"));
        var hmiJson = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "hmi.json"));
        var domainConfig = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Configuration", "HmiConfiguration.cs"));
        var dashboard = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Presentation", "Dashboard", "DashboardViewModel.cs"));
        var csproj = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "UrHmi.Tools.DataMan.csproj"));

        Assert.Contains("\"host\": \"192.168.111.6\"", pluginJson, StringComparison.Ordinal);
        Assert.Contains("\"port\": 23", pluginJson, StringComparison.Ordinal);
        Assert.Contains("DM80-D2A48A", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("COM3", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("baudRate", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("COM3", hmiJson, StringComparison.Ordinal);
        Assert.Contains("\"dataman\"", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("DataMan", domainConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("TcpClient", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("System.IO.Ports", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("NativeTrigger", dashboard, StringComparison.Ordinal);
        Assert.Contains("HMI_TriggerScanner", hmiJson, StringComparison.Ordinal);
        Assert.Contains("\"key\": \"scanner.trigger\"", hmiJson, StringComparison.Ordinal);
        Assert.False(
            File.Exists(Path.Combine(root, "src", "UrHmi.Application", "Process", "ProcessBoltBarcodeScanService.cs")));
        var trigger = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "DataManScannerTrigger.cs"));
        Assert.Contains("HMI_TriggerScanner", trigger, StringComparison.Ordinal);
        Assert.Contains("TriggerAsync", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("HMI_BOLT_TRACKER", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("TRIGGER ON", trigger, StringComparison.Ordinal);
        var registration = File.ReadAllText(
            Path.Combine(root, "src", "UrHmi.App", "Composition", "ServiceRegistration.cs"));
        Assert.DoesNotContain("ProcessBoltBarcodeScanService", registration, StringComparison.Ordinal);
    }

    [Fact]
    public void Plugin_lives_outside_src()
    {
        var root = FindRepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "UrHmi.Tools.DataMan.csproj")));
        Assert.True(File.Exists(Path.Combine(root, "plugins", "UrHmi.Tools.DataMan.Ui", "UrHmi.Tools.DataMan.Ui.csproj")));
        Assert.False(File.Exists(Path.Combine(root, "src", "UrHmi.Tools.DataMan", "UrHmi.Tools.DataMan.csproj")));
        Assert.False(Directory.Exists(Path.Combine(root, "src", "UrHmi.Tools.DataMan.Ui")));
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
