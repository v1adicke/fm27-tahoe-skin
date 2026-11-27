using TahoeCompanion.Core;
using Xunit;

public class AttributeScaleTests
{
    [Theory]
    [InlineData(1, AttributeScale.Low)] [InlineData(5, AttributeScale.Low)]
    [InlineData(6, AttributeScale.Normal)] [InlineData(10, AttributeScale.Normal)]
    [InlineData(11, AttributeScale.Good)] [InlineData(15, AttributeScale.Good)]
    [InlineData(16, AttributeScale.High)] [InlineData(20, AttributeScale.High)]
    public void BoundariesAreClosedAndDoNotOverlap(int v, int band) => Assert.Equal(band, AttributeScale.Band(v));

    [Theory]
    [InlineData(0)] [InlineData(-3)] [InlineData(21)] [InlineData(99)]
    public void OutsideTheScaleIsLeftAlone(int v)
    {
        Assert.Null(AttributeScale.Band(v));
        Assert.Null(AttributeScale.Representative(v, new[] { 1, 8, 12, 20 }));
    }

    [Fact]
    public void EveryValueGetsTheRepresentativeOfItsBand()
    {
        var reps = new[] { 1, 8, 12, 20 };
        for (var v = 1; v <= 20; v++)
        {
            var expect = v <= 5 ? 1 : v <= 10 ? 8 : v <= 15 ? 12 : 20;
            Assert.Equal(expect, AttributeScale.Representative(v, reps));
        }
    }

    [Theory]
    [InlineData("1,8,12,20")] [InlineData(" 2, 7 ,13,19 ")]
    public void RepresentativesParse(string s) => Assert.NotNull(AttributeScale.ParseReps(s));

    [Theory]
    [InlineData("")] [InlineData(null)] [InlineData("1,8,12")] [InlineData("1,8,12,21")] [InlineData("a,8,12,20")] [InlineData("0,8,12,20")]
    public void BadRepresentativesTurnTheFeatureOff(string? s) => Assert.Null(AttributeScale.ParseReps(s));
}
