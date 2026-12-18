using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UrHmi.Domain.Configuration;
using UrHmi.Presentation.Navigation;

namespace UrHmi.Presentation.Shell;

public sealed partial class MainViewModel : ObservableObject
{
    public const string DashboardModuleId = "dashboard";

    public MainViewModel(IEnumerable<IWorkspaceModule> modules, HmiConfiguration configuration)
    {
        Modules = new ObservableCollection<IWorkspaceModule>(
            modules.OrderBy(module => module.SortOrder));

        var initialId = configuration.SafeMode ? "settings" : DashboardModuleId;
        CurrentModule = Modules.FirstOrDefault(module => module.Id == initialId) ?? Modules.FirstOrDefault();
    }

    public ObservableCollection<IWorkspaceModule> Modules { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleDashboardFullscreenCommand))]
    private IWorkspaceModule? _currentModule;

    [ObservableProperty]
    private object? _currentViewModel;

    [ObservableProperty]
    private bool _isDashboardFullscreen;

    [RelayCommand]
    private void Navigate(IWorkspaceModule? module)
    {
        if (module is null)
        {
            return;
        }

        CurrentModule = module;
    }

    [RelayCommand(CanExecute = nameof(CanToggleDashboardFullscreen))]
    private void ToggleDashboardFullscreen()
    {
        if (!CanToggleDashboardFullscreen())
        {
            return;
        }

        IsDashboardFullscreen = !IsDashboardFullscreen;
    }

    private bool CanToggleDashboardFullscreen() =>
        string.Equals(CurrentModule?.Id, DashboardModuleId, StringComparison.Ordinal);

    partial void OnCurrentViewModelChanging(object? value)
    {
        if (_currentViewModel is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    partial void OnCurrentModuleChanged(IWorkspaceModule? value)
    {
        if (!CanToggleDashboardFullscreen())
        {
            IsDashboardFullscreen = false;
        }

        CurrentViewModel = value?.CreateViewModel();
    }
}
