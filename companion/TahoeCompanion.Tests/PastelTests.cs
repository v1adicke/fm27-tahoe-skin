using System;
using TahoeCompanion.Core;
using Xunit;

public class PastelTests
{
    private static double HueDiff(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    [Fact]
    public void GreyStaysGrey()
    {
        var r = Pastel.Apply(new Rgb(128, 128, 128), PastelProfile.Light);
        var (l, c, _) = Oklch.FromRgb(r);
        Assert.True(c < 0.01);
        Assert.True(l >= 0.78 - 0.01);
    }

    [Fact]
    public void RedBecomesPastelInLight()
    {
        var src = new Rgb(0xC8, 0x10, 0x2E);
        var (l0, c0, h0) = Oklch.FromRgb(src);
        var r = Pastel.Apply(src, PastelProfile.Light);
        var (l, c, h) = Oklch.FromRgb(r);
        Assert.True(l >= 0.78 - 0.01, $"L={l}");
        Assert.True(HueDiff(h, h0) <= 3, $"hue {h0}->{h}");
        Assert.True(c < c0, "chroma should drop");
    }

    [Fact]
    public void RedIsMutedInDark()
    {
        var r = Pastel.Apply(new Rgb(0xC8, 0x10, 0x2E), PastelProfile.Dark);
        var (l, c, _) = Oklch.FromRgb(r);
        Assert.InRange(l, 0.38 - 0.01, 0.50 + 0.01);
        var (_, c0, _) = Oklch.FromRgb(new Rgb(0xC8, 0x10, 0x2E));
        Assert.InRange(c / c0, 0.40, 0.70);
    }

    [Fact]
    public void WhiteAndBlackRoundTrip()
    {
        foreach (var px in new[] { new Rgb(255, 255, 255), new Rgb(0, 0, 0), new Rgb(10, 200, 30) })
        {
            var (l, c, h) = Oklch.FromRgb(px);
            var back = Oklch.ToRgb(l, c, h);
            Assert.InRange(Math.Abs(back.R - px.R), 0, 1);
            Assert.InRange(Math.Abs(back.G - px.G), 0, 1);
            Assert.InRange(Math.Abs(back.B - px.B), 0, 1);
        }
    }

    [Fact]
    public void OutOfGamutIsClipped()
    {
        var r = Oklch.ToRgb(0.9, 0.4, 140); // far outside sRGB
        Assert.InRange(r.R, 0, 255); Assert.InRange(r.G, 0, 255); Assert.InRange(r.B, 0, 255);
    }

    [Fact]
    public void ParsesHexWithAlpha()
    {
        Assert.True(Pastel.TryParseHex("#C8102EFF", out var rgb, out var a));
        Assert.Equal(new Rgb(0xC8, 0x10, 0x2E), rgb);
        Assert.Equal(255, a);
        Assert.True(Pastel.TryParseHex("c8102e", out rgb, out a));
        Assert.Equal(255, a);
        Assert.Equal("#C8102EFF", Pastel.ToHex(rgb, 255));
        Assert.False(Pastel.TryParseHex("red", out _, out _));
    }
}

public class PastelScopeTests
{
    [Fact]
    public void ScopeMatchesClubNames()
    {
        Assert.True(PastelScope.Matches(new[] { "Gradients", "Club" }, Array.Empty<string>()));
        Assert.True(PastelScope.Matches(new[] { "x" }, new[] { "navigation-core-clubname-kit" }));
        Assert.True(PastelScope.Matches(new[] { "HomeColour" }, new[] { "fm-club-primary-color" }));
    }

    [Fact]
    public void ScopeRejectsChart()
    {
        Assert.False(PastelScope.Matches(new[] { "AttributeSpiderChart" }, new[] { "line-colour-1" }));
    }
}
