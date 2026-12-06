using UnityEngine;

namespace TideEcho
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class InteractionHintVfx : MonoBehaviour
    {
        [Header("Legacy Frame Animation")]
        public bool useLegacyFrames;
        public Sprite[] frames;
        public float fps = 10f;

        [Header("Pickup Aura")]
        public Color glowColor = new Color(0.55f, 0.94f, 1f, 0.34f);
        public Color ringColor = new Color(0.88f, 1f, 0.94f, 0.42f);
        public Color sparkleColor = new Color(1f, 0.98f, 0.76f, 0.86f);
        public float bobAmplitude = 0.025f;
        public float bobSpeed = 1.65f;
        public float pulseAlphaMin = 0.22f;
        public float pulseAlphaMax = 0.48f;
        public float ringPulseScale = 0.08f;
        public float sparkleRise = 0.28f;
        public int sortingOrderBase = 21;

        private SpriteRenderer _renderer;
        private SpriteRenderer _ringRenderer;
        private SpriteRenderer[] _sparkleRenderers;
        private Vector3 _startLocalPosition;
        private float _timer;
        private int _frame;
        public const string RingName = "SoftRing";
        public static readonly string[] SparkleNames = { "Sparkle_A", "Sparkle_B", "Sparkle_C" };

        // 程序生成的光晕贴图统一放在 ProceduralSprites 缓存里，全游戏共用一份。
        private static Sprite GlowSprite => ProceduralSprites.Get("hint.glow", CreateSoftCircleSprite);
        private static Sprite RingSprite => ProceduralSprites.Get("hint.ring", CreateRingSprite);
        private static Sprite SparkleSprite => ProceduralSprites.Get("hint.sparkle", CreateSparkleSprite);
        private bool _visible; // 首次被任何相机渲染时 Unity 会调用 OnBecameVisible

        private void OnBecameVisible() { _visible = true; }
        private void OnBecameInvisible() { _visible = false; }

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _startLocalPosition = transform.localPosition;
            EnsureLayeredSprites();
        }

        private void OnEnable()
        {
            // 起始位置只在 Awake 记录一次；重新显示时不能用浮动中的位置，否则会越飘越高。
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            EnsureLayeredSprites();
        }

        private void Update()
        {
            // 不在镜头内（其他区域、画面外）就不做每帧动画。
            if (_renderer == null || !_visible) return;

            if (useLegacyFrames && frames != null && frames.Length > 0)
            {
                _timer += Time.deltaTime;
                if (_timer >= 1f / Mathf.Max(1f, fps))
                {
                    _timer = 0f;
                    _frame = (_frame + 1) % frames.Length;
                    ApplyFrame();
                }
            }

            float wave = Mathf.Sin(Time.time * bobSpeed);
            transform.localPosition = _startLocalPosition + Vector3.up * (wave * bobAmplitude);

            float pulse = (wave + 1f) * 0.5f;
            SetRendererColor(_renderer, glowColor, Mathf.Lerp(pulseAlphaMin, pulseAlphaMax, pulse));

            if (_ringRenderer != null)
            {
                float ringScale = 1f + Mathf.Sin(Time.time * (bobSpeed * 0.72f) + 0.9f) * ringPulseScale;
                _ringRenderer.transform.localScale = Vector3.one * ringScale;
                SetRendererColor(_ringRenderer, ringColor, Mathf.Lerp(0.18f, 0.38f, 1f - pulse));
            }

            AnimateSparkles();
        }

        private void ApplyFrame()
        {
            if (_renderer != null && frames != null && frames.Length > 0)
            {
                _renderer.sprite = frames[Mathf.Clamp(_frame, 0, frames.Length - 1)];
            }
        }

        private void EnsureLayeredSprites()
        {
            if (_renderer == null) return;

            if (!useLegacyFrames || frames == null || frames.Length == 0)
                _renderer.sprite = GlowSprite;

            _renderer.sortingOrder = sortingOrderBase;
            SetRendererColor(_renderer, glowColor, pulseAlphaMin);

            if (_ringRenderer == null)
                _ringRenderer = CreateChildRenderer(RingName, RingSprite, sortingOrderBase + 1, Vector3.zero, Vector3.one * 1.05f);

            if (_sparkleRenderers == null || _sparkleRenderers.Length == 0)
            {
                _sparkleRenderers = new[]
                {
                    CreateChildRenderer(SparkleNames[0], SparkleSprite, sortingOrderBase + 4, new Vector3(-0.18f, 0.18f, 0f), Vector3.one * 0.42f),
                    CreateChildRenderer(SparkleNames[1], SparkleSprite, sortingOrderBase + 4, new Vector3(0.16f, 0.31f, 0f), Vector3.one * 0.32f),
                    CreateChildRenderer(SparkleNames[2], SparkleSprite, sortingOrderBase + 4, new Vector3(0.02f, 0.46f, 0f), Vector3.one * 0.25f)
                };
            }
        }

        /// <summary>编辑器制作 prefab 时调用：预先建好光圈和闪光子物体（贴图在运行时从缓存赋值）。</summary>
        public void BuildChildrenForPrefab()
        {
            CreateChildRenderer(RingName, null, sortingOrderBase + 1, Vector3.zero, Vector3.one * 1.05f);
            CreateChildRenderer(SparkleNames[0], null, sortingOrderBase + 4, new Vector3(-0.18f, 0.18f, 0f), Vector3.one * 0.42f);
            CreateChildRenderer(SparkleNames[1], null, sortingOrderBase + 4, new Vector3(0.16f, 0.31f, 0f), Vector3.one * 0.32f);
            CreateChildRenderer(SparkleNames[2], null, sortingOrderBase + 4, new Vector3(0.02f, 0.46f, 0f), Vector3.one * 0.25f);
        }

        private SpriteRenderer CreateChildRenderer(string childName, Sprite sprite, int sortingOrder, Vector3 localPosition, Vector3 localScale)
        {
            // prefab 里已经有同名子物体时直接复用，只在缺失时才创建（兼容旧 prefab）。
            var child = transform.Find(childName);
            GameObject go = child != null ? child.gameObject : new GameObject(childName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;

            var spriteRenderer = go.GetComponent<SpriteRenderer>();
            if (spriteRenderer == null) spriteRenderer = go.AddComponent<SpriteRenderer>();
            if (sprite != null) spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = sortingOrder;
            spriteRenderer.color = Color.clear;
            return spriteRenderer;
        }

        private void AnimateSparkles()
        {
            if (_sparkleRenderers == null) return;

            for (int i = 0; i < _sparkleRenderers.Length; i++)
            {
                var sparkle = _sparkleRenderers[i];
                if (sparkle == null) continue;

                float t = Mathf.Repeat(Time.time * (0.42f + i * 0.05f) + i * 0.31f, 1f);
                float x = Mathf.Sin((Time.time * 1.2f) + i * 2.4f) * 0.035f;
                sparkle.transform.localPosition = new Vector3(
                    i == 0 ? -0.18f + x : i == 1 ? 0.16f - x : 0.02f + x,
                    Mathf.Lerp(0.12f + i * 0.08f, 0.12f + i * 0.08f + sparkleRise, t),
                    0f);
                float alpha = Mathf.Sin(t * Mathf.PI);
                SetRendererColor(sparkle, sparkleColor, alpha * sparkleColor.a);
                sparkle.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * (22f + i * 9f));
            }
        }

        private static void SetRendererColor(SpriteRenderer renderer, Color color, float alpha)
        {
            if (renderer == null) return;
            color.a = alpha;
            renderer.color = color;
        }

        private static Sprite CreateSoftCircleSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var clear = new Color(0f, 0f, 0f, 0f);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float normalized = Vector2.Distance(new Vector2(x, y), center) / (size * 0.5f);
                    float alpha = Mathf.Clamp01(1f - normalized);
                    alpha = alpha * alpha * 0.78f;
                    texture.SetPixel(x, y, alpha <= 0.001f ? clear : new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateRingSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var clear = new Color(0f, 0f, 0f, 0f);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    float ring = 1f - Mathf.Clamp01(Mathf.Abs(distance - 22f) / 3.5f);
                    float innerGlow = Mathf.Clamp01(1f - distance / 24f) * 0.18f;
                    float alpha = Mathf.Max(ring * 0.72f, innerGlow);
                    texture.SetPixel(x, y, alpha <= 0.001f ? clear : new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite CreateSparkleSprite()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var clear = new Color(0f, 0f, 0f, 0f);
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float diamond = 1f - Mathf.Clamp01((Mathf.Abs(p.x) + Mathf.Abs(p.y)) / 11f);
                    float cross = Mathf.Max(
                        1f - Mathf.Abs(p.x) / 2.2f,
                        1f - Mathf.Abs(p.y) / 2.2f) * (1f - Mathf.Clamp01(p.magnitude / 14f));
                    float alpha = Mathf.Clamp01(Mathf.Max(diamond * 0.9f, cross * 0.65f));
                    texture.SetPixel(x, y, alpha <= 0.001f ? clear : new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
