using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // the page texture: every report / profile / club page sits on an SIImage #Card-frame showing the game's
    // background art (fm27_skin_blended, white geometric lines). the skin hides it with a see-through image tint
    // (20-surfaces.uss). 27.2 draws it through a LinearTint material and sets its tint from code, which beats
    // the uss, so the lines showed through every card. here the frame's tint goes see-through again whenever
    // the game sets its image or tint, and once more on the next frame in case a later call wrote it again.
    // the material comes off too: it paints the frame's own fill with the tint as well, and with a clear tint
    // the page underneath (the squad list) showed through
    internal static class CardFrame
    {
        private const string Name = "Card-frame";
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        private static readonly List<SIImage> Queue = new List<SIImage>();

        public static void Apply(Harmony harmony)
        {
            var post = new HarmonyMethod(typeof(CardFrame), nameof(Postfix));
            var t = typeof(SIImage);
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                if (m.Name == nameof(SIImage.SetImage)) Hooks.Patch(harmony, m, postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIImage.SetTintColour32)), postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIImage.SetTintColourShaded)), postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIImage.ApplyRGBColour), new[] { typeof(Color) }), postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIImage.ApplyRGBColour32), new[] { typeof(Color32) }), postfix: post);
            Hooks.Patch(harmony, AccessTools.Method(t, nameof(SIImage.ApplyRGBFromColourString), new[] { typeof(string) }), postfix: post);
        }

        private static void Postfix(SIImage __instance)
        {
            if (!ThemeState.IsTahoe) return;
            try
            {
                if (__instance.name != Name) return;
                Hide(__instance);
                Queue.Add(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning($"card frame: {ex.GetType().Name}: {ex.Message}");
            }
        }

        public static void Tick()
        {
            if (Queue.Count == 0) return;
            var frames = Queue.ToArray();
            Queue.Clear();
            foreach (var f in frames)
            {
                try { if (f != null && f.panel != null) Hide(f); }
                catch (Exception) { }
            }
        }

        private static void Hide(Image im)
        {
            im.tintColor = Clear;
            im.style.unityMaterial = new StyleMaterialDefinition(StyleKeyword.None);
        }

        // remote "cardframe": every frame on screen with its tint and material, then hidden again
        public static string Fix()
        {
            var sb = new System.Text.StringBuilder();
            void Walk(VisualElement e)
            {
                if (e.name == Name)
                {
                    var im = e.TryCast<Image>();
                    if (im != null)
                    {
                        sb.AppendLine($"{Ui.TypeName(e)} {e.worldBound} tint {im.tintColor} material {e.resolvedStyle.unityMaterial.material?.name ?? "none"}");
                        Hide(im);
                    }
                }
                var n = e.hierarchy.childCount;
                for (var i = 0; i < n; i++) Walk(e.hierarchy[i]);
            }
            foreach (var r in Ui.PanelRoots()) Walk(r);
            return sb.Length == 0 ? "no card frame on screen" : sb.ToString();
        }
    }
}
