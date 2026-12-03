using CommunityToolkit.Mvvm.ComponentModel;
using UrHmi.Domain.Process;

namespace UrHmi.Presentation.Dashboard;

public sealed partial class ScrewOverlayItem : ObservableObject
{
    public ScrewOverlayItem(int number, double left, double top)
    {
        Number = number;
        Left = left;
        Top = top;
    }

    public int Number { get; }

    public double Left { get; }

    public double Top { get; }

    [ObservableProperty]
    private ScrewOverlayKind _kind = ScrewOverlayKind.Pending;
}
