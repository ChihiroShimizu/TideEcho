using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// 章节标题卡：1280×360 的横幅，左边留白处写章节名。
    /// 对话效果 "chapterCard"：key = Resources/UI/chapter_cards 下的图名（"off" 隐藏），text = "第一章|同一天的码头"。
    /// </summary>
    public class ChapterCardView : MonoBehaviour
    {
        private static ChapterCardView _instance;

        public static void Show(string key, string title)
        {
            Hide();
            if (string.IsNullOrEmpty(key) || key == "off") return;
            // 和 CG 画面放在同一层：对话框之下
            Transform parent = CgView.Instance != null ? CgView.Instance.transform.parent : null;
            if (parent == null) { var canvas = StoryUi.RootCanvas(); if (canvas == null) return; parent = canvas.transform; }
            var root = StoryUi.Rect("ChapterCard", parent);
            StoryUi.Stretch(root);
            if (CgView.Instance != null) root.SetSiblingIndex(CgView.Instance.transform.GetSiblingIndex() + 1);
            _instance = root.gameObject.AddComponent<ChapterCardView>();

            var dim = StoryUi.Image("Dim", root, null, Vector2.zero, Vector2.zero);
            StoryUi.Stretch(dim.rectTransform);
            dim.color = new Color(0.02f, 0.04f, 0.08f, 1f);
            var banner = StoryUi.Image("Banner", root, Resources.Load<Sprite>("UI/chapter_cards/" + key), new Vector2(0f, 120f), new Vector2(1600f, 450f));
            banner.color = Color.white;

            string[] parts = (title ?? "").Split('|');
            StoryUi.Text("Chapter", banner.transform, parts.Length > 0 ? parts[0] : "", 40, new Vector2(-420f, 70f), new Vector2(700f, 60f));
            if (parts.Length > 1) StoryUi.Text("Name", banner.transform, parts[1], 64, new Vector2(-420f, -20f), new Vector2(760f, 90f));
        }

        public static void Hide()
        {
            if (_instance != null) Destroy(_instance.gameObject);
            _instance = null;
        }
    }
}
