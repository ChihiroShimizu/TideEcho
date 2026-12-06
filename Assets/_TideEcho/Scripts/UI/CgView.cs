using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
/// 全屏 CG / 闪回画面（在对话框下面一层）。对话效果 {"op":"cg","key":"cg_05_tide_mother_core"} 显示，key 为 "off" 隐藏，"black" 为黑幕。
    /// 图片由结构工具从 Art/CG 收进 library；按 sprite 名字查找。
    /// </summary>
    public class CgView : MonoBehaviour
    {
        public Image image;
        public CanvasGroup group;
        public Sprite[] library;
        public float fadeSeconds = 0.45f;

        public static CgView Instance { get; private set; }
        public bool IsShowing => image != null && image.gameObject.activeSelf;

        private Coroutine _fade;

        private void Awake()
        {
            Instance = this;
            if (group != null) group.alpha = 0f;
            if (image != null) image.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Show(string key, Color tint)
        {
            if (string.IsNullOrEmpty(key) || key == "off")
            {
                Hide();
                return;
            }
            if (key == "black")
            {
                image.sprite = null;
                image.color = Color.black;
                image.gameObject.SetActive(true);
                StartFade(1f);
                return;
            }
            Sprite sprite = null;
            if (library != null)
                foreach (var s in library)
                    if (s != null && s.name == key) { sprite = s; break; }
            if (sprite == null)
            {
                Debug.LogWarning("[Tide Echo] 找不到 CG：" + key);
                return;
            }
            image.sprite = sprite;
            image.color = tint;
            image.gameObject.SetActive(true);
            StartFade(1f);
        }

        public void Hide()
        {
            if (image == null || !image.gameObject.activeSelf) return;
            StartFade(0f);
        }

        /// <summary>新周目 / 读档时直接清掉。</summary>
        public void HideImmediate()
        {
            if (_fade != null) StopCoroutine(_fade);
            if (group != null) group.alpha = 0f;
            if (image != null) image.gameObject.SetActive(false);
        }

        private void StartFade(float to)
        {
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(to));
        }

        private IEnumerator Fade(float to)
        {
            float from = group != null ? group.alpha : 0f;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                if (group != null) group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            if (group != null) group.alpha = to;
            if (to <= 0f && image != null) image.gameObject.SetActive(false);
            _fade = null;
        }
    }
}
