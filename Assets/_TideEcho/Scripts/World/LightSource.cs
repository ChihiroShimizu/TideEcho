using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 场景里的小光源（例如璃的手机屏幕光）：在夜色上挖出一个圆形亮区，
    /// 范围内需要照亮才显形的调查点也会显形。
    /// </summary>
    public class LightSource : MonoBehaviour
    {
        public float radius = 1.4f;
        public Color glowColor = new Color(0.75f, 0.85f, 1f, 0.12f);

        private static readonly List<LightSource> Registry = new List<LightSource>();
        public static IReadOnlyList<LightSource> All => Registry;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Registry.Clear();

        private Transform _visual;

        private void OnEnable()
        {
            Registry.Add(this);
            EnsureVisual();
        }

        private void OnDisable() => Registry.Remove(this);

        public bool Covers(Vector2 p) => isActiveAndEnabled && ((Vector2)transform.position - p).sqrMagnitude <= radius * radius;

        private void EnsureVisual()
        {
            if (_visual != null) { _visual.localScale = Vector3.one * radius * 2f; return; }
            var go = new GameObject("Light");
            go.transform.SetParent(transform, false);
            _visual = go.transform;
            var sprite = CircleSprite();
            var mask = go.AddComponent<SpriteMask>();
            mask.sprite = sprite;
            mask.alphaCutoff = 0.25f;
            var glow = go.AddComponent<SpriteRenderer>();
            glow.sprite = sprite;
            glow.color = glowColor;
            glow.sortingOrder = 55;
            // 父物体可能被拉伸（剧情道具按矩形缩放），这里抵消掉
            var s = transform.lossyScale;
            go.transform.localScale = new Vector3(radius * 2f / Mathf.Max(0.0001f, s.x), radius * 2f / Mathf.Max(0.0001f, s.y), 1f);
        }

        private static Sprite CircleSprite()
        {
            return ProceduralSprites.Get("light_circle", () =>
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                float h = n * 0.5f;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Mathf.Sqrt((x + 0.5f - h) * (x + 0.5f - h) + (y + 0.5f - h) * (y + 0.5f - h)) / h;
                        float a = Mathf.Clamp01(1f - d);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Sqrt(a) * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            });
        }
    }
}

