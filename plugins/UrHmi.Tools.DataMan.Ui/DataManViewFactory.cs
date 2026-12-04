using UrHmi.Tools.Abstractions;
using UrHmi.Tools.DataMan.Ui.Views;

namespace UrHmi.Tools.DataMan.Ui;

public sealed class DataManViewFactory : IToolViewFactory
{
    public Type ViewModelType => typeof(DataManViewModel);

    public Type ViewType => typeof(DataManView);

    public object CreateView(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        return new DataManView { DataContext = viewModel };
    }
}
