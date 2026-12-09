using System;
using UnityEngine;

namespace Water2D
{
    /// <summary>水面外观参数。可以用预设（Preset），也可以在 Inspector 里逐项调。</summary>
    [Serializable]
    public class WaterStyle
    {
        [Header("波浪")]
        [Tooltip("每个世界单位的波纹密度。越大波纹越细。")] public float waveScale = 0.35f;
        public float waveSpeed = 1f;
        [Tooltip("折射扰动（贴图 UV）。")] public float distortion = 0.004f;
        public float caustics = 0.12f;

        [Header("颜色")]
        [Tooltip("深水处的冷色，a = 强度。")] public Color deepTint = new Color(0.55f, 0.75f, 0.9f, 0.25f);
        public float skyReflect = 0.12f;
        public float sunGlint = 0.35f;
        [Range(0f, 1f)] public float glintThreshold = 0.82f;

        [Header("岸边泡沫")]
        public Color foamColor = new Color(0.92f, 0.97f, 1f, 1f);
        public float foam = 0.55f;
        [Range(0.05f, 0.9f)] public float foamWidth = 0.45f;

        [Header("灯光倒影")]
        public float lightStreak = 0.55f;
        [Tooltip("光带长度（屏幕高度的比例）。")] public float lightStreakLength = 0.09f;
        public float lightStreakWobble = 0.012f;
        public float lightGlint = 0.9f;

        public enum Preset { SeaDay, SeaNight, CavePool, Pond }

        public static WaterStyle FromPreset(Preset preset)
        {
            var s = new WaterStyle();
            switch (preset)
            {
                case Preset.SeaNight:
                    s.caustics = 0.05f; s.skyReflect = 0.08f; s.sunGlint = 0.2f;
                    s.foam = 0.35f; s.lightStreak = 1.0f; s.lightStreakLength = 0.12f;
                    break;
                case Preset.CavePool:
                    s.waveScale = 0.6f; s.waveSpeed = 0.45f; s.distortion = 0.0025f;
                    s.caustics = 0.22f; s.skyReflect = 0.02f; s.sunGlint = 0.1f;
                    s.foam = 0.15f; s.foamWidth = 0.25f;
                    s.lightStreak = 0.7f; s.lightStreakLength = 0.06f; s.lightGlint = 1.2f;
                    break;
                case Preset.Pond:
                    s.waveScale = 0.8f; s.waveSpeed = 0.4f; s.distortion = 0.002f;
                    s.caustics = 0.04f; s.foam = 0f; s.sunGlint = 0.3f;
                    break;
            }
            return s;
        }

        public static bool TryParsePreset(string name, out Preset preset)
        {
            preset = Preset.SeaDay;
            if (string.IsNullOrEmpty(name)) return false;
            switch (name.Trim().ToLowerInvariant().Replace("_", "").Replace("-", ""))
            {
                case "seaday": case "sea": preset = Preset.SeaDay; return true;
                case "seanight": preset = Preset.SeaNight; return true;
                case "cavepool": case "cave": preset = Preset.CavePool; return true;
                case "pond": preset = Preset.Pond; return true;
                default: return false;
            }
        }
    }

    /// <summary>
    /// 把一张画好的地图（SpriteRenderer）里的水面变成会动的水。
    ///
    /// 需要一张和地图对齐的水面遮罩（R 通道：白 = 水，边缘最好是柔和渐变，用来做岸边泡沫）。
    /// 组件会在地图上方生成两层：
    ///   - 水面层：折射、焦散、天光、碎闪、泡沫、雨点涟漪（排序 = 地图 + surfaceOrderOffset）；
    ///   - 灯光倒影层：加法叠加，排在全屏光照合成之后（overlaySortingLayer / overlayOrder），
    ///     只有设置了 Water2DGlobals.SetLightTexture 才会出现。
    /// 激活时还会把自己的遮罩设为「当前水面」，供 WaterReflection2D 判断倒影。
    /// </summary>
    [ExecuteAlways]
    public class WaterSurface2D : MonoBehaviour
    {
        public SpriteRenderer target;
        public Texture2D waterMask;
        public WaterStyle style = new WaterStyle();

        [Header("排序")]
        public int surfaceOrderOffset = 1;
        [Tooltip("灯光倒影层要排在光照合成之后。")] public string overlaySortingLayer = "Default";
        public int overlayOrder = 30001;

        public static WaterSurface2D Active { get; private set; }

        private MeshRenderer _surface, _overlay;
        private Material _surfaceMat, _overlayMat;
        private Mesh _mesh;

        public void ApplyPreset(WaterStyle.Preset preset)
        {
            style = WaterStyle.FromPreset(preset);
            ApplyStyle();
        }

        private void OnEnable()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
            Build();
            if (Application.isPlaying) MakeActive();
        }

        private void OnDisable()
        {
            if (_surface != null) _surface.enabled = false;
            if (_overlay != null) _overlay.enabled = false;
            if (Active == this)
            {
                Active = null;
                Water2DGlobals.ClearActiveMask();
            }
        }

        private void OnDestroy()
        {
            DestroySafe(_surfaceMat);
            DestroySafe(_overlayMat);
            DestroySafe(_mesh);
            if (_surface != null) DestroySafe(_surface.gameObject);
            if (_overlay != null) DestroySafe(_overlay.gameObject);
        }

        private void LateUpdate()
        {
            Water2DGlobals.Tick();
            if (target == null || target.sprite == null || waterMask == null) return;
            if (_surface == null || _overlay == null) Build();
            SyncGeometry();
            if (Application.isPlaying && Active != this && target.isVisible) MakeActive();
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled) ApplyStyle();
        }

        /// <summary>把这块水面设为当前水面（角色倒影用它的遮罩）。</summary>
        public void MakeActive()
        {
            if (target == null || waterMask == null) return;
            Active = this;
            var b = target.bounds;
            Water2DGlobals.SetActiveMask(waterMask, new Rect(b.min.x, b.min.y, b.size.x, b.size.y));
        }

        private void Build()
        {
            if (target == null || target.sprite == null) return;

            var surfaceShader = Shader.Find("Water2D/Surface");
            var lightShader = Shader.Find("Water2D/LightReflection");
            if (surfaceShader == null || lightShader == null)
            {
                Debug.LogError("[Water2D] 找不到 shader（Water2D/Runtime/Resources/Water2D）。");
                enabled = false;
                return;
            }

            if (_surfaceMat == null) _surfaceMat = new Material(surfaceShader) { hideFlags = HideFlags.DontSave };
            if (_overlayMat == null) _overlayMat = new Material(lightShader) { hideFlags = HideFlags.DontSave };
            if (_mesh == null) _mesh = new Mesh { name = "Water2D_Quad", hideFlags = HideFlags.DontSave };

            if (_surface == null) _surface = CreateLayer("Water2D_Surface", _surfaceMat);
            if (_overlay == null) _overlay = CreateLayer("Water2D_LightReflection", _overlayMat);
            _surface.enabled = _overlay.enabled = true;

            _builtFor = null;
            ApplyStyle();
            SyncGeometry();
        }

        private MeshRenderer CreateLayer(string name, Material mat)
        {
            var existing = transform.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private Sprite _builtFor;

        private void SyncGeometry()
        {
            if (_mesh == null || target == null || target.sprite == null) return;
            var sprite = target.sprite;
            if (_surface != null)
            {
                _surface.sortingLayerID = target.sortingLayerID;
                _surface.sortingOrder = target.sortingOrder + surfaceOrderOffset;
            }
            if (_overlay != null)
            {
                _overlay.sortingLayerName = overlaySortingLayer;
                _overlay.sortingOrder = overlayOrder;
            }
            if (_builtFor == sprite && _mesh.vertexCount == 4) return;
            _builtFor = sprite;
            var b = sprite.bounds;   // 本地坐标
            _mesh.vertices = new[]
            {
                new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y),
                new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y)
            };
            _mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            _mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _mesh.RecalculateBounds();

            // 地图贴图里这张 Sprite 占的区域（图集时不是整张）
            var tex = sprite.texture;
            var r = sprite.textureRect;
            _surfaceMat.SetTexture("_MainTex", tex);
            _surfaceMat.SetVector("_MapRect", new Vector4(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height));
        }

        private void ApplyStyle()
        {
            if (_surfaceMat == null || _overlayMat == null) return;
            var s = style ?? new WaterStyle();
            var noise = WaterNoise.Texture;

            _surfaceMat.SetTexture("_MaskTex", waterMask);
            _surfaceMat.SetTexture("_NoiseTex", noise);
            _surfaceMat.SetFloat("_WaveScale", s.waveScale);
            _surfaceMat.SetFloat("_WaveSpeed", s.waveSpeed);
            _surfaceMat.SetFloat("_Distortion", s.distortion);
            _surfaceMat.SetFloat("_Caustics", s.caustics);
            _surfaceMat.SetColor("_DeepTint", s.deepTint);
            _surfaceMat.SetFloat("_SkyReflect", s.skyReflect);
            _surfaceMat.SetFloat("_GlintStrength", s.sunGlint);
            _surfaceMat.SetFloat("_GlintThreshold", s.glintThreshold);
            _surfaceMat.SetColor("_FoamColor", s.foamColor);
            _surfaceMat.SetFloat("_FoamStrength", s.foam);
            _surfaceMat.SetFloat("_FoamWidth", s.foamWidth);

            _overlayMat.SetTexture("_MaskTex", waterMask);
            _overlayMat.SetTexture("_NoiseTex", noise);
            _overlayMat.SetFloat("_WaveScale", s.waveScale);
            _overlayMat.SetFloat("_WaveSpeed", s.waveSpeed);
            _overlayMat.SetFloat("_StreakStrength", s.lightStreak);
            _overlayMat.SetFloat("_StreakLength", s.lightStreakLength);
            _overlayMat.SetFloat("_StreakWobble", s.lightStreakWobble);
            _overlayMat.SetFloat("_LightGlint", s.lightGlint);
        }

        private static void DestroySafe(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
