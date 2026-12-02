using UrHmi.Domain.Plc;

namespace UrHmi.Domain.Tests;

public sealed class StationTrackerTests
{
    [Theory]
    [InlineData(0, "Ready to start")]
    [InlineData(1, "Waiting on unit")]
    [InlineData(2, "Taking Image")]
    [InlineData(3, "Picking Bolt")]
    [InlineData(4, "Moving to Bolt")]
    [InlineData(5, "Driving")]
    [InlineData(6, "Cycle Complete")]
    public void Known_codes_use_station_labels(int code, string expected)
    {
        Assert.Equal(expected, StationTracker.Format(code));
        Assert.Equal(expected, StationTracker.Format((short)code));
    }

    [Fact]
    public void Unknown_code_shows_the_number()
    {
        Assert.Equal("7", StationTracker.Format(7));
        Assert.Equal("-1", StationTracker.Format(-1));
    }

    [Fact]
    public void Missing_value_is_an_em_dash()
    {
        Assert.Equal("—", StationTracker.Format(null));
        Assert.Equal("—", StationTracker.Format(true));
    }
}
