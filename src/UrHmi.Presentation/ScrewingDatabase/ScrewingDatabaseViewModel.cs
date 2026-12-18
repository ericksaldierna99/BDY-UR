using CommunityToolkit.Mvvm.ComponentModel;
using UrHmi.Application.Tools;
using UrHmi.Tools.Abstractions;

namespace UrHmi.Presentation.ScrewingDatabase;

public sealed partial class ScrewingDatabaseViewModel : ObservableObject, IDisposable
{
    public const string ModuleId = "screwing-database";

    private int _disposed;

    public ScrewingDatabaseViewModel(IToolCatalog catalog, IToolHost host)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(host);

        var module = catalog.Discovered.FirstOrDefault(item =>
                string.Equals(item.Id, ModuleId, StringComparison.Ordinal))
            ?? catalog.FindEnabled(ModuleId);

        if (module is null)
        {
            EmptyMessage =
                "Screwing Database plugin is not loaded. Enable it with tools.enabled and place UrHmi.Tools.ScrewingDatabase.dll in the plugins directory.";
            return;
        }

        try
        {
            var viewModel = module.CreateViewModel(host);
            ActiveToolViewModel = viewModel;
            ActiveToolView = ResolveView(catalog, viewModel);
            EmptyMessage = string.Empty;
        }
        catch (Exception ex)
        {
            EmptyMessage = ex.Message;
        }
    }

    public string Title => "Screwing Database";

    [ObservableProperty]
    private object? _activeToolViewModel;

    [ObservableProperty]
    private object? _activeToolView;

    [ObservableProperty]
    private string _emptyMessage = string.Empty;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (!ReferenceEquals(ActiveToolView, ActiveToolViewModel) && ActiveToolView is IDisposable view)
        {
            view.Dispose();
        }

        if (ActiveToolViewModel is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    private static object ResolveView(IToolCatalog catalog, object viewModel)
    {
        var type = viewModel.GetType();
        foreach (var factory in catalog.Views)
        {
            if (factory.ViewModelType.IsInstanceOfType(viewModel)
                || string.Equals(factory.ViewModelType.FullName, type.FullName, StringComparison.Ordinal))
            {
                return factory.CreateView(viewModel);
            }
        }

        return viewModel;
    }
}
