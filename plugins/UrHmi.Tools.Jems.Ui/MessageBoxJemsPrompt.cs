using System.Windows;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Ui;

/// <summary>Plain WPF MessageBox with the message only. No custom window.</summary>
internal sealed class MessageBoxJemsPrompt : IJemsPrompt
{
    public void Show(string message) => MessageBox.Show(message);
}
