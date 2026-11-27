using TahoeCompanion.Core;
using Xunit;

public class HotkeyTests
{
    [Fact]
    public void ParsesCtrlF9()
    {
        Assert.True(Hotkey.TryParse("Ctrl+F9", out var k));
        Assert.True(k.Ctrl);
        Assert.False(k.Shift);
        Assert.Equal(0x78, k.VirtualKey);
        Assert.Equal("Ctrl+F9", k.ToString());
    }

    [Fact]
    public void RejectsGarbage()
    {
        Assert.False(Hotkey.TryParse("Ctrl+", out _));
        Assert.False(Hotkey.TryParse("", out _));
    }
}
