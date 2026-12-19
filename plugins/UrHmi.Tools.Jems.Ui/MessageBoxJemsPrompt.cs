using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Ui;

/// <summary>Plain WPF MessageBox with the message only. Large red window for station not-ready.</summary>
internal sealed class MessageBoxJemsPrompt : IJemsPrompt
{
    public void Show(string message)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            MessageBox.Show(message);
            return;
        }

        dispatcher.Invoke(() => MessageBox.Show(message));
    }

    public void ShowUnitNotReady()
    {
        void ShowCore()
        {
            var window = new UnitNotReadyWindow(JemsViewModel.StationNotReadyPopup);
            if (Application.Current?.MainWindow is { IsLoaded: true } main)
            {
                window.Owner = main;
            }

            window.Show();
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            ShowCore();
            return;
        }

        dispatcher.Invoke(ShowCore);
    }
}

internal sealed class UnitNotReadyWindow : Window
{
    public UnitNotReadyWindow(string message)
    {
        Title = message;
        Width = 900;
        Height = 360;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        Background = new SolidColorBrush(Color.FromRgb(0xE8, 0x5D, 0x4C));

        var ok = new Button
        {
            Content = "OK",
            FontSize = 22,
            Padding = new Thickness(32, 10, 32, 10),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 24, 0, 0)
        };
        DockPanel.SetDock(ok, Dock.Bottom);
        ok.Click += (_, _) => Close();

        var root = new DockPanel { Margin = new Thickness(32) };
        root.Children.Add(ok);
        root.Children.Add(new TextBlock
        {
            Text = message,
            FontSize = 40,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        Content = root;
    }
}
