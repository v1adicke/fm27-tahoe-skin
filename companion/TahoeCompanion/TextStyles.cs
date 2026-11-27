using System.Text;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.TextCore.Text;

namespace TahoeCompanion
{
    // rich text <style=...> definitions (links etc.) live in TextStyleSheet assets, not in USS
    internal static class TextStyles
    {
        public static string Dump()
        {
            var sb = new StringBuilder();
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<TextStyleSheet>()))
            {
                var sheet = o.TryCast<TextStyleSheet>();
                if (sheet == null) continue;
                sb.AppendLine("== " + sheet.name);
                var list = sheet.styles;
                for (var i = 0; list != null && i < list.Count; i++)
                {
                    var s = list[i];
                    sb.AppendLine($"{s.name}: {s.styleOpeningDefinition} | {s.styleClosingDefinition}");
                }
            }
            return sb.ToString();
        }
    }
}
