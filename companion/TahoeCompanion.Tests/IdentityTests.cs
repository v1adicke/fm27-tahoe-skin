using System;
using System.Collections.Generic;
using TahoeCompanion.Core;
using Xunit;

public class IdentityTests
{
    private static readonly IdentityProfile L = IdentityProfile.Light, D = IdentityProfile.Dark;

    private static Rgba C(int hex, float a = 1f) => new(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a);

    private static double HueDiff(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    private static Rgb Surf(IdentityProfile p, params Rgba?[] c) => Identity.Surface(c, p);

    // the lightness of every output is the token, whatever the entity colour (8 bit rounding allowed)
    [Theory]
    [InlineData(0x3D195B)] [InlineData(0x0054A5)] [InlineData(0xE20613)] [InlineData(0xFDE100)]
    [InlineData(0x018749)] [InlineData(0xFF69B4)] [InlineData(0x300038)] [InlineData(0xFFFFFF)] [InlineData(0x000000)]
    public void LightnessIsTheTokenForAnyEntity(int hex)
    {
        foreach (var p in new[] { L, D })
        {
            var (l, c, _) = Oklch.FromRgb(Surf(p, C(hex)));
            Assert.InRange(l, p.L - 0.006, p.L + 0.006);
            Assert.True(c <= p.CMax + 0.004, $"{hex:X6} C={c}");
        }
    }

    [Fact]
    public void PrimaryWinsWhenItHasColour()
    {
        var (_, _, h) = Oklch.FromRgb(Surf(L, C(0x0054A5), C(0xE20613)));
        var (_, _, hb) = Oklch.FromRgb(new Rgb(0x00, 0x54, 0xA5));
        Assert.True(HueDiff(h, hb) < 12);
    }

    [Fact]
    public void ColouredTrimIsUsedWhenThePrimaryIsWhiteOrBlack()
    {
        var (_, _, hr) = Oklch.FromRgb(new Rgb(0xE2, 0x06, 0x13));
        foreach (var bw in new[] { 0xFFFFFF, 0x000000, 0x1A1A1A, 0xF5F5F5 })
        {
            var (_, c, h) = Oklch.FromRgb(Surf(L, C(bw), C(0xE20613)));
            Assert.True(c > 0.01, $"{bw:X6}");
            Assert.True(HueDiff(h, hr) < 12, $"{bw:X6} hue {h} vs {hr}");
        }
    }

    [Theory]
    [InlineData(0xFFFFFF, 0x000000)] [InlineData(0x111111, 0xEEEEEE)] [InlineData(0x808080, 0x808080)]
    public void ColourlessPaletteGivesANeutralSurface(int a, int b)
    {
        foreach (var p in new[] { L, D })
        {
            var (_, c, _) = Oklch.FromRgb(Surf(p, C(a), C(b)));
            Assert.True(c < 0.004, $"C={c}");
        }
    }

    [Fact]
    public void MissingTransparentOrBrokenInputGivesNeutral()
    {
        foreach (var p in new[] { L, D })
        {
            Assert.True(Oklch.FromRgb(Surf(p)).C < 0.004);
            Assert.True(Oklch.FromRgb(Surf(p, null, null)).C < 0.004);
            Assert.True(Oklch.FromRgb(Surf(p, C(0xE20613, 0f), C(0x0054A5, 0.1f))).C < 0.004);
            Assert.True(Oklch.FromRgb(Surf(p, new Rgba(float.NaN, 0, 0, 1))).C < 0.004);
        }
    }

    [Fact]
    public void TransparentStartFallsThroughToEnd()
    {
        var (_, _, h) = Oklch.FromRgb(Surf(D, C(0xE20613, 0f), C(0x0054A5)));
        var (_, _, hb) = Oklch.FromRgb(new Rgb(0x00, 0x54, 0xA5));
        Assert.True(HueDiff(h, hb) < 12);
    }

    // all 360 hues, both themes: inside srgb, lightness on the token, and the hue kept. before rounding the
    // hue is exact; after rounding to 8 bit a tiny chroma moves by at most a few degrees, never to another family
    [Fact]
    public void EveryHueStaysInGamutAndKeepsItsHue()
    {
        foreach (var p in new[] { L, D })
            for (var deg = 0; deg < 360; deg++)
            {
                var src = Oklch.ToRgb(0.6, 0.15, deg);
                var (_, c0, h0) = Oklch.FromRgb(src);
                var cand = new Rgba?[] { new Rgba(src.R / 255f, src.G / 255f, src.B / 255f, 1f) };
                var hue = Identity.PickHue(cand, p, out _)!.Value;
                Assert.True(HueDiff(hue, h0) < 1e-6);
                var outRgb = Identity.Surface(cand, p);
                var (l, c, h) = Oklch.FromRgb(outRgb);
                Assert.InRange(l, p.L - 0.006, p.L + 0.006);
                if (c > 0.012) Assert.True(HueDiff(h, h0) < 15, $"{p.L} {deg}: {h0:0} -> {h:0} (C {c:0.000})");
                var (r, g, b) = Oklch.ToLinear(p.L, Math.Min(p.K * c0, p.CMax), h0);
                // the continuous colour before gamut mapping may sit outside; the output never does (bytes) and
                // its chroma is never above the target
                Assert.True(c <= Math.Min(p.K * c0, p.CMax) + 0.005);
            }
    }

    [Fact]
    public void LightRedsAndPinksAreMappedByChromaNotClipped()
    {
        // these hues don't fit srgb at the light token with C 0.025: chroma goes down, the hue stays
        foreach (var hex in new[] { 0xE20613, 0xFF69B4, 0xFF2D55, 0xC8102E })
        {
            var src = C(hex);
            var (_, _, h0) = Oklch.FromRgb(src.Rgb);
            var (l, c, h) = Oklch.FromRgb(Surf(L, src));
            Assert.InRange(l, L.L - 0.006, L.L + 0.006);
            Assert.True(c > 0.01, $"{hex:X6} lost all colour");
            Assert.True(HueDiff(h, h0) < 12, $"{hex:X6} hue {h0:0} -> {h:0}");
        }
    }

    [Fact]
    public void YellowStaysCreamNotGreenOrOrange()
    {
        var (_, _, h0) = Oklch.FromRgb(new Rgb(0xFD, 0xE1, 0x00));
        foreach (var p in new[] { L, D })
        {
            var (_, c, h) = Oklch.FromRgb(Surf(p, C(0xFDE100)));
            Assert.True(c > 0.01);
            Assert.True(HueDiff(h, h0) < 12, $"{p.L}: {h0:0} -> {h:0}");
        }
    }

    // text on the surface uses the theme's label tokens: check the composited contrast for the extremes
    private static double Lum(double r, double g, double b)
    {
        static double Lin(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(b);
    }

    private static double Contrast(Rgb bg, double tr, double tg, double tb, double ta)
    {
        double R = bg.R / 255.0, G = bg.G / 255.0, B = bg.B / 255.0;
        double r = tr * ta + R * (1 - ta), g = tg * ta + G * (1 - ta), b = tb * ta + B * (1 - ta);
        double l1 = Lum(r, g, b), l2 = Lum(R, G, B);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    [Fact]
    public void ThemeTextTokensReadOnEverySurface()
    {
        for (var deg = 0; deg < 360; deg += 5)
        {
            var src = Oklch.ToRgb(0.6, 0.2, deg);
            var cand = new Rgba?[] { new Rgba(src.R / 255f, src.G / 255f, src.B / 255f, 1f) };
            var lightBg = Identity.Surface(cand, L);
            var darkBg = Identity.Surface(cand, D);
            // label rgba(0,0,0,.9) / rgba(255,255,255,.9); secondary rgba(60,60,67,.72) / rgba(235,235,245,.68)
            Assert.True(Contrast(lightBg, 0, 0, 0, 0.9) >= 7, $"light label {deg}");
            // the light secondary token is 4.19:1 on the theme's own window (#E5E5EA) and 4.47 on grouped grey;
            // the surface must never be worse than the window it replaces
            var windowSecondary = Contrast(new Rgb(0xE5, 0xE5, 0xEA), 60 / 255.0, 60 / 255.0, 67 / 255.0, 0.72);
            Assert.True(Contrast(lightBg, 60 / 255.0, 60 / 255.0, 67 / 255.0, 0.72) >= windowSecondary, $"light secondary {deg}");
            Assert.True(Contrast(darkBg, 1, 1, 1, 0.9) >= 7, $"dark label {deg}");
            Assert.True(Contrast(darkBg, 235 / 255.0, 235 / 255.0, 245 / 255.0, 0.68) >= 4.5, $"dark secondary {deg}");
        }
    }

    [Fact]
    public void RepaintKeepsTheSourceAndANewEntityReplacesIt()
    {
        var memo = new IdentityMemo();
        var raw = C(0x0054A5); var rawEnd = C(0x0054A5, 0f);
        var (s, e) = memo.Source(1, raw, rawEnd);
        var surf = Surf(L, s, e);
        var o = new Rgba(surf.R / 255f, surf.G / 255f, surf.B / 255f, 1f);
        memo.Store(1, s, e, o, o);
        // the game re-runs with our own output in the fields: same source, same surface, no drift
        for (var i = 0; i < 5; i++)
        {
            var (s2, e2) = memo.Source(1, o, o);
            Assert.Equal(raw, s2);
            var again = Surf(L, s2, e2);
            Assert.Equal(surf, again);
        }
        // another club in the same (reused) element
        var red = C(0xE20613);
        var (s3, _) = memo.Source(1, red, C(0xE20613, 0f));
        Assert.Equal(red, s3);
        // another layer holding our flat output (reused element) is recognised as ours, not softened again
        var (s4, _) = memo.Source(2, o, o);
        Assert.Equal(raw, s4);
        memo.Clear();
        Assert.Equal(0, memo.Count);
    }

    [Fact]
    public void MemoCapClearsInsteadOfGrowing()
    {
        var memo = new IdentityMemo(cap: 8);
        for (var k = 0; k < 20; k++) memo.Store(k, C(1), C(1), C(2), C(2));
        Assert.True(memo.Count <= 8);
    }
}

public class IdentityMemoSourceTests
{
    [Fact]
    public void SourceIsReadBack()
    {
        var m = new IdentityMemo();
        var a = new Rgba(0.1f, 0.2f, 0.3f, 1f);
        var o = new Rgba(0.9f, 0.9f, 0.9f, 1f);
        Assert.False(m.TryGetSource(5, out _, out _));
        m.Store(5, a, a, o, o);
        Assert.True(m.TryGetSource(5, out var s, out _));
        Assert.Equal(a, s);
    }
}

public class IdentityMemoReloadTests
{
    private static Rgba C(int hex, float a = 1f) => new(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a);
    private static Rgba O(Rgb r) => new(r.R / 255f, r.G / 255f, r.B / 255f, 1f);

    // a skin reload re-runs SetColours on live layers with our output in the fields: no step towards grey,
    // and a theme switch recomputes from the real colour
    [Fact]
    public void ReloadAndThemeSwitchNeverSoftenTwice()
    {
        var memo = new IdentityMemo();
        var raw = C(0x0054A5); var rawEnd = C(0x0054A5, 0f);
        var (s, e) = memo.Source(7, raw, rawEnd);
        var dark = O(Identity.Surface(new Rgba?[] { s, e }, IdentityProfile.Dark));
        memo.Store(7, s, e, dark, dark);
        for (var i = 0; i < 4; i++)
        {
            var (s2, e2) = memo.Source(7, dark, dark);
            Assert.Equal(raw, s2);
            Assert.Equal(dark, O(Identity.Surface(new Rgba?[] { s2, e2 }, IdentityProfile.Dark)));
        }
        // switch to light: fields still hold the dark output, the light surface comes from the real colour
        var (s3, e3) = memo.Source(7, dark, dark);
        var light = O(Identity.Surface(new Rgba?[] { s3, e3 }, IdentityProfile.Light));
        Assert.Equal(O(Identity.Surface(new Rgba?[] { raw, rawEnd }, IdentityProfile.Light)), light);
    }

    [Fact]
    public void EvictedOrReusedLayerStillFindsItsSource()
    {
        var memo = new IdentityMemo(cap: 4);
        var raw = C(0x300038); var rawEnd = C(0x300038, 0f);
        var outC = O(Identity.Surface(new Rgba?[] { raw, rawEnd }, IdentityProfile.Light));
        memo.Store(1, raw, rawEnd, outC, outC);
        for (var k = 10; k < 30; k++) memo.Store(k, C(k), C(k, 0f), C(k + 1000), C(k + 1000));
        // key 1 was evicted, a layer still holding our output must not count as a new grey-ish entity
        var (s, _) = memo.Source(1, outC, outC);
        Assert.Equal(raw, s);
        var (s2, _) = memo.Source(999, outC, outC);
        Assert.Equal(raw, s2);
    }

    [Fact]
    public void GameColoursAreNeverMistakenForOurOutput()
    {
        var memo = new IdentityMemo();
        var raw = C(0x0054A5); var rawEnd = C(0x0054A5, 0f);
        var outC = O(Identity.Surface(new Rgba?[] { raw, rawEnd }, IdentityProfile.Dark));
        memo.Store(1, raw, rawEnd, outC, outC);
        // a game gradient that happens to start with that colour still fades, so it stays a source
        var g = (outC, new Rgba(outC.R, outC.G, outC.B, 0f));
        Assert.Equal(g, memo.Source(2, g.Item1, g.Item2));
    }
}
