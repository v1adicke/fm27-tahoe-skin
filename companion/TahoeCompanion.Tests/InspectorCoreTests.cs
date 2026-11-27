using TahoeCompanion.Core;
using Xunit;

public class InspectorCoreTests
{
    [Fact]
    public void FormatsOpaqueColour() => Assert.Equal("#FF2D55", StyleFormatter.Color(1f, 45 / 255f, 85 / 255f, 1f));

    [Fact]
    public void FormatsAlphaColour() => Assert.Equal("#FFFFFF a=0.60", StyleFormatter.Color(1f, 1f, 1f, 0.6f));

    [Fact]
    public void LineOmitsEmptyName()
    {
        Assert.Equal("SIButton.buttons-button-base-default.button-size-medium",
            StyleFormatter.Line("SIButton", "", new[] { "buttons-button-base-default", "button-size-medium" }));
        Assert.Equal("SIText#badge-text", StyleFormatter.Line("SIText", "badge-text", new string[0]));
    }

    [Fact]
    public void SelectorPrefersId() =>
        Assert.Equal("#Continue", SelectorCandidate.Build("SIButton", "Continue", new[] { "buttons-button-base-default" }));

    [Fact]
    public void SelectorSkipsUtilityClasses() =>
        Assert.Equal("SIButton.buttons-button-base-default.button-size-medium",
            SelectorCandidate.Build("SIButton", null, new[] { "align-items-center", "buttons-button-base-default", "margin-right-global-gap-regular", "button-size-medium", "flex-grow-class" }));

    [Fact]
    public void SelectorFallsBackToType() => Assert.Equal("SIScrollView", SelectorCandidate.Build("SIScrollView", null, new[] { "flex-grow-class" }));
}
