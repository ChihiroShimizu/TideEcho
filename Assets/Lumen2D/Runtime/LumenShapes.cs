using System.Collections.Generic;
using UnityEngine;

namespace Lumen2D
{
    /// <summary>光的形状：画面用的贴图和玩法用的衰减共用同一套公式。</summary>
    public static class LumenShapes
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>d = 距离 / 半径（0–1），inner = 中心不衰减的比例。</summary>
        public static float Radial(float d, float inner)
        {
            if (d >= 1f) return 0f;
            float t = Mathf.Clamp01((d - inner) / Mathf.Max(0.0001f, 1f - inner));
            float a = 1f - t;
            return a * a;
        }

        /// <summary>扇形边缘的柔化：角度偏离 ≤ half 时为 1，向外 6° 内渐隐。</summary>
        public static float ConeEdge(float angleFromCenter, float half)
        {
            const float soft = 6f;
            if (angleFromCenter <= half - soft) return 1f;
            if (angleFromCenter >= half) return 0f;
            return Mathf.InverseLerp(half, half - soft, angleFromCenter);
        }

        public static Sprite RadialSprite(float inner)
        {
            string key = "r" + Mathf.RoundToInt(inner * 100);
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            const int n = 128;
            var tex = NewTex(n, key);
            var px = new Color32[n * n];
            float h = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - h) * (x + 0.5f - h) + (y + 0.5f - h) * (y + 0.5f - h)) / h;
                    px[y * n + x] = Gray(Radial(d, inner));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            s.name = "Lumen_" + key;
            Cache[key] = s;
            return s;
        }

        /// <summary>扇形，顶点在贴图中心，朝 +X。</summary>
        public static Sprite ConeSprite(float angle, float inner)
        {
            string key = "c" + Mathf.RoundToInt(angle) + "_" + Mathf.RoundToInt(inner * 100);
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            const int n = 256;
            var tex = NewTex(n, key);
            var px = new Color32[n * n];
            float h = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - h, dy = y + 0.5f - h;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / h;
                    float a = Radial(d, inner);
                    if (a > 0f) a *= ConeEdge(Mathf.Abs(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg), angle * 0.5f);
                    px[y * n + x] = Gray(a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
            s.name = "Lumen_" + key;
            Cache[key] = s;
            return s;
        }

        private static Texture2D NewTex(int n, string name) =>
            new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Lumen_" + name, hideFlags = HideFlags.DontSave };

        private static Color32 Gray(float a)
        {
            byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
            return new Color32(255, 255, 255, b);
        }
    }
}
