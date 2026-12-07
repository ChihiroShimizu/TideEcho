using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>运行时搭建的小型剧情界面（拼底片、潮位计时）共用的工具。</summary>
    public static class StoryUi
    {
        /// <summary>有剧情界面打开时，玩家不能移动、不能调查。</summary>
        public static bool ModalOpen { get; set; }

        public static Canvas RootCanvas()
        {
            var hud = Object.FindObjectOfType<HUDController>(true);
            Canvas c = hud != null ? hud.GetComponentInParent<Canvas>() : null;
            if (c == null) c = Object.FindObjectOfType<Canvas>();
            return c != null ? c.rootCanvas : null;
        }

        public static Font DefaultFont()
        {
            var hud = Object.FindObjectOfType<HUDController>(true);
            if (hud != null && hud.loopText != null && hud.loopText.font != null) return hud.loopText.font;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
        {
            var r = Rect(name, parent);
            r.anchoredPosition = pos; r.sizeDelta = size;
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = sprite != null;
            if (sprite == null) img.color = new Color(0f, 0f, 0f, 0.75f);
            return img;
        }

        public static Text Text(string name, Transform parent, string value, int size, Vector2 pos, Vector2 box, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var r = Rect(name, parent);
            r.anchoredPosition = pos; r.sizeDelta = box;
            var t = r.gameObject.AddComponent<Text>();
            t.font = DefaultFont();
            t.fontSize = size;
            t.alignment = anchor;
            t.color = new Color(0.95f, 0.93f, 0.88f, 1f);
            t.text = value;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.8f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Vector2 pos, Vector2 size, System.Action onClick)
        {
            var img = Image(name, parent, null, pos, size);
            img.color = new Color(0.12f, 0.16f, 0.22f, 0.92f);
            var b = img.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick());
            Text("Label", img.transform, label, 26, Vector2.zero, size);
            return b;
        }
    }
}

