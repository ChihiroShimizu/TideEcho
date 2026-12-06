using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 夜色：挂在主相机子物体上的全屏暗色精灵（Mask Interaction = Visible Outside Mask）。
    /// 手电筒的 SpriteMask 会在夜色上“挖”出光锥。亮度只随游戏时间变化（收到 StateChanged 才重算）。
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class NightLighting : MonoBehaviour
    {
        public Color nightColor = new Color(0.02f, 0.05f, 0.14f, 0.68f);
        [Tooltip("开始变暗 / 完全天黑的时刻（当天分钟）。")]
        public int duskStartMinute = 19 * 60;
        public int nightMinute = 21 * 60 + 30;
        public int dawnMinute = 5 * 60;
        public float fadeSpeed = 1.5f;

        private SpriteRenderer _renderer;
        private Camera _camera;
        private float _target;
        private float _current;

        public float Darkness => _current;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _renderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            _camera = GetComponentInParent<Camera>();
        }

        private void OnEnable()
        {
            GameEvents.StateChanged += Recalculate;
            Recalculate();
            _current = _target;
            ApplyColor();
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= Recalculate;
        }

        private void Recalculate()
        {
            var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
            if (state == null) { _target = 0f; return; }
            int m = state.loop.minuteOfDay;
            if (m >= nightMinute || m < dawnMinute) _target = 1f;
            else if (m >= duskStartMinute) _target = (m - duskStartMinute) / (float)(nightMinute - duskStartMinute);
            else _target = 0f;
        }

        private void LateUpdate()
        {
            var area = AreaManager.Instance != null ? AreaManager.Instance.CurrentArea : null;
            float factor = area != null ? area.nightDarkness : 1f;
            if (!Mathf.Approximately(factor, _areaFactor))
            {
                _areaFactor = factor;
                ApplyColor();
            }
            if (!Mathf.Approximately(_current, _target))
            {
                _current = Mathf.MoveTowards(_current, _target, fadeSpeed * Time.deltaTime);
                ApplyColor();
            }
            _renderer.enabled = _current > 0.001f;
            if (_renderer.enabled) FitToCamera();
        }

        private float _areaFactor = 1f;

        private void ApplyColor()
        {
            var c = nightColor;
            c.a *= _current * _areaFactor;
            _renderer.color = c;
        }

        // 覆盖整个可视范围（区域切换会改正交尺寸）。
        private void FitToCamera()
        {
            if (_camera == null || _renderer.sprite == null) return;
            float h = _camera.orthographicSize * 2.2f;
            float w = h * _camera.aspect;
            var size = _renderer.sprite.bounds.size;
            transform.localScale = new Vector3(w / Mathf.Max(0.0001f, size.x), h / Mathf.Max(0.0001f, size.y), 1f);
            transform.localPosition = new Vector3(0f, 0f, 1f);
        }
    }
}
