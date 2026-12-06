using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 地图上可拾取物的小图标（48×48 程序像素画）。
    /// 按“图标类别”生成，同一类别全游戏只生成一张贴图（通过 ProceduralSprites 缓存）。
    /// </summary>
    public static class PickupIconFactory
    {
        public enum Kind { Shell, Camera, Photo, Negative, Paper, Shard }

        public static Kind Classify(string evidenceId, string displayName)
        {
            string key = ((evidenceId ?? "") + " " + (displayName ?? "")).ToLowerInvariant();
            string name = displayName ?? "";
            if (key.Contains("shell") || name.Contains("贝壳")) return Kind.Shell;
            if (key.Contains("camera") || name.Contains("相机")) return Kind.Camera;
            if (key.Contains("photo") || name.Contains("照片")) return Kind.Photo;
            if (key.Contains("negative") || name.Contains("底片")) return Kind.Negative;
            if (key.Contains("note") || name.Contains("便条") || name.Contains("时刻表") || name.Contains("告示")) return Kind.Paper;
            return Kind.Shard;
        }

        public static Sprite Get(string evidenceId, string displayName)
        {
            return Get(Classify(evidenceId, displayName));
        }

        public static Sprite Get(Kind kind)
        {
            return ProceduralSprites.Get("pickup." + kind, () => Build(kind));
        }

        private static Sprite Build(Kind kind)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            Clear(texture, size);

            switch (kind)
            {
                case Kind.Shell: DrawShell(texture); break;
                case Kind.Camera: DrawCamera(texture); break;
                case Kind.Photo: DrawPhoto(texture); break;
                case Kind.Negative: DrawNegative(texture); break;
                case Kind.Paper: DrawPaper(texture); break;
                default: DrawClueShard(texture); break;
            }

            texture.Apply(false, true); // 上传后丢弃 CPU 副本，省内存
            // PPU 22：48px ≈ 2.2 单位，乘以调查点默认 iconScale 0.22 ≈ 0.48 单位（约半个角色高）。
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.45f), 22f);
        }

        private static void Clear(Texture2D texture, int size)
        {
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, clear);
            }
        }

        private static void DrawShell(Texture2D texture)
        {
            var outline = new Color(0.36f, 0.24f, 0.22f, 1f);
            var shadow = new Color(0.63f, 0.42f, 0.36f, 1f);
            var fill = new Color(0.95f, 0.76f, 0.58f, 1f);
            var light = new Color(1f, 0.91f, 0.72f, 1f);

            for (int y = 11; y <= 34; y++)
            {
                for (int x = 9; x <= 39; x++)
                {
                    float dx = (x - 24f) / 16f;
                    float dy = (y - 16f) / 18f;
                    bool fan = dx * dx + dy * dy < 1f && y >= 14;
                    bool baseCut = y < 17 && Mathf.Abs(x - 24f) > 8f;
                    if (!fan || baseCut) continue;

                    bool edge = dx * dx + dy * dy > 0.82f || y <= 16;
                    texture.SetPixel(x, y, edge ? outline : y < 22 ? shadow : fill);
                }
            }

            for (int i = -3; i <= 3; i++)
            {
                DrawLine(texture, 24, 16, 24 + i * 4, 33, outline);
                DrawLine(texture, 24, 17, 24 + i * 3, 30, light);
            }

            FillRect(texture, 17, 12, 31, 17, outline);
            FillRect(texture, 19, 14, 29, 17, shadow);
        }

        private static void DrawCamera(Texture2D texture)
        {
            var outline = new Color(0.12f, 0.15f, 0.17f, 1f);
            var body = new Color(0.20f, 0.27f, 0.32f, 1f);
            var top = new Color(0.42f, 0.49f, 0.52f, 1f);
            var lens = new Color(0.10f, 0.18f, 0.22f, 1f);
            var glass = new Color(0.52f, 0.88f, 0.95f, 1f);

            FillRect(texture, 10, 17, 38, 33, outline);
            FillRect(texture, 12, 19, 36, 31, body);
            FillRect(texture, 15, 14, 27, 19, outline);
            FillRect(texture, 17, 15, 25, 19, top);
            FillCircle(texture, 24, 25, 8, outline);
            FillCircle(texture, 24, 25, 6, lens);
            FillCircle(texture, 22, 27, 2, glass);
            FillRect(texture, 31, 20, 35, 23, glass);
        }

        private static void DrawPhoto(Texture2D texture)
        {
            var outline = new Color(0.25f, 0.22f, 0.20f, 1f);
            var paper = new Color(0.94f, 0.88f, 0.73f, 1f);
            var sea = new Color(0.39f, 0.61f, 0.70f, 1f);
            var sky = new Color(0.72f, 0.84f, 0.84f, 1f);
            var mark = new Color(0.28f, 0.34f, 0.36f, 1f);

            FillRotatedRect(texture, 24f, 24f, 24f, 18f, -10f, outline);
            FillRotatedRect(texture, 24f, 24f, 21f, 15f, -10f, paper);
            FillRotatedRect(texture, 24f, 26f, 16f, 5f, -10f, sky);
            FillRotatedRect(texture, 24f, 21f, 16f, 5f, -10f, sea);
            FillCircle(texture, 29, 28, 2, mark);
        }

        private static void DrawNegative(Texture2D texture)
        {
            var outline = new Color(0.08f, 0.10f, 0.12f, 1f);
            var film = new Color(0.18f, 0.21f, 0.24f, 0.96f);
            var frame = new Color(0.57f, 0.84f, 0.86f, 0.82f);

            FillRotatedRect(texture, 24f, 24f, 30f, 13f, 8f, outline);
            FillRotatedRect(texture, 24f, 24f, 27f, 10f, 8f, film);
            for (int i = -1; i <= 1; i++)
                FillRotatedRect(texture, 24f + i * 8f, 24f, 5f, 7f, 8f, frame);
        }

        private static void DrawPaper(Texture2D texture)
        {
            var outline = new Color(0.34f, 0.28f, 0.22f, 1f);
            var paper = new Color(0.92f, 0.84f, 0.66f, 1f);
            var line = new Color(0.45f, 0.50f, 0.48f, 1f);
            var seal = new Color(0.72f, 0.23f, 0.18f, 1f);

            FillRotatedRect(texture, 24f, 24f, 20f, 27f, 6f, outline);
            FillRotatedRect(texture, 24f, 24f, 17f, 24f, 6f, paper);
            DrawLine(texture, 18, 28, 29, 29, line);
            DrawLine(texture, 18, 24, 30, 25, line);
            DrawLine(texture, 19, 20, 27, 21, line);
            FillCircle(texture, 29, 17, 3, seal);
        }

        private static void DrawClueShard(Texture2D texture)
        {
            var outline = new Color(0.18f, 0.25f, 0.27f, 1f);
            var fill = new Color(0.60f, 0.85f, 0.88f, 0.9f);
            var light = new Color(0.92f, 1f, 0.94f, 0.95f);

            FillCircle(texture, 24, 24, 10, outline);
            FillCircle(texture, 24, 24, 8, fill);
            FillCircle(texture, 21, 27, 3, light);
        }

        private static void FillRect(Texture2D texture, int xMin, int yMin, int xMax, int yMax, Color color)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                    SetPixelSafe(texture, x, y, color);
            }
        }

        private static void FillCircle(Texture2D texture, int cx, int cy, int radius, Color color)
        {
            int r2 = radius * radius;
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx;
                    int dy = y - cy;
                    if (dx * dx + dy * dy <= r2) SetPixelSafe(texture, x, y, color);
                }
            }
        }

        private static void FillRotatedRect(Texture2D texture, float cx, float cy, float width, float height, float degrees, Color color)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;

            for (int y = 0; y < 48; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    float px = x - cx;
                    float py = y - cy;
                    float localX = px * cos + py * sin;
                    float localY = -px * sin + py * cos;
                    if (Mathf.Abs(localX) <= halfW && Mathf.Abs(localY) <= halfH)
                        SetPixelSafe(texture, x, y, color);
                }
            }
        }

        private static void DrawLine(Texture2D texture, int x0, int y0, int x1, int y1, Color color)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            while (true)
            {
                SetPixelSafe(texture, x0, y0, color);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private static void SetPixelSafe(Texture2D texture, int x, int y, Color color)
        {
            if (x < 0 || x >= texture.width || y < 0 || y >= texture.height) return;
            texture.SetPixel(x, y, color);
        }
    }
}
