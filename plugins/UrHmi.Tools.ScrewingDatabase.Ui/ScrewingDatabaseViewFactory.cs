using UrHmi.Tools.Abstractions;
using UrHmi.Tools.ScrewingDatabase;
using UrHmi.Tools.ScrewingDatabase.Ui.Views;

namespace UrHmi.Tools.ScrewingDatabase.Ui;

public sealed class ScrewingDatabaseViewFactory : IToolViewFactory
{
    public Type ViewModelType => typeof(ScrewingDatabaseViewModel);

    public Type ViewType => typeof(ScrewingDatabasePluginView);

    public object CreateView(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var view = new ScrewingDatabasePluginView();
        view.Attach(viewModel);
        return view;
    }
}
