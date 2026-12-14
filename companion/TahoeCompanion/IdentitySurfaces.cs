using System;
using System.Collections.Generic;
using TahoeCompanion.Core;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // the big branded backgrounds become one flat surface computed from the entity's colours (Core/Identity).
    // the layers are found by their structure in the game's templates, the same for every club, competition
    // and nation: the person report header (player, staff), the site headers (competition / club / nation) and the news
    // media backgrounds. small club layers keep the pastel treatment
    internal static class IdentitySurfaces
    {
        private enum Role { None, Header, Media }

        public const string Class = "tahoe-identity";
        public const string HostClass = "tahoe-identity-host";

        private static readonly IdentityMemo Memo = new IdentityMemo();
        // theme change / skin reload: nothing to forget. the fields still hold our old output, the stored sources
        // let the new theme recompute from the real entity colours
        public static void Reset() { }

        // for the grad dump: the entity colours a processed layer was computed from
        public static string? SourceOf(VisualElement e) =>
            Memo.TryGetSource(e.Pointer.ToInt64(), out var s, out var en) ? $"source {Hex(s)} {Hex(en)}" : null;

        private static string Hex(Rgba c) => $"#{c.Rgb.R:X2}{c.Rgb.G:X2}{c.Rgb.B:X2}/{c.A:0.00}";

        // checked on every call (a name and two class lookups): no cache keyed by pointer, ui elements get reused
        private static Role RoleOf(SIGradient g)
        {
            var name = g.name ?? "";
            var p = g.parent;
            // person reports (player, staff): the gradient fills the entity header container
            if (p != null && p.ClassListContains("entity-background-header")) return Role.Header;
            if (p != null && (p.name ?? "").StartsWith("DynamicBackgroundImage_", StringComparison.Ordinal)
                && name.EndsWith("SIGradient_LeftToRight", StringComparison.Ordinal)) return Role.Media;
            // club info (and nation info, same class): the header strip is the gradient itself (a white club colour made it a light
            // grey band behind the name in dark)
            if (g.ClassListContains("club-info-header")) return Role.Header;
            // site headers: the gradient sits directly in, or one level below, the element marked ios-site-header
            if (p != null && (p.ClassListContains("ios-site-header") || (p.parent?.ClassListContains("ios-site-header") ?? false)))
                return Role.Header;
            return Role.None;
        }

        private static Rgba From(Color c) => new Rgba(c.r, c.g, c.b, c.a);

        // true when the gradient is one of ours (its colours are set here, nothing else should soften them)
        public static bool Apply(SIGradient g)
        {
            if (!Plugin.Settings.IdentitySurfaces) return false;
            if (!ThemeState.IsTahoe) return false;
            var role = RoleOf(g);
            if (role == Role.None) return false;

            var key = g.Pointer.ToInt64();
            var (s, e) = Memo.Source(key, From(g.m_startColour), From(g.m_endColour));
            var sources = new Rgba?[] { s, e };
            var profile = Plugin.Settings.IdentityProfile(ThemeState.IsLight);
            if (role == Role.Header && Plugin.Settings.ClubAttributeHighlights)
                MarkAccent(g, Identity.PickHue(sources, profile, out _));
            var surf = Identity.Surface(sources, profile);
            var c = new Color(surf.R / 255f, surf.G / 255f, surf.B / 255f, 1f);
            g.m_startColour = c;
            g.m_endColour = c;
            // the "...WithAlphaTweak" directions fade the alpha on their own; a flat surface is plain top to bottom
            if (g.GradientDirection.ToString().EndsWith("AlphaTweak", StringComparison.Ordinal))
                g.GradientDirection = SIGradient.Direction.TopToBottom;
            var o = From(c);
            Memo.Store(key, s, e, o, o);

            if (!g.ClassListContains(Class))
            {
                g.AddToClassList(Class);
                g.AddToClassList(role == Role.Header ? Class + "--header" : Class + "--media");
                g.parent?.AddToClassList(HostClass);
            }
            return true;
        }

        // the report card holds the header (DynamicItem#ReportHeader) and the tiles side by side, so a class on it
        // reaches the attribute rows of this report only: the skin maps tahoe-accent-<n> to the --tahoe-attr-* colours
        private static void MarkAccent(VisualElement header, double? hue)
        {
            VisualElement? card = null;
            var p = header.parent;
            for (var i = 0; p != null && i < 8; i++, p = p.parent)
                if (p.name == "ReportHeader") { card = p.parent; break; }
            if (card == null) return;
            var cls = ClubAccent.ClassFor(hue);
            if (card.ClassListContains(cls)) return;
            foreach (var c in ClubAccent.All) card.RemoveFromClassList(c);
            card.AddToClassList(cls);
        }
    }
}
