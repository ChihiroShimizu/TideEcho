using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>全屏闪光（相机快门、撞击等）。Image 在场景 Canvas 里，平时透明且不接收射线。</summary>
    [RequireComponent(typeof(Image))]
    public class ScreenFlash : MonoBehaviour
    {
        public static ScreenFlash Instance { get; private set; }

        private Image _image;
        private Coroutine _routine;

        private void Awake()
        {
            Instance = this;
            _image = GetComponent<Image>();
            _image.raycastTarget = false;
            SetAlpha(0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Flash(Color color, float peakAlpha, float duration)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(FlashRoutine(color, peakAlpha, Mathf.Max(0.05f, duration)));
        }

        private IEnumerator FlashRoutine(Color color, float peak, float duration)
        {
            _image.color = new Color(color.r, color.g, color.b, peak);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                SetAlpha(peak * (1f - t / duration));
                yield return null;
            }
            SetAlpha(0f);
            _routine = null;
        }

        private void SetAlpha(float a)
        {
            var c = _image.color;
            c.a = a;
            _image.color = c;
        }
    }
}
