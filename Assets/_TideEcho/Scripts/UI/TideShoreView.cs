using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// 回溯海岸（独立 Canvas，平时隐藏）：澄人背对镜头站在夜里的海岸，潮水随潮位逼近。
    /// 潮位 0 时海线在画面上方远处；潮位到浸透线时海线越过他的脚 = 失败。
    /// 由 RewindTransitionView 的白光遮住时 Prepare，白光退去后 Play。
    /// 节点引用由“Tide Echo/Setup/Setup Screen Effects UI”生成。
    /// </summary>
    public class TideShoreView : MonoBehaviour
    {
        public GameObject root;
        public CanvasGroup group;
        [Tooltip("海面（锚在顶部，高度 = 潮线位置）。泡沫、湿沙是它的子物体，贴在底边。")]
        public RectTransform sea;
        public Image foam;
        public Image sumito;
        public Image darken;
        public Text tideText;
        public Text captionText;
        public Sprite[] idleFrames;
        [Tooltip("泡沫的循环帧（可留空，则只有一张静态泡沫）。")]
        public Sprite[] foamFrames;
        [Tooltip("浸透时澄人的姿势（水没过脚踝）。")]
        public Sprite soakedSprite;
[Header("布局（参考分辨率 1920×1080，从画面底部算起）")]
        [Tooltip("潮位 0 时海线离底部的高度。")]
        public float farEdgeY = 820f;
        [Tooltip("澄人脚的位置：潮线到这里就是浸透。")]
        public float feetY = 230f;
        [Tooltip("浸透时海线最终停在的位置（越过脚面）。")]
        public float soakedEdgeY = 150f;

        [Header("时长（秒）")]
        public float settleSeconds = 0.6f;
        public float riseSeconds = 1.8f;
        public float holdSeconds = 2.4f;
        public float soakSeconds = 1.6f;

        [Header("浪")]
        public float waveAmplitude = 16f;
        public float waveSpeed = 1.25f;

        public static TideShoreView Instance { get; private set; }

        private float _edgeY;
        private float _waveTime;
        private float _frameTime;
        private int _frame;
        private bool _soaked;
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

        public float EdgeForTide(int tide, int tideMax)
        {
            float k = tideMax > 0 ? Mathf.Clamp01((float)tide / tideMax) : 0f;
            return Mathf.Lerp(farEdgeY, feetY, k);
        }

        /// <summary>在白光后面摆好画面：潮线停在回溯前的潮位。</summary>
        public void Prepare(int tideBefore, int tideMax)
        {
            if (root != null) root.SetActive(true);
            if (group != null) group.alpha = 1f;
            _edgeY = EdgeForTide(tideBefore, tideMax);
            _waveTime = 0f;
            SetAlpha(darken, 0f);
            if (sumito != null) sumito.color = Color.white;
            _soaked = false;
            SetText(tideText, "潮位 " + tideBefore + " / " + tideMax, 0.85f);
            SetText(captionText, "", 0f);
            ApplyEdge();
        }

        /// <summary>潮水从 tideBefore 涨到 tideAfter；soaked = 漫过脚面（失败）。</summary>
        public IEnumerator Play(int tideBefore, int tideAfter, int tideMax, bool soaked, string caption)
        {
            yield return Wait(settleSeconds);

            float from = _edgeY;
            float to = soaked ? feetY : EdgeForTide(tideAfter, tideMax);
            if (!Mathf.Approximately(from, to))
            {
                for (float t = 0f; t < riseSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / riseSeconds);
                    _edgeY = Mathf.Lerp(from, to, k);
                    SetText(tideText, "潮位 " + Mathf.RoundToInt(Mathf.Lerp(tideBefore, tideAfter, k)) + " / " + tideMax, 0.85f);
                    yield return null;
                }
                _edgeY = to;
            }
            SetText(tideText, "潮位 " + tideAfter + " / " + tideMax, 0.85f);

            if (soaked)
            {
                _soaked = true;
                if (sumito != null && soakedSprite != null) sumito.sprite = soakedSprite;
                for (float t = 0f; t < soakSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = t / soakSeconds;
                    _edgeY = Mathf.Lerp(feetY, soakedEdgeY, Mathf.SmoothStep(0f, 1f, k));
                    SetAlpha(darken, 0.65f * k);
                    if (sumito != null) sumito.color = Color.Lerp(Color.white, new Color(0.45f, 0.6f, 0.85f, 1f), k);
                    yield return null;
                }
                yield return FadeText(captionText, "潮水漫过了脚踝。\n没有下一次了。", 0.5f);
                yield return Wait(holdSeconds);
                yield break;
            }

            if (!string.IsNullOrEmpty(caption))
            {
                yield return FadeText(captionText, caption, 0.4f);
                yield return Wait(holdSeconds);
            }
        }

        private void Update()
        {
            if (root == null || !root.activeSelf) return;
            _waveTime += Time.unscaledDeltaTime * waveSpeed;
            ApplyEdge();

            _frameTime += Time.unscaledDeltaTime;
            if (_frameTime >= 0.22f)
            {
                _frameTime = 0f;
                _frame++;
                if (!_soaked && sumito != null && idleFrames != null && idleFrames.Length > 0)
                    sumito.sprite = idleFrames[_frame % idleFrames.Length];
                if (foam != null && foamFrames != null && foamFrames.Length > 0)
                    foam.sprite = foamFrames[_frame % foamFrames.Length];
            }
        }

        // 海面高度 = 画布高度 - 潮线；浪 = 两个正弦叠加，让海线一进一退。
        private void ApplyEdge()
        {
            if (sea == null) return;
            var canvasRect = sea.parent as RectTransform;
            float canvasHeight = canvasRect != null ? canvasRect.rect.height : 1080f;
            float wave = (Mathf.Sin(_waveTime) * 0.7f + Mathf.Sin(_waveTime * 2.3f + 1.1f) * 0.3f) * waveAmplitude;
            float edge = _edgeY + wave;
            sea.sizeDelta = new Vector2(sea.sizeDelta.x, Mathf.Max(0f, canvasHeight - edge));
            if (foam != null)
            {
                var c = foam.color;
                c.a = 0.75f + 0.25f * Mathf.Sin(_waveTime * 1.7f);
                foam.color = c;
            }
        }

        private IEnumerator FadeText(Text text, string value, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                SetText(text, value, t / seconds);
                yield return null;
            }
            SetText(text, value, 1f);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private static void SetAlpha(Graphic g, float a)
        {
            if (g == null) return;
            var c = g.color;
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
