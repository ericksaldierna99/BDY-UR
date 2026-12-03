using UrHmi.Domain;
using UrHmi.Domain.Process;

namespace UrHmi.Domain.Tests;

public sealed class ScrewOverlayBoardTests
{
    private static readonly ScrewLimits Limits = ScrewLimits.CreateDefault();

    [Fact]
    public void Missing_or_zero_bolt_leaves_every_screw_grey()
    {
        var board = new ScrewOverlayBoard();

        board.Apply(0, TighteningSnapshot.Unavailable(), Limits);

        Assert.All(board.Kinds, kind => Assert.Equal(ScrewOverlayKind.Pending, kind));
        Assert.Equal(0, board.CurrentScrew);
    }

    [Fact]
    public void Current_bolt_is_yellow_until_a_new_spin_result()
    {
        var board = new ScrewOverlayBoard();

        board.Apply(3, TighteningSnapshot.Unavailable(), Limits);

        Assert.Equal(ScrewOverlayKind.Current, board.Kinds[2]);
        Assert.Equal(ScrewOverlayKind.Pending, board.Kinds[0]);
        Assert.Equal(3, board.CurrentScrew);
    }

    [Fact]
    public void In_range_result_turns_the_current_screw_green()
    {
        var board = new ScrewOverlayBoard();
        board.Apply(3, TighteningSnapshot.Unavailable(), Limits);

        board.Apply(3, Sample(5, 90, 8), Limits);

        Assert.Equal(ScrewOverlayKind.Pass, board.Kinds[2]);
    }

    [Fact]
    public void Out_of_range_torque_turns_the_current_screw_red()
    {
        var board = new ScrewOverlayBoard();
        board.Apply(2, TighteningSnapshot.Unavailable(), Limits);

        board.Apply(2, Sample(50, 90, 8), Limits);

        Assert.Equal(ScrewOverlayKind.Fail, board.Kinds[1]);
    }

    [Fact]
    public void Leftover_same_result_does_not_latch_the_next_screw()
    {
        var board = new ScrewOverlayBoard();
        var first = Sample(5, 90, 8);
        board.Apply(3, TighteningSnapshot.Unavailable(), Limits);
        board.Apply(3, first, Limits);

        board.Apply(4, first, Limits);

        Assert.Equal(ScrewOverlayKind.Pass, board.Kinds[2]);
        Assert.Equal(ScrewOverlayKind.Current, board.Kinds[3]);
    }

    [Fact]
    public void New_result_on_the_next_screw_latches_independently()
    {
        var board = new ScrewOverlayBoard();
        board.Apply(3, TighteningSnapshot.Unavailable(), Limits);
        board.Apply(3, Sample(5, 90, 8), Limits);
        board.Apply(4, Sample(5, 90, 8), Limits);

        board.Apply(4, Sample(1, 10, 2), Limits);

        Assert.Equal(ScrewOverlayKind.Pass, board.Kinds[2]);
        Assert.Equal(ScrewOverlayKind.Pass, board.Kinds[3]);
    }

    [Fact]
    public void Returning_to_screw_one_after_later_screws_resets_the_board()
    {
        var board = new ScrewOverlayBoard();
        board.Apply(3, TighteningSnapshot.Unavailable(), Limits);
        board.Apply(3, Sample(5, 90, 8), Limits);

        board.Apply(1, TighteningSnapshot.Unavailable(), Limits);

        Assert.Equal(ScrewOverlayKind.Current, board.Kinds[0]);
        Assert.All(board.Kinds.Skip(1), kind => Assert.Equal(ScrewOverlayKind.Pending, kind));
    }

    [Fact]
    public void Layout_covers_seventeen_screws()
    {
        Assert.Equal(17, ScrewOverlayLayout.Count);
        var (left, top) = ScrewOverlayLayout.TopLeft(1);
        Assert.True(left >= 0);
        Assert.True(top >= 0);
        var last = ScrewOverlayLayout.TopLeft(17);
        Assert.True(last.Left < ScrewOverlayLayout.DesignWidth);
        Assert.True(last.Top < ScrewOverlayLayout.DesignHeight);
    }

    private static TighteningSnapshot Sample(double torque, double angle, double depth)
    {
        var now = DateTimeOffset.UtcNow;
        return new TighteningSnapshot(
            ChannelHealth.Disconnected(TighteningSnapshot.ChannelId),
            TimedValue<double>.Live(torque, now),
            TimedValue<double>.Live(angle, now),
            TimedValue<double>.Live(depth, now));
    }
}
