using System.Collections.Generic;
using UnityEngine;

namespace Lumen2D
{
    /// <summary>
    /// 2D 亮度系统（内置渲染管线）。挂在主相机上即可：
    ///   1. 一台跟随主相机的“光照相机”只渲染 lightLayer 上的光源，叠加进一张低分辨率光照贴图；
    ///   2. 主相机前的一块全屏面片把画面乘以（环境光 + 光照贴图）。
    /// 环境光 = 当前区域（LumenZone）能吃到的天空光（LumenSky：时间 × 天气）+ 最低亮度。
    /// 玩法查询：SampleLight / SampleVisibility 和画面用同一套公式。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(Camera))]
    public class LumenManager : MonoBehaviour
    {
        public static LumenManager Instance { get; private set; }

        [Header("天空")]
        public LumenSky sky = new LumenSky();

        [Header("渲染")]
        [Tooltip("光源用的图层（主相机不渲染它）。默认用 31 号，不需要在 Tags & Layers 里命名。")]
        [Range(8, 31)] public int lightLayer = 31;
        [Range(0.1f, 1f), Tooltip("光照贴图分辨率（相对屏幕）。")] public float resolutionScale = 0.5f;
        [Tooltip("合成面片的排序（要高于所有世界物体，低于 UI）。")] public int sortingOrder = 30000;
        [Tooltip("光照贴图上下颠倒时勾上（不同图形 API）。")] public bool flipY;

        [Header("没有区域时")]
        public Color defaultFloor = new Color(0.025f, 0.03f, 0.05f, 1f);

        /// <summary>游戏提供的时间 / 天气。为空时找场景里的 LumenSimpleClock。</summary>
        public ILumenEnvironment Environment { get; set; }

        public Color SkyColor { get; private set; } = Color.white;
        /// <summary>天空亮度 0–1（灯笼什么时候亮之类用）。</summary>
        public float SkyLevel { get; private set; } = 1f;
        public Color Ambient { get; private set; } = Color.white;
        /// <summary>屏幕空间的光照贴图（只有灯光，不含环境光），和主相机画面对齐。其他系统（如水面倒影）可以读它。</summary>
        public RenderTexture LightTexture => _rt;
        public LumenZone CurrentZone => _forcedZone != null ? _forcedZone : _autoZone;

        private static readonly List<LumenLight> Lights = new List<LumenLight>();
        private static readonly List<LumenZone> Zones = new List<LumenZone>();
        public static IReadOnlyList<LumenLight> AllLights => Lights;

        private Camera _main;
        private Camera _lightCamera;
        private RenderTexture _rt;
        private MeshRenderer _overlay;
        private Material _composite;
        private Material _additive;
        private LumenZone _forcedZone;
        private LumenZone _autoZone;
        private bool _forcedSet;

        internal static void Register(LumenLight l) { if (!Lights.Contains(l)) Lights.Add(l); }
        internal static void Unregister(LumenLight l) => Lights.Remove(l);
        internal static void Register(LumenZone z) { if (!Zones.Contains(z)) Zones.Add(z); }
        internal static void Unregister(LumenZone z) => Zones.Remove(z);

        /// <summary>指定当前区域（null = 回到按镜头位置自动选择）。</summary>
        public void SetZone(LumenZone zone)
        {
            _forcedZone = zone;
            _forcedSet = zone != null;
        }

        private void Awake()
        {
            Instance = this;
            _main = GetComponent<Camera>();
            _main.cullingMask &= ~(1 << lightLayer);

            var compositeShader = Shader.Find("Lumen2D/Composite");
            var additiveShader = Shader.Find("Lumen2D/LightAdditive");
            if (compositeShader == null || additiveShader == null)
            {
                Debug.LogError("[Lumen2D] 找不到 shader（Lumen2D/Runtime/Resources/Lumen2D）。");
                enabled = false;
                return;
            }
            _composite = new Material(compositeShader) { hideFlags = HideFlags.DontSave };
            _additive = new Material(additiveShader) { hideFlags = HideFlags.DontSave };

            var camGo = new GameObject("Lumen2D_LightCamera") { hideFlags = HideFlags.DontSave };
            camGo.transform.SetParent(transform, false);
            _lightCamera = camGo.AddComponent<Camera>();
            _lightCamera.CopyFrom(_main);
            _lightCamera.cullingMask = 1 << lightLayer;
            _lightCamera.clearFlags = CameraClearFlags.SolidColor;
            _lightCamera.backgroundColor = Color.black;
            _lightCamera.depth = _main.depth - 1;
            _lightCamera.allowHDR = false;
            _lightCamera.allowMSAA = false;

            var quad = new GameObject("Lumen2D_Composite") { hideFlags = HideFlags.DontSave };
            quad.transform.SetParent(transform, false);
            quad.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
            _overlay = quad.AddComponent<MeshRenderer>();
            _overlay.sharedMaterial = _composite;
            _overlay.sortingOrder = sortingOrder;
            _overlay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _overlay.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_composite != null) Destroy(_composite);
            if (_additive != null) Destroy(_additive);
        }

        private void OnDisable()
        {
            if (_overlay != null) _overlay.enabled = false;
            if (_lightCamera != null) _lightCamera.enabled = false;
        }

        private void OnEnable()
        {
            if (_overlay != null) _overlay.enabled = true;
            if (_lightCamera != null) _lightCamera.enabled = true;
        }

        private void LateUpdate()
        {
            if (_main == null || _composite == null) return;

            // 天空
            var env = Environment;
            if (env == null)
            {
                var clock = FindObjectOfType<LumenSimpleClock>();
                if (clock != null) Environment = env = clock;
            }
            SkyColor = sky.Evaluate(env);
            SkyLevel = Mathf.Clamp01(Luma(SkyColor));

            // 区域
            if (!_forcedSet) _autoZone = PickZone(_main.transform.position);
            var zone = CurrentZone;
            Ambient = zone != null ? zone.Ambient(SkyColor) : defaultFloor + SkyColor;

            // 光源
            for (int i = Lights.Count - 1; i >= 0; i--)
            {
                var l = Lights[i];
                if (l == null) { Lights.RemoveAt(i); continue; }
                l.Tick(SkyLevel, SkyColor, lightLayer, _additive);
            }

            // 光照相机 + 贴图
            int w = Mathf.Max(16, Mathf.RoundToInt(_main.pixelWidth * resolutionScale));
            int h = Mathf.Max(16, Mathf.RoundToInt(_main.pixelHeight * resolutionScale));
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) { _rt.Release(); Destroy(_rt); }
                _rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf) { name = "Lumen2D_LightMap", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                _lightCamera.targetTexture = _rt;
                _composite.SetTexture("_LightTex", _rt);
            }
            _lightCamera.orthographic = _main.orthographic;
            _lightCamera.orthographicSize = _main.orthographicSize;
            _lightCamera.fieldOfView = _main.fieldOfView;
            _lightCamera.nearClipPlane = _main.nearClipPlane;
            _lightCamera.farClipPlane = _main.farClipPlane;
            _lightCamera.transform.localPosition = Vector3.zero;
            _lightCamera.transform.localRotation = Quaternion.identity;

            // 合成面片：紧贴近裁剪面，铺满视野
            float z = _main.nearClipPlane + 0.05f;
            float hh = _main.orthographic ? _main.orthographicSize : Mathf.Tan(_main.fieldOfView * 0.5f * Mathf.Deg2Rad) * z;
            _overlay.transform.localPosition = new Vector3(0f, 0f, z);
            _overlay.transform.localRotation = Quaternion.identity;
            _overlay.transform.localScale = new Vector3(hh * 2f * _main.aspect * 1.02f, hh * 2f * 1.02f, 1f);
            _overlay.sortingOrder = sortingOrder;
            _composite.SetColor("_Ambient", Ambient);
            _composite.SetFloat("_FlipY", flipY ? 1f : 0f);
        }

        private static Mesh QuadMesh()
        {
            var m = new Mesh { name = "Lumen2D_Quad", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);   // 永远不被视锥剔除
            return m;
        }

        private LumenZone PickZone(Vector2 p)
        {
            LumenZone best = null;
            foreach (var z in Zones)
                if (z != null && z.isActiveAndEnabled && z.ContainsPoint(p) && (best == null || z.priority > best.priority)) best = z;
            return best;
        }

        // ---------------- 玩法查询 ----------------

        /// <summary>某点的光（环境光 + 所有灯），线性 RGB。</summary>
        public Color SampleLight(Vector2 worldPos)
        {
            Color c = Ambient;
            for (int i = 0; i < Lights.Count; i++)
                if (Lights[i] != null) c += Lights[i].Evaluate(worldPos, SkyColor);
            return c;
        }

        /// <summary>某点的能见度 0–1（亮度）。</summary>
        public float SampleVisibility(Vector2 worldPos) => Mathf.Clamp01(Luma(SampleLight(worldPos)));

        public static float Luma(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
    }
}
