using UrHmi.Domain;
using UrHmi.Domain.Process;
using UrHmi.Tools.DataMan;

namespace UrHmi.Tools.DataMan.Tests;

public sealed class DataManViewModelTests
{
    [Fact]
    public async Task Trigger_fills_acquired_data()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            var feed = new SnapshotFeed<DataManReading>(DataManReading.Unavailable());
            var client = new FeedDataManClient(feed);
            using var sut = new DataManViewModel(new FakeHost(), DataManConfiguration.CreateDefault(), client);

            var now = DateTimeOffset.UtcNow;
            feed.Publish(new DataManReading(
                new ChannelHealth(BarcodeSnapshot.ChannelId, LinkState.Connected, now, TimeSpan.Zero, null),
                TimedValue<string>.Live("PCB-44", now)));

            await sut.TriggerCommand.ExecuteAsync(null);

            Assert.Equal("PCB-44", sut.AcquiredData);
            Assert.Equal("Read complete.", sut.CommandStatus);
            Assert.Equal("192.168.111.6", sut.HostText);
            Assert.Equal("23", sut.PortText);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
