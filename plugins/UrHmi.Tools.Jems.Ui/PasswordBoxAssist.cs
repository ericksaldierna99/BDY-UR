using System.Windows;
using System.Windows.Controls;

namespace UrHmi.Tools.Jems.Ui;

/// <summary>
/// One-way Password onto a WPF PasswordBox. Does not write back. Do not log the value.
/// </summary>
public static class PasswordBoxAssist
{
    public static readonly DependencyProperty BoundPasswordProperty = DependencyProperty.RegisterAttached(
        "BoundPassword",
        typeof(string),
        typeof(PasswordBoxAssist),
        new PropertyMetadata(string.Empty, OnBoundPasswordChanged));

    public static string GetBoundPassword(DependencyObject obj) =>
        (string)obj.GetValue(BoundPasswordProperty);

    public static void SetBoundPassword(DependencyObject obj, string value) =>
        obj.SetValue(BoundPasswordProperty, value ?? string.Empty);

    private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box)
        {
            return;
        }

        var next = e.NewValue as string ?? string.Empty;
        if (box.Password != next)
        {
            box.Password = next;
        }
    }
}
