using UrHmi.Domain.Process;
using UrHmi.Domain.Robot;

namespace UrHmi.Presentation.Tests;

public sealed class HmiShellScaleTests
{
    [Fact]
    public void Shell_viewbox_scales_1280x720_design_to_1920x1080()
    {
        var root = FindRepoRoot();
        var xaml = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "MainWindow.xaml"));
        var scale = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "HmiShellScale.cs"));
        var code = File.ReadAllText(Path.Combine(root, "src", "UrHmi.App", "MainWindow.xaml.cs"));

        Assert.Contains("<Viewbox Stretch=\"Uniform\">", xaml, StringComparison.Ordinal);
        Assert.Contains("HmiShellScale.DesignWidth", xaml, StringComparison.Ordinal);
        Assert.Contains("HmiShellScale.DesignHeight", xaml, StringComparison.Ordinal);
        Assert.Contains("HmiShellScale.TargetWidth", xaml, StringComparison.Ordinal);
        Assert.Contains("HmiShellScale.TargetHeight", xaml, StringComparison.Ordinal);
        Assert.Contains("ApplyWindowSize(this)", code, StringComparison.Ordinal);
        Assert.Contains("DesignWidth = 1280", scale, StringComparison.Ordinal);
        Assert.Contains("DesignHeight = 720", scale, StringComparison.Ordinal);
        Assert.Contains("TargetWidth = 1920", scale, StringComparison.Ordinal);
        Assert.Contains("TargetHeight = 1080", scale, StringComparison.Ordinal);
        Assert.Contains("SystemParameters.WorkArea", scale, StringComparison.Ordinal);
        Assert.Contains("EnterFullscreen", scale, StringComparison.Ordinal);
        Assert.Contains("ExitFullscreen", scale, StringComparison.Ordinal);
        Assert.Contains("WindowStyle.None", scale, StringComparison.Ordinal);
        Assert.Contains("OnNavMouseDoubleClick", xaml, StringComparison.Ordinal);
        Assert.Contains("OnNavMouseDoubleClick", code, StringComparison.Ordinal);
        Assert.Contains("ToggleDashboardFullscreenCommand", code, StringComparison.Ordinal);
        Assert.Contains("DashboardModuleId", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Key.Escape", code, StringComparison.Ordinal);
        Assert.DoesNotContain("SETUP_INPUTS", scale, StringComparison.Ordinal);
    }

    [Fact]
    public void Bolt_labels_use_compact_fonts_on_the_15_6_shell()
    {
        var root = FindRepoRoot();
        var styles = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Ui", "Themes", "Industrial.xaml"));
        var dashboard = File.ReadAllText(Path.Combine(root, "src", "UrHmi.Ui", "Views", "DashboardView.xaml"));

        var overlayTitle = SliceStyle(styles, "OverlayTitleStyle");
        var stationStatus = SliceStyle(styles, "StationStatusValueStyle");

        Assert.Contains("FontSize\" Value=\"16\"", overlayTitle, StringComparison.Ordinal);
        Assert.DoesNotContain("FontSize\" Value=\"28\"", overlayTitle, StringComparison.Ordinal);
        Assert.Contains("TextWrapping\" Value=\"Wrap\"", overlayTitle, StringComparison.Ordinal);
        Assert.Contains("FontSize\" Value=\"22\"", stationStatus, StringComparison.Ordinal);
        Assert.Contains("StationStatusValueStyle", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("FontSize=\"56\"", dashboard, StringComparison.Ordinal);
        Assert.Contains("DockPanel.Dock=\"Top\"", dashboard, StringComparison.Ordinal);
        Assert.Contains("{Binding ScrewTitleText}", dashboard, StringComparison.Ordinal);
        Assert.Contains("{Binding StationStatusText}", dashboard, StringComparison.Ordinal);
        var serialValue = SliceStyle(styles, "OverlaySerialValueStyle");
        Assert.Contains("FontSize\" Value=\"12\"", serialValue, StringComparison.Ordinal);
        Assert.DoesNotContain("FontSize\" Value=\"22\"", serialValue, StringComparison.Ordinal);
        Assert.Contains("OverlaySerialValueStyle", dashboard, StringComparison.Ordinal);
        Assert.Contains("{Binding SerialNumberText}", dashboard, StringComparison.Ordinal);
        var serialBinding = dashboard.Substring(
            dashboard.IndexOf("{Binding SerialNumberText}", StringComparison.Ordinal) - 80,
            160);
        Assert.Contains("OverlaySerialValueStyle", serialBinding, StringComparison.Ordinal);
        Assert.DoesNotContain("OverlayMetricValueStyle", serialBinding, StringComparison.Ordinal);
    }

    [Fact]
    public void Scale_does_not_change_gpbo_bit_mapping()
    {
        Assert.Equal(2, ScrewOverlayGpbo.SuccessBit);
        Assert.Equal(3, ScrewOverlayGpbo.FailedBit);
        Assert.Equal("output_bit_registers0_to_31", DefaultRtdeOutputs.OutputBitRegisters0To31);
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

    private static string SliceStyle(string xaml, string key)
    {
        var start = xaml.IndexOf($"x:Key=\"{key}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "Missing style " + key);
        var end = xaml.IndexOf("</Style>", start, StringComparison.Ordinal);
        Assert.True(end > start, "Unclosed style " + key);
        return xaml[start..end];
    }
}
