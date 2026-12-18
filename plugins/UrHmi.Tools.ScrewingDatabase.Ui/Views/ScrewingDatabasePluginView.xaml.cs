using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using UrHmi.Tools.ScrewingDatabase;

namespace UrHmi.Tools.ScrewingDatabase.Ui.Views;

public partial class ScrewingDatabasePluginView : UserControl
{
    private object? _tool;

    public ScrewingDatabasePluginView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        BuildColumns();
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

    private void BuildColumns()
    {
        LogGrid.Columns.Clear();
        LogGrid.Columns.Add(new DataGridTextColumn
        {
            Header = "SN",
            Binding = new Binding(nameof(ScrewingRowViewModel.SerialNumber))
            {
                Mode = BindingMode.OneWay
            },
            MinWidth = 188,
            Width = new DataGridLength(220),
            IsReadOnly = true
        });

        for (var i = 0; i < ScrewingDatabaseToolModule.ScrewCount; i++)
        {
            LogGrid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Screw " + (i + 1),
                CellTemplate = CreateScrewCellTemplate(i),
                MinWidth = 108,
                Width = new DataGridLength(120),
                IsReadOnly = true
            });
        }
    }

    private static DataTemplate CreateScrewCellTemplate(int index)
    {
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        stack.SetValue(StackPanel.MarginProperty, new Thickness(0));

        var torque = new FrameworkElementFactory(typeof(TextBlock));
        torque.SetBinding(TextBlock.TextProperty, new Binding($"Screws[{index}].TorqueText")
        {
            Mode = BindingMode.OneWay
        });
        torque.SetValue(TextBlock.FontSizeProperty, 12.0);
        torque.SetValue(TextBlock.ForegroundProperty, new DynamicResourceExtension("Brush.Text"));

        var angle = new FrameworkElementFactory(typeof(TextBlock));
        angle.SetBinding(TextBlock.TextProperty, new Binding($"Screws[{index}].AngleText")
        {
            Mode = BindingMode.OneWay
        });
        angle.SetValue(TextBlock.FontSizeProperty, 11.0);
        angle.SetValue(TextBlock.ForegroundProperty, new DynamicResourceExtension("Brush.Muted"));

        var depth = new FrameworkElementFactory(typeof(TextBlock));
        depth.SetBinding(TextBlock.TextProperty, new Binding($"Screws[{index}].DepthText")
        {
            Mode = BindingMode.OneWay
        });
        depth.SetValue(TextBlock.FontSizeProperty, 11.0);
        depth.SetValue(TextBlock.ForegroundProperty, new DynamicResourceExtension("Brush.Muted"));

        stack.AppendChild(torque);
        stack.AppendChild(angle);
        stack.AppendChild(depth);

        return new DataTemplate { VisualTree = stack };
    }
}
