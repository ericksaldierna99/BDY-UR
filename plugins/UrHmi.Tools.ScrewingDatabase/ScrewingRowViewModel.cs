using CommunityToolkit.Mvvm.ComponentModel;
using UrHmi.Domain.Process;

namespace UrHmi.Tools.ScrewingDatabase;

public sealed partial class ScrewingRowViewModel : ObservableObject
{
    public ScrewingRowViewModel(string serialNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(serialNumber);
        SerialNumber = serialNumber.Trim();
        var screws = new ScrewCellViewModel[ScrewOverlayLayout.Count];
        for (var i = 0; i < screws.Length; i++)
        {
            screws[i] = new ScrewCellViewModel();
        }

        Screws = screws;
    }

    public string SerialNumber { get; }

    public IReadOnlyList<ScrewCellViewModel> Screws { get; }

    public void RecordScrew(int number, double torqueNm, double angleDeg, double depthMm)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, Screws.Count);
        Screws[number - 1].Apply(torqueNm, angleDeg, depthMm);
    }
}
