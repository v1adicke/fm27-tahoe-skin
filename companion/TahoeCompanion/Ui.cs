// from FM27 Exporter (MIT), trimmed
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    internal static class Ui
    {
        public static List<VisualElement> PanelRoots()
        {
            var roots = new List<VisualElement>();
            var seen = new HashSet<IntPtr>();
            try
            {
                var panels = UIElementsRuntimeUtility.GetSortedPlayerPanels();
                for (var i = 0; panels != null && i < panels.Count; i++)
                {
                    var root = panels[i]?.visualTree;
                    if (root != null && seen.Add(root.Pointer))
                        roots.Add(root);
                }
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogWarning("GetSortedPlayerPanels failed: " + ex.Message);
            }
            if (roots.Count == 0)
            {
                foreach (var obj in UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<UIDocument>()))
                {
                    var root = obj.TryCast<UIDocument>()?.rootVisualElement;
                    if (root != null && seen.Add(root.Pointer))
                        roots.Add(root);
                }
            }
            return roots;
        }

        private static readonly Dictionary<IntPtr, string> ClassNames = new Dictionary<IntPtr, string>();

        public static string TypeName(Il2CppObjectBase obj)
        {
            var klass = IL2CPP.il2cpp_object_get_class(obj.Pointer);
            if (ClassNames.TryGetValue(klass, out var name))
                return name;
            name = Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(klass)) ?? "?";
            ClassNames[klass] = name;
            return name;
        }

        public static List<string> Classes(VisualElement e)
        {
            var list = new List<string>();
            try
            {
                var classes = e.GetClassesForIteration();
                for (var i = 0; classes != null && i < classes.Count; i++)
                    list.Add(classes[i]);
            }
            catch
            {
            }
            return list;
        }
    }
}
