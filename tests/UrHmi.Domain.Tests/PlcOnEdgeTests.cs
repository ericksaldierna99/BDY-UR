using UrHmi.Domain.Plc;

namespace UrHmi.Domain.Tests;

public sealed class PlcOnEdgeTests
{
    [Theory]
    [InlineData(null, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public void Bool_rising_needs_an_observed_off(bool? previous, bool current, bool expected)
    {
        Assert.Equal(expected, PlcOnEdge.IsRising(previous, current));
    }

    [Theory]
    [InlineData(null, 1, false)]
    [InlineData(0, 1, true)]
    [InlineData(0, 0, false)]
    [InlineData(1, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 2, true)]
    public void Dint_nonzero_is_on(int? previous, int current, bool expected)
    {
        Assert.Equal(expected, PlcOnEdge.IsRising(previous, current));
    }

    [Fact]
    public void String_true_and_one_are_on()
    {
        Assert.True(PlcOnEdge.IsOn("true"));
        Assert.True(PlcOnEdge.IsOn("1"));
        Assert.False(PlcOnEdge.IsOn("false"));
        Assert.False(PlcOnEdge.IsOn("0"));
        Assert.True(PlcOnEdge.IsRising("false", "true"));
        Assert.True(PlcOnEdge.IsRising("0", "1"));
    }
}
