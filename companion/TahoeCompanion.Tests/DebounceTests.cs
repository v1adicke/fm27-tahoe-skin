using TahoeCompanion.Core;
using Xunit;

public class DebounceTests
{
    [Fact]
    public void DoesNotFireBeforeQuietPeriod()
    {
        long now = 1000;
        var d = new Debounce(300, () => now);
        d.Trigger();
        now = 1200;
        Assert.False(d.ShouldFire());
    }

    [Fact]
    public void FiresOnceAfterQuietPeriod()
    {
        long now = 1000;
        var d = new Debounce(300, () => now);
        d.Trigger();
        now = 1400;
        Assert.True(d.ShouldFire());
        Assert.False(d.ShouldFire());
    }

    [Fact]
    public void RetriggerResetsTimer()
    {
        long now = 1000;
        var d = new Debounce(300, () => now);
        d.Trigger();
        now = 1250; d.Trigger();
        now = 1400;
        Assert.False(d.ShouldFire());
        now = 1600;
        Assert.True(d.ShouldFire());
    }

    [Fact]
    public void NothingPendingByDefault()
    {
        var d = new Debounce(300, () => 5000);
        Assert.False(d.ShouldFire());
    }
}
