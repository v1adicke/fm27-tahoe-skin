using System.Linq;
using TahoeCompanion.Core;
using Xunit;

public class ClubAccentTests
{
    [Theory]
    [InlineData(0.0, "tahoe-accent-0")]
    [InlineData(7.4, "tahoe-accent-0")]
    [InlineData(7.5, "tahoe-accent-1")]
    [InlineData(15.0, "tahoe-accent-1")]
    [InlineData(252.0, "tahoe-accent-17")]
    [InlineData(352.0, "tahoe-accent-23")]
    [InlineData(353.0, "tahoe-accent-0")]
    [InlineData(359.9, "tahoe-accent-0")]
    [InlineData(360.0, "tahoe-accent-0")]
    [InlineData(-10.0, "tahoe-accent-23")]
    [InlineData(725.0, "tahoe-accent-0")]
    public void HueGoesToItsStep(double hue, string expected) => Assert.Equal(expected, ClubAccent.ClassFor(hue));

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NoHueIsNeutral(double? hue) => Assert.Equal(ClubAccent.Neutral, ClubAccent.ClassFor(hue));

    [Fact]
    public void EveryClassIsListedOnce()
    {
        var produced = Enumerable.Range(0, 3600).Select(i => ClubAccent.ClassFor(i / 10.0)).Append(ClubAccent.ClassFor(null)).Distinct().ToList();
        Assert.Equal(ClubAccent.Steps + 1, ClubAccent.All.Count);
        Assert.Equal(ClubAccent.All.Count, ClubAccent.All.Distinct().Count());
        Assert.All(produced, c => Assert.Contains(c, ClubAccent.All));
        Assert.Equal(ClubAccent.All.Count, produced.Count);
    }

    // the hue comes from the same pick as the header surface, so a club's rows and header agree
    [Fact]
    public void WhiteAndBlackClubsAreNeutral()
    {
        var white = new Rgba(1, 1, 1, 1);
        var black = new Rgba(0, 0, 0, 1);
        var hue = Identity.PickHue(new Rgba?[] { white, black }, IdentityProfile.Dark, out _);
        Assert.Equal(ClubAccent.Neutral, ClubAccent.ClassFor(hue));
    }

    [Fact]
    public void SecondColourGivesTheHueWhenTheFirstIsWhite()
    {
        var white = new Rgba(1, 1, 1, 1);
        var red = new Rgba(0.89f, 0.02f, 0.07f, 1);
        var hue = Identity.PickHue(new Rgba?[] { white, red }, IdentityProfile.Light, out _);
        var cls = ClubAccent.ClassFor(hue);
        Assert.NotEqual(ClubAccent.Neutral, cls);
        var n = int.Parse(cls.Substring(ClubAccent.Prefix.Length));
        Assert.InRange(n, 0, 3);
    }
}
