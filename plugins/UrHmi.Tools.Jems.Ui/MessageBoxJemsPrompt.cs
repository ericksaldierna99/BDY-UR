using System.Windows;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Ui;

/// <summary>Plain WPF MessageBox with the message only. No custom window.</summary>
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
}
