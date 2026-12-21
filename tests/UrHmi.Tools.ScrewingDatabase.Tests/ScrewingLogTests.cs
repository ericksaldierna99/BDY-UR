using UrHmi.Domain.Process;
using UrHmi.Tools.ScrewingDatabase;

namespace UrHmi.Tools.ScrewingDatabase.Tests;

public sealed class ScrewingLogTests
{
    [Fact]
    public void One_row_per_serial_with_seventeen_screw_cells()
    {
        var log = new ScrewingLog();

        var first = log.RecordScrew("S44226-07A02EA7E-E4", 1, 1.82, 720, 4.12);
        var same = log.RecordScrew("S44226-07A02EA7E-E4", 2, 1.79, 715, 4.08);
        var second = log.RecordScrew("S40726-07A02121C-AA", 1, 1.77, 710, 4.05);

        Assert.Same(first, same);
        Assert.Equal(2, log.Rows.Count);
        Assert.Equal("S44226-07A02EA7E-E4", log.Rows[0].SerialNumber);
        Assert.Equal("S40726-07A02121C-AA", log.Rows[1].SerialNumber);
        Assert.Equal(ScrewOverlayLayout.Count, first.Screws.Count);
        Assert.Equal(17, first.Screws.Count);
        Assert.Equal("1.82 Nm", first.Screws[0].TorqueText);
        Assert.Equal("720 °", first.Screws[0].AngleText);
        Assert.Equal("4.12 mm", first.Screws[0].DepthText);
        Assert.Equal("1.79 Nm", first.Screws[1].TorqueText);
        Assert.Equal(string.Empty, first.Screws[16].TorqueText);
        Assert.Equal("1.77 Nm", second.Screws[0].TorqueText);
    }

    [Fact]
    public void EnsureRow_is_sample_capable_before_any_screw()
    {
        var log = new ScrewingLog();

        var row = log.EnsureRow("SN-EMPTY");

        Assert.Same(row, Assert.Single(log.Rows));
        Assert.All(row.Screws, cell => Assert.False(cell.HasResult));
    }

    [Fact]
    public void SeedTestRow_adds_one_row_named_TEST_with_seventeen_random_screws()
    {
        var log = new ScrewingLog();

        var row = log.SeedTestRow(new Random(1));
        var again = log.SeedTestRow(new Random(2));

        Assert.Same(row, again);
        Assert.Same(row, Assert.Single(log.Rows));
        Assert.Equal("TEST", row.SerialNumber);
        Assert.Equal(ScrewingLog.SampleSerialNumber, row.SerialNumber);
        Assert.Equal(17, row.Screws.Count);
        Assert.All(row.Screws, cell =>
        {
            Assert.True(cell.HasResult);
            Assert.EndsWith(" Nm", cell.TorqueText);
            Assert.EndsWith(" °", cell.AngleText);
            Assert.EndsWith(" mm", cell.DepthText);
        });
        Assert.NotEqual(row.Screws[0].TorqueText, row.Screws[1].TorqueText);
    }

    [Fact]
    public void ReadTorqueAndAngle_returns_saved_cells_and_zeros_for_the_rest()
    {
        var log = new ScrewingLog();
        log.RecordScrew("SN-1", 1, 5.4, 83.1, 3.82);
        log.RecordScrew("SN-1", 17, 4.68, 217.2, 13.74);

        var values = log.ReadTorqueAndAngle("SN-1");

        Assert.Equal(17, values.Count);
        Assert.Equal((5.4, 83.1), values[0]);
        Assert.Equal((0d, 0d), values[1]);
        Assert.Equal((4.68, 217.2), values[16]);
        Assert.All(log.ReadTorqueAndAngle("missing"), pair => Assert.Equal((0d, 0d), pair));
    }
}
