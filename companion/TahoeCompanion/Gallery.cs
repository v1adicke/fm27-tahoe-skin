using UnityEngine;
using UnityEngine.UIElements;

namespace TahoeCompanion
{
    // "gallery cls1 cls2 ..." puts one element per stock class on screen so the game draws the sprite
    // for each state; "gallery off" removes it. used to see icon states without finding them in the game
    internal static class Gallery
    {
        private static VisualElement? _box;

        public static void Show(string[] classes)
        {
            Hide();
            var roots = Ui.PanelRoots();
            if (roots.Count == 0) return;
            var root = roots[0];
            var host = root.Q("MenuBody", (string?)null) ?? root;
            var box = new VisualElement { name = "AppleSkinGallery" };
            box.style.position = Position.Absolute;
            box.style.left = 20;
            box.style.top = 20;
            box.style.width = 1600;
            box.style.flexDirection = FlexDirection.Row;
            box.style.flexWrap = Wrap.Wrap;
            box.style.backgroundColor = ThemeState.IsLight ? new Color(1, 1, 1, 1) : new Color(0.12f, 0.12f, 0.12f, 1);
            box.style.paddingLeft = 8;
            box.style.paddingTop = 8;
            foreach (var cls in classes)
            {
                var cell = new VisualElement();
                cell.style.width = 150;
                cell.style.height = 70;
                cell.style.alignItems = Align.Center;
                var icon = new VisualElement();
                icon.AddToClassList(cls);
                cell.Add(icon);
                var label = new Label(Short(cls));
                label.style.fontSize = 10;
                label.style.color = ThemeState.IsLight ? Color.black : Color.white;
                cell.Add(label);
                box.Add(cell);
            }
            host.Add(box);
            _box = box;
        }

        public static void Hide()
        {
            _box?.RemoveFromHierarchy();
            _box = null;
        }

        private static string Short(string cls)
        {
            var s = cls.Replace("scaling-icons-", "").Replace("-size-", " ");
            return s.Length > 28 ? s.Substring(0, 28) : s;
        }
    }
}
