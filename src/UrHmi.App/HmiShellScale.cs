using System.Windows;

namespace UrHmi.App;

/// <summary>
/// Root scale for a 15.6" 1920×1080 panel. Existing pages stay at the 1280×720
/// design size; a Viewbox scales the whole shell to the window. The window is
/// capped at 1920×1080 DIP so it does not demand a larger desktop.
/// </summary>
public static class HmiShellScale
{
    public const double DesignWidth = 1280;

    public const double DesignHeight = 720;

    public const double TargetWidth = 1920;

    public const double TargetHeight = 1080;

    public static void ApplyWindowSize(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        var work = SystemParameters.WorkArea;
        var width = Math.Min(work.Width, TargetWidth);
        var height = Math.Min(work.Height, TargetHeight);
        window.MaxWidth = TargetWidth;
        window.MaxHeight = TargetHeight;
        window.Width = width;
        window.Height = height;
    }

    public static void EnterFullscreen(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        window.MaxWidth = double.PositiveInfinity;
        window.MaxHeight = double.PositiveInfinity;
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.NoResize;
        window.WindowState = WindowState.Maximized;
    }

    public static void ExitFullscreen(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        window.WindowState = WindowState.Normal;
        window.WindowStyle = WindowStyle.SingleBorderWindow;
        window.ResizeMode = ResizeMode.CanResize;
        ApplyWindowSize(window);
    }
}
