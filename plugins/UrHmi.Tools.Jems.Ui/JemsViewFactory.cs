using UrHmi.Tools.Abstractions;
using UrHmi.Tools.Jems;
using UrHmi.Tools.Jems.Ui.Views;

namespace UrHmi.Tools.Jems.Ui;

public sealed class JemsViewFactory : IToolViewFactory
{
    public Type ViewModelType => typeof(JemsViewModel);

    public Type ViewType => typeof(JemsPluginView);

    public object CreateView(object viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        var view = new JemsPluginView();
        view.Attach(viewModel);
        return view;
    }
}
