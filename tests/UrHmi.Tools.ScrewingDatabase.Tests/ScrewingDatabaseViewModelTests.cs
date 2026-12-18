using UrHmi.Tools.ScrewingDatabase;

namespace UrHmi.Tools.ScrewingDatabase.Tests;

public sealed class ScrewingDatabaseViewModelTests
{
    [Fact]
    public void Empty_log_can_receive_rows()
    {
        var log = new ScrewingLog();
        using var vm = new ScrewingDatabaseViewModel(log);

        Assert.Empty(vm.Rows);
        log.RecordScrew("SN-A", 17, 1.80, 717, 4.09);

        var row = Assert.Single(vm.Rows);
        Assert.Equal("SN-A", row.SerialNumber);
        Assert.Equal("1.80 Nm", row.Screws[16].TorqueText);
        Assert.Contains("Torque (Nm)", vm.Caption, StringComparison.Ordinal);
        Assert.Contains("Angle (°)", vm.Caption, StringComparison.Ordinal);
        Assert.Contains("Final Insertion Depth (mm)", vm.Caption, StringComparison.Ordinal);
    }
}
