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
    public void Serial_port_and_protocol_live_in_plugin_config_not_core()
    {
        var root = FindRepoRoot();
        var pluginJson = File.ReadAllText(Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "dataman.json"));
        var hmiJson = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "hmi.json"));
        var domainConfig = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Domain", "Configuration", "HmiConfiguration.cs"));
        var dashboard = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Presentation", "Dashboard", "DashboardViewModel.cs"));

        Assert.Contains("\"portName\": \"COM3\"", pluginJson, StringComparison.Ordinal);
        Assert.Contains("DM80-D2A48A", pluginJson, StringComparison.Ordinal);
        Assert.Contains("baudRate", pluginJson, StringComparison.Ordinal);
        Assert.DoesNotContain("COM3", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("baudRate", hmiJson, StringComparison.Ordinal);
        Assert.DoesNotContain("DataMan", domainConfig, StringComparison.Ordinal);
        Assert.DoesNotContain("SerialPort", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("NativeTrigger", dashboard, StringComparison.Ordinal);
    }

    [Fact]
    public void Plugin_copies_the_windows_serial_runtime()
    {
        var root = FindRepoRoot();
        var csproj = File.ReadAllText(
            Path.Combine(root, "plugins", "UrHmi.Tools.DataMan", "UrHmi.Tools.DataMan.csproj"));

        Assert.Contains(@"runtimes\win\lib\net*\System.IO.Ports.dll", csproj, StringComparison.Ordinal);
        Assert.Contains(@"runtimes\**\*.*", csproj, StringComparison.Ordinal);
        Assert.Contains(@"Remove=""$(TargetDir)System.IO.Ports.dll""", csproj, StringComparison.Ordinal);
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
