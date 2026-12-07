using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 夜色：挂在主相机子物体上的暗色精灵（Mask Interaction = Visible Outside Mask）。
    /// 手电筒的 SpriteMask 会在夜色上“挖”出光锥。
    ///
    /// 暗度 = 区域.baseDarkness − 区域.daylight × 室外光照（时间 × 天气，见 Weather），再乘区域的 nightDarkness。
    /// 夜色贴图是以玩家为中心的径向渐变：脚边稍微亮一点（眼睛适应黑暗），越远越黑，
    /// 所以漆黑的地方不开手电只能看清身边一小圈。
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class NightLighting : MonoBehaviour
    {
        public static NightLighting Instance { get; private set; }

        public Color nightColor = new Color(0.02f, 0.05f, 0.14f, 0.68f);
        [Tooltip("（旧字段，已改由 Weather 的时间表决定）")]
        public int duskStartMinute = 19 * 60;
        public int nightMinute = 21 * 60 + 30;
        public int dawnMinute = 5 * 60;
        public float fadeSpeed = 1.5f;

        [Header("玩家身边的可视范围（世界单位）")]
        [Tooltip("这个半径以内只剩 centerFactor 的暗度。")]
        public float clearRadius = 0.55f;
        [Tooltip("到这个半径恢复成全暗。")]
        public float fadeRadius = 1.9f;
        [Range(0f, 1f)] public float centerFactor = 0.35f;

        private SpriteRenderer _renderer;
        private Camera _camera;
        private float _current;
        private float _areaFactor = -1f;
        private MapArea _area;
        private Sprite _vignette;
        private float _builtFor;

        /// <summary>当前暗度 0–1（随时间、天气、区域变化，未乘区域倍数）。</summary>
        public float Darkness => _current;
        /// <summary>画面上实际的暗度（乘了区域倍数，可 &gt; 1）。用来判断“够不够亮、不用照也看得见”。</summary>
        public float EffectiveDarkness => _current * Mathf.Max(0f, _areaFactor);

        private void Awake()
        {
            Instance = this;
            _renderer = GetComponent<SpriteRenderer>();
            _renderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            _camera = GetComponentInParent<Camera>();
            if (_camera != null && _camera.GetComponentInChildren<WeatherView>(true) == null)
            {
                var go = new GameObject("WeatherView");
                go.transform.SetParent(_camera.transform, false);
                go.AddComponent<WeatherView>();
            }
        }

        private void OnEnable()
        {
            ReadArea();
            _current = Target();
            ApplyColor();
        }

        private float Target()
        {
            if (_area != null) return _area.CurrentDarkness();
            return Mathf.Clamp01(1f - Weather.OutsideLight());
        }

        private bool ReadArea()
        {
            var area = AreaManager.Instance != null ? AreaManager.Instance.CurrentArea : null;
            float factor = area != null ? area.nightDarkness : 1f;
            bool changed = area != _area || !Mathf.Approximately(factor, _areaFactor);
            _area = area;
            _areaFactor = factor;
            return changed;
        }

        private void LateUpdate()
        {
            bool areaChanged = ReadArea();
            float target = Target();
            if (areaChanged)
            {
                // 换区域时直接跳到目标亮度，不要在山洞门口慢慢变黑。
                _current = target;
                ApplyColor();
            }
            else if (!Mathf.Approximately(_current, target))
            {
                _current = Mathf.MoveTowards(_current, target, fadeSpeed * Time.deltaTime);
                ApplyColor();
            }
            _renderer.enabled = _current > 0.001f && _areaFactor > 0.001f;
            if (_renderer.enabled) Place();
        }

        private void ApplyColor()
        {
            var c = nightColor;
            c.a = Mathf.Clamp01(c.a * _current * Mathf.Max(0f, _areaFactor));
            _renderer.color = c;
        }

        // 以玩家为中心铺一张足够大的径向渐变，盖住整个镜头。
        private void Place()
        {
            if (_camera == null) return;
            float viewH = _camera.orthographicSize * 2f;
            float viewW = viewH * _camera.aspect;
            float cover = Mathf.Sqrt(viewW * viewW + viewH * viewH) * 2.2f;

            if (_vignette == null || !Mathf.Approximately(_builtFor, cover)) BuildVignette(cover);
            if (_renderer.sprite != _vignette) _renderer.sprite = _vignette;

            var player = PlayerController2D.Instance;
            Vector3 center = player != null ? player.transform.position + new Vector3(0f, -0.15f, 0f) : _camera.transform.position;
            transform.position = new Vector3(center.x, center.y, _camera.transform.position.z + 1f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        private void BuildVignette(float worldSize)
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "NightVignette"
            };
            float unitsPerPixel = worldSize / n;
            var px = new Color32[n * n];
            float half = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) * unitsPerPixel;
                    float t = Mathf.InverseLerp(clearRadius, fadeRadius, d);
                    t = t * t * (3f - 2f * t);
                    float a = Mathf.Lerp(centerFactor, 1f, t);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            if (_vignette != null) Destroy(_vignette.texture);
            _vignette = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / worldSize, 0, SpriteMeshType.FullRect);
            _builtFor = worldSize;
        }
    }
}
