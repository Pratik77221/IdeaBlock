using System;
using UnityEngine;
using UnityEngine.UI;

namespace IdeaBlock.Game
{
    /// <summary>A button in the room. Pointers hit its collider.</summary>
    public sealed class PanelButton : MonoBehaviour
    {
        public Action Pressed;
        public Image Face;
        public Color Normal;
        bool hot;

        public void SetHot(bool now)
        {
            if (hot == now) return;
            hot = now;
            Face.color = now ? Color.Lerp(Normal, Color.white, .25f) : Normal;
        }
    }

    /// <summary>A floating board of text and buttons, filled from the top down.</summary>
    public sealed class Panel : MonoBehaviour
    {
        public static readonly Color Paper = new Color(.06f, .23f, .25f, .96f), Fill = new Color(.13f, .35f, .38f), Lime = new Color(.85f, .90f, .29f);
        public static readonly Color Ink = new Color(.94f, .97f, .96f), Soft = new Color(.70f, .82f, .83f), Dark = new Color(.06f, .20f, .23f);
        const float Margin = 28, Scale = .00085f; // metres in a unit

        RectTransform root, content;
        float width, y;
        static Font font;

        public static Panel Make(string name, Transform parent, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Panel>();
            font = font ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2;
            p.root = (RectTransform)go.transform;
            p.root.sizeDelta = new Vector2(width, height);
            p.root.localScale = Vector3.one * Scale;
            p.width = width - Margin * 2;
            var back = p.Box(p.root, "Back", 0, 0, width, height, Paper);
            var stop = back.gameObject.AddComponent<BoxCollider>(); // so a pointer can't reach blocks through the panel
            stop.center = new Vector3(width / 2, -height / 2, 6);
            stop.size = new Vector3(width, height, 2);
            p.Clear();
            return p;
        }

        /// <summary>Stands the panel somewhere, turned to face a point.</summary>
        public void Face(Vector3 at, Vector3 reader)
        {
            transform.localPosition = at;
            transform.localRotation = Quaternion.LookRotation(at - reader);
        }

        public void Clear()
        {
            if (content)
            {
                content.gameObject.SetActive(false);
                Destroy(content.gameObject);
            }
            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            Lay(content, root, 0, 0, root.sizeDelta.x, root.sizeDelta.y);
            y = Margin;
        }

        static void Lay(RectTransform r, Transform parent, float x, float y, float w, float h)
        {
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        Image Box(Transform parent, string name, float x, float top, float w, float h, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            Lay(image.rectTransform, parent, x, top, w, h);
            image.color = color;
            return image;
        }

        static Text Words(Transform parent, string words, int size, Color color, float x, float top, float w, float h, TextAnchor anchor, bool bold)
        {
            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            Lay(text.rectTransform, parent, x, top, w, h);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = anchor;
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = words;
            return text;
        }

        public void Space(float gap) => y += gap;

        public Text Say(string words, int size, Color color, bool bold = false, float gap = 10)
        {
            var text = Words(content, words, size, color, Margin, y, width, 0, TextAnchor.UpperLeft, bold);
            float h = text.preferredHeight;
            text.rectTransform.sizeDelta = new Vector2(width, h);
            y += h + gap;
            return text;
        }

        /// <summary>A box of fixed height for text that changes.</summary>
        public Text Field(float height, int size)
        {
            var box = Box(content, "Field", Margin, y, width, height, Color.white);
            y += height + 12;
            var text = Words(box.transform, "", size, Dark, 14, 8, width - 28, height - 16, TextAnchor.UpperLeft, false);
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        /// <summary>How strong something is, as five bars.</summary>
        public void Bars(int strength)
        {
            for (int i = 0; i < 5; i++) Box(content, "Bar", Margin + i * 46, y, 38, 12, i < strength ? Lime : Fill);
            y += 28;
        }

        public void Button(string words, Action pressed, bool main = false, float height = 54) => Row(height, main, (words, 1, pressed));

        /// <summary>Buttons side by side. Each takes a share of the width.</summary>
        public void Row(float height, bool main, params (string words, float share, Action pressed)[] buttons)
        {
            const float gap = 8;
            float total = 0, x = Margin;
            foreach (var b in buttons) total += b.share;
            float unit = (width - gap * (buttons.Length - 1)) / total;
            foreach (var b in buttons)
            {
                float w = unit * b.share;
                var face = Box(content, b.words, x, y, w, height, main ? Lime : Fill);
                Words(face.transform, b.words, 25, main ? Dark : Ink, 6, 0, w - 12, height, TextAnchor.MiddleCenter, true);
                var hit = face.gameObject.AddComponent<BoxCollider>();
                hit.center = new Vector3(w / 2, -height / 2, 0);
                hit.size = new Vector3(w, height, 6);
                var button = face.gameObject.AddComponent<PanelButton>();
                button.Face = face;
                button.Normal = face.color;
                button.Pressed = b.pressed;
                x += w + gap;
            }
            y += height + gap;
        }
    }
}
