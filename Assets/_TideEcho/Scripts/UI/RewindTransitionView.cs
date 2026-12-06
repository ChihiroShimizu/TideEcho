using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// 回溯演出（独立 Canvas，平时整体隐藏，不参与 UI 重建）：
    ///   PlayOut  潮钟余震：震屏、深蓝色侵入、时间裂隙旋转放大 → 白闪
    ///   PlayIn   白光退去，倒转的时钟 + 时间从“现在”滚回“回溯断点” → 淡出到新周目
    ///   PlayCaught 回溯断点追上现在：红色、停住的时钟 → 淡出
    /// 全部用 unscaledTime，节点引用在场景里由“Tide Echo/Setup/Apply Structure Upgrade”生成。
    /// </summary>
    public class RewindTransitionView : MonoBehaviour
    {
        public GameObject root;
        public CanvasGroup group;
        public Image tint;
        public Image flash;
        public Image rift;
        public Image clock;
        public Text timeText;
        public Text captionText;

        [Header("时长（秒）")]
        public float outSeconds = 0.9f;
        public float flashSeconds = 0.18f;
        public float rollSeconds = 1.6f;
        public float holdSeconds = 0.5f;
        public float fadeSeconds = 0.7f;

        private static readonly Color DeepBlue = new Color(0.02f, 0.07f, 0.16f, 1f);
        private static readonly Color CaughtRed = new Color(0.22f, 0.02f, 0.05f, 1f);

        public static RewindTransitionView Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            Hide();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        public IEnumerator PlayOut(int fromAbsolute)
        {
            Show();
            SetAlpha(tint, DeepBlue, 0f);
            SetAlpha(flash, Color.white, 0f);
            SetAlpha(rift, Color.white, 0f);
            SetAlpha(clock, Color.white, 0f);
            SetText(timeText, GameState.FormatAbsolute(fromAbsolute), 0f);
            SetText(captionText, "", 0f);

            var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            cam?.Shake(outSeconds + flashSeconds, 0.16f);

            for (float t = 0f; t < outSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / outSeconds;
                SetAlpha(tint, DeepBlue, Mathf.Lerp(0f, 0.55f, k));
                SetAlpha(rift, Color.white, Mathf.SmoothStep(0f, 0.95f, k));
                if (rift != null)
                {
                    rift.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.6f, k * k);
                    rift.rectTransform.localEulerAngles = new Vector3(0f, 0f, 220f * k);
                }
                yield return null;
            }

            for (float t = 0f; t < flashSeconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(flash, Color.white, t / flashSeconds);
                yield return null;
            }
            SetAlpha(flash, Color.white, 1f);
        }

        public IEnumerator PlayIn(int fromAbsolute, int toAbsolute, string caption)
        {
            yield return Reveal(DeepBlue, 1f);
            SetText(captionText, caption, 1f);

            // 时钟逆时针越转越快，时间从“现在”滚回断点。
            float angle = 0f;
            for (float t = 0f; t < rollSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / rollSeconds);
                float eased = 1f - Mathf.Pow(1f - k, 3f);
                int shown = Mathf.RoundToInt(Mathf.Lerp(fromAbsolute, toAbsolute, eased));
                SetText(timeText, GameState.FormatAbsolute(shown), 1f);
                // ◀◀ 符号不能转（会变成 ▶▶），只做脉动；倒转感交给背景的潮流逆时针旋转。
                angle += Time.unscaledDeltaTime * Mathf.Lerp(60f, 420f, Mathf.Sin(k * Mathf.PI));
                if (clock != null) clock.rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(t * 14f));
                if (rift != null) rift.rectTransform.localEulerAngles = new Vector3(0f, 0f, 220f + angle);
                yield return null;
            }
            SetText(timeText, GameState.FormatAbsolute(toAbsolute), 1f);
            yield return Wait(holdSeconds);
            yield return FadeOut();
        }

        /// <summary>白光退去，露出下面的画面（回溯海岸），本视图随后隐藏。</summary>
        public IEnumerator RevealUnderlay(float seconds = 0.45f)
        {
            SetAlpha(tint, DeepBlue, 0f);
            SetAlpha(rift, Color.white, 0f);
            SetAlpha(clock, Color.white, 0f);
            SetText(timeText, "", 0f);
            SetText(captionText, "", 0f);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(flash, Color.white, 1f - t / seconds);
                yield return null;
            }
            SetAlpha(flash, Color.white, 0f);
            Hide();
        }

        /// <summary>白光盖住画面（之后接 PlayIn）。</summary>
        public IEnumerator CoverWithFlash(float seconds = 0.35f)
        {
            Show();
            SetAlpha(tint, DeepBlue, 0f);
            SetAlpha(rift, Color.white, 0f);
            SetAlpha(clock, Color.white, 0f);
            SetText(timeText, "", 0f);
            SetText(captionText, "", 0f);
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetAlpha(flash, Color.white, t / seconds);
                yield return null;
            }
            SetAlpha(flash, Color.white, 1f);
        }

        public IEnumerator PlayCaught(string detail)
        {
            yield return Reveal(CaughtRed, 0.92f);
            SetText(timeText, detail, 1f);
            SetText(captionText, "回溯断点追上了现在。潮钟不会再给下一次。", 1f);
            if (clock != null) clock.color = new Color(1f, 0.55f, 0.55f, 0.85f);

            var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            cam?.Shake(0.5f, 0.08f);
            yield return Wait(holdSeconds + 1.6f);
            yield return FadeOut();
        }

        // 白光退去，露出底色与时钟。
        private IEnumerator Reveal(Color background, float backgroundAlpha)
        {
            SetAlpha(tint, background, backgroundAlpha);
            SetAlpha(clock, Color.white, 0f);
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.35f;
                SetAlpha(flash, Color.white, 1f - k);
                SetAlpha(clock, Color.white, k);
                SetAlpha(rift, Color.white, Mathf.Lerp(0.95f, 0.45f, k));
                yield return null;
            }
            SetAlpha(flash, Color.white, 0f);
            SetAlpha(clock, Color.white, 1f);
        }

        private IEnumerator FadeOut()
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                if (group != null) group.alpha = 1f - t / fadeSeconds;
                yield return null;
            }
            Hide();
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private void Show()
        {
            if (root != null) root.SetActive(true);
            if (group != null) group.alpha = 1f;
            if (clock != null) { clock.color = Color.white; clock.rectTransform.localScale = Vector3.one; clock.rectTransform.localEulerAngles = Vector3.zero; }
            if (rift != null) rift.rectTransform.localScale = Vector3.one;
        }

        private static void SetAlpha(Graphic g, Color c, float a)
        {
            if (g == null) return;
            c.a = a;
            g.color = c;
        }

        private static void SetText(Text text, string value, float alpha)
        {
            if (text == null) return;
            text.text = value;
            var c = text.color;
            c.a = alpha;
            text.color = c;
        }
    }
}
