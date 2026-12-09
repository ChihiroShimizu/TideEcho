using UnityEngine;

namespace Water2D
{
    /// <summary>程序生成的可平铺噪声贴图（RGBA 四个通道各是一层 fBm），所有水面共用。</summary>
    public static class WaterNoise
    {
        private static Texture2D _texture;

        public static Texture2D Texture
        {
            get
            {
                if (_texture == null) _texture = Build(256, 1234);
                return _texture;
            }
        }

        private static Texture2D Build(int size, int seed)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Water2D_Noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var rng = new System.Random(seed);
            float[][] lattices = new float[4][];
            int[] baseCells = { 4, 5, 6, 12 };   // A 通道更细，用来做碎闪
            for (int c = 0; c < 4; c++)
            {
                lattices[c] = new float[64 * 64];
                for (int i = 0; i < lattices[c].Length; i++) lattices[c][i] = (float)rng.NextDouble();
            }

            var pixels = new Color32[size * size];
            var ch = new byte[4];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                for (int c = 0; c < 4; c++)
                {
                    float sum = 0f, amp = 0.5f, norm = 0f;
                    int cells = baseCells[c];
                    for (int o = 0; o < 4; o++)
                    {
                        sum += amp * Value(lattices[c], u * cells, v * cells, cells);
                        norm += amp;
                        amp *= 0.5f;
                        cells *= 2;
                    }
                    ch[c] = (byte)Mathf.Clamp(Mathf.RoundToInt(sum / norm * 255f), 0, 255);
                }
                pixels[y * size + x] = new Color32(ch[0], ch[1], ch[2], ch[3]);
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // 周期为 period 的平滑值噪声（格点在 64x64 表里取模）。
        private static float Value(float[] lattice, float x, float y, int period)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = L(lattice, x0, y0, period), b = L(lattice, x0 + 1, y0, period);
            float c = L(lattice, x0, y0 + 1, period), d = L(lattice, x0 + 1, y0 + 1, period);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float L(float[] lattice, int x, int y, int period)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            return lattice[(y % 64) * 64 + (x % 64)];
        }
    }
}
