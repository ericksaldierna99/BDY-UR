using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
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
}
