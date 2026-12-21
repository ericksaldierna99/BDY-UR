using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using UrHmi.Presentation.Navigation;
using UrHmi.Presentation.Shell;

namespace UrHmi.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        HmiShellScale.ApplyWindowSize(this);
        DataContext = viewModel;
        viewModel.PropertyChanged += OnShellPropertyChanged;
    }

    private void OnNavMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        if (FindNavModule(e.OriginalSource) is not { } module
            || !string.Equals(module.Id, MainViewModel.DashboardModuleId, StringComparison.Ordinal))
        {
            return;
        }

        if (!vm.ToggleDashboardFullscreenCommand.CanExecute(null))
        {
            return;
        }

        vm.ToggleDashboardFullscreenCommand.Execute(null);
        e.Handled = true;
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.IsDashboardFullscreen)
            || DataContext is not MainViewModel vm)
        {
            return;
        }

        if (vm.IsDashboardFullscreen)
        {
            HmiShellScale.EnterFullscreen(this);
        }
        else
        {
            HmiShellScale.ExitFullscreen(this);
        }
    }

    private static IWorkspaceModule? FindNavModule(object? source)
    {
        for (var current = source as DependencyObject;
             current is not null;
             current = VisualTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement { DataContext: IWorkspaceModule module })
            {
                return module;
            }
        }

        return null;
    }
}
