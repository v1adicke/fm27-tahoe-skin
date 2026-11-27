using System;
using System.Collections.Generic;

namespace TahoeCompanion.Core
{
    // one rule for every club, competition and nation: the big branded backgrounds (entity headers, news media
    // bands) become a flat surface from the entity's own colours. only the hue survives; lightness and chroma
    // come from theme tokens, so any entity lands at the same level. there are no names, ids or colour tables
    public readonly record struct Rgba(float R, float G, float B, float A)
    {
        public Rgb Rgb => new Rgb(B8(R), B8(G), B8(B));
        private static byte B8(float v) => (byte)Math.Clamp((int)Math.Round(v * 255), 0, 255);
    }

    public sealed record IdentityProfile(double L, double CMax, double K, double NeutralC, double MinAlpha)
    {
        // design tokens (see docs): light sits between the window and the cards, dark at card level
        public static IdentityProfile Light => new(0.955, 0.025, 0.35, 0.03, 0.25);
        public static IdentityProfile Dark => new(0.29, 0.035, 0.35, 0.03, 0.25);
    }

    public static class Identity
    {
        // candidates in order (the gradient's start, then end). a candidate counts when it is there and not
        // (nearly) transparent; the first with real chroma gives the hue. no candidate -> neutral surface
        public static double? PickHue(IReadOnlyList<Rgba?> candidates, IdentityProfile p, out double sourceC)
        {
            sourceC = 0;
            foreach (var c in candidates)
            {
                if (c is not Rgba v) continue;
                if (float.IsNaN(v.R + v.G + v.B + v.A) || v.A < p.MinAlpha) continue;
                var (_, chroma, hue) = Oklch.FromRgb(v.Rgb);
                if (chroma < p.NeutralC) continue;
                sourceC = chroma;
                return hue;
            }
            return null;
        }

        public static Rgb Surface(IReadOnlyList<Rgba?> candidates, IdentityProfile p)
        {
            var hue = PickHue(candidates, p, out var c0);
            if (hue == null) return InGamut(p.L, 0, 0);
            return InGamut(p.L, Math.Min(p.K * c0, p.CMax), hue.Value);
        }

        // the largest chroma <= c that fits sRGB at this lightness and hue: chroma is reduced by bisection,
        // lightness and hue stay put (clipping channels would shift the hue)
        public static Rgb InGamut(double L, double c, double h)
        {
            if (Fits(L, c, h)) return Oklch.ToRgbExact(L, c, h);
            double lo = 0, hi = c;
            for (var i = 0; i < 32; i++)
            {
                var mid = (lo + hi) / 2;
                if (Fits(L, mid, h)) lo = mid; else hi = mid;
            }
            return Oklch.ToRgbExact(L, lo, h);
        }

        private static bool Fits(double L, double c, double h)
        {
            var (r, g, b) = Oklch.ToLinear(L, c, h);
            return r >= 0 && r <= 1 && g >= 0 && g <= 1 && b >= 0 && b <= 1;
        }
    }

    // remembers, per layer, the colours the game gave and the surface we wrote back. the game re-runs SetColours
    // with whatever sits in the fields, which is our own output after the first time: that is recognised by an
    // exact match with what we wrote, never by guessing from lightness. anything else is a new entity.
    // the sources are kept across theme changes and skin reloads (the fields still hold our old output then);
    // a flat opaque colour that we produced is also recognised without its layer entry (reverse map), so an
    // evicted entry or a reused element can't be softened twice. the game's own colours are never flat and
    // opaque at both ends here (its gradients fade to alpha 0 or 0.6), so they never match that check
    public sealed class IdentityMemo
    {
        private readonly Dictionary<long, (Rgba s, Rgba e, Rgba outS, Rgba outE)> _map = new();
        private readonly Queue<long> _order = new();
        private readonly Dictionary<Rgba, (Rgba s, Rgba e)> _byOutput = new();
        private readonly int _cap;

        public IdentityMemo(int cap = 8192) { _cap = cap; }

        public int Count => _map.Count;

        // returns the raw colours to compute from
        public (Rgba s, Rgba e) Source(long key, Rgba incomingS, Rgba incomingE)
        {
            if (_map.TryGetValue(key, out var m) && m.outS == incomingS && m.outE == incomingE) return (m.s, m.e);
            if (incomingS == incomingE && incomingS.A >= 1f && _byOutput.TryGetValue(incomingS, out var raw)) return raw;
            return (incomingS, incomingE);
        }

        public void Store(long key, Rgba rawS, Rgba rawE, Rgba outS, Rgba outE)
        {
            if (!_map.ContainsKey(key))
            {
                _order.Enqueue(key);
                // drop the oldest half instead of everything: live layers were touched recently
                if (_map.Count >= _cap)
                    while (_map.Count > _cap / 2 && _order.Count > 0) _map.Remove(_order.Dequeue());
            }
            _map[key] = (rawS, rawE, outS, outE);
            if (outS == outE)
            {
                // one entry per distinct surface colour (bounded by the entities seen), its own generous limit
                if (_byOutput.Count >= 65536) _byOutput.Clear();
                _byOutput[outS] = (rawS, rawE);
            }
        }

        public bool TryGetSource(long key, out Rgba s, out Rgba e)
        {
            if (_map.TryGetValue(key, out var m)) { s = m.s; e = m.e; return true; }
            s = e = default;
            return false;
        }

        public void Clear() => _map.Clear();
    }
}
