using System.Windows;
using System.Windows.Controls;
using UrHmi.Tools.Jems;

namespace UrHmi.Tools.Jems.Ui.Views;

public partial class JemsPluginView : UserControl
{
    private object? _tool;

    public JemsPluginView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
    }

    internal void Attach(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _tool = viewModel;
        DataContext = viewModel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => RestoreToolContext();

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_tool is null && e.NewValue is not null)
        {
            _tool = e.NewValue;
            return;
        }

        RestoreToolContext();
    }

    private void RestoreToolContext()
    {
        if (_tool is not null && !ReferenceEquals(DataContext, _tool))
        {
            DataContext = _tool;
        }
    }

    private void GetInfo_OnClick(object sender, RoutedEventArgs e)
    {
        RestoreToolContext();
        TestSnBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        var sn = TestSnBox.Text ?? string.Empty;
        if (_tool is IJemsGetInfo fromTool)
        {
            _ = fromTool.RunGetInfoAsync(sn);
            return;
        }

        if (DataContext is IJemsGetInfo fromContext)
        {
            _ = fromContext.RunGetInfoAsync(sn);
        }
    }
}
