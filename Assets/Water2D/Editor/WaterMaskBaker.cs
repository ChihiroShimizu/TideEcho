using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Water2D.EditorTools
{
    /// <summary>
    /// 从地图原画按颜色生成水面遮罩（白 = 水，边缘柔化）。
    /// 适合白天的海和池塘；夜景或屋顶也是蓝色的图，建议用「包含矩形」限定范围，或在画图软件里修一下。
    /// 菜单：Tools / Water2D / Water Mask Baker
    /// </summary>
    public class WaterMaskBaker : EditorWindow
    {
        private Texture2D _map;
        private Texture2D _exclude;
        private Vector2 _hue = new Vector2(165f, 225f);
        private float _minSaturation = 0.25f;
        private float _minValue = 0.08f;
        private int _minRegion = 1500;
        private float _blur = 10f;
        private float _scale = 0.5f;
        private readonly List<RectInt> _include = new List<RectInt>();
        private Vector2 _scroll;

        [MenuItem("Tools/Water2D/Water Mask Baker")]
        private static void Open() => GetWindow<WaterMaskBaker>("Water Mask Baker");

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            _map = (Texture2D)EditorGUILayout.ObjectField("地图", _map, typeof(Texture2D), false);
            _exclude = (Texture2D)EditorGUILayout.ObjectField(new GUIContent("排除遮罩（可选）", "白色处不算水，例如可行走遮罩。"), _exclude, typeof(Texture2D), false);
            EditorGUILayout.MinMaxSlider(new GUIContent($"色相 {_hue.x:0}–{_hue.y:0}"), ref _hue.x, ref _hue.y, 0f, 360f);
            _minSaturation = EditorGUILayout.Slider("最低饱和度", _minSaturation, 0f, 1f);
            _minValue = EditorGUILayout.Slider("最低亮度", _minValue, 0f, 1f);
            _minRegion = EditorGUILayout.IntField(new GUIContent("最小区域（像素）", "比这小的色块不算水。"), _minRegion);
            _blur = EditorGUILayout.Slider(new GUIContent("边缘柔化（像素）", "决定岸边泡沫的宽度。"), _blur, 0f, 30f);
            _scale = EditorGUILayout.Slider("输出缩放", _scale, 0.25f, 1f);

            EditorGUILayout.LabelField("包含矩形（地图像素，左上为原点；为空 = 整张）");
            for (int i = 0; i < _include.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                _include[i] = EditorGUILayout.RectIntField(_include[i]);
                if (GUILayout.Button("−", GUILayout.Width(24))) { _include.RemoveAt(i); break; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("添加矩形")) _include.Add(new RectInt(0, 0, 256, 256));

            GUI.enabled = _map != null;
            if (GUILayout.Button("生成遮罩", GUILayout.Height(28))) Bake();
            GUI.enabled = true;
            EditorGUILayout.EndScrollView();
        }

        private void Bake()
        {
            var src = ReadPixels(_map, out int w, out int h);
            Color[] ex = _exclude != null ? Resize(ReadPixels(_exclude, out int ew, out int eh), ew, eh, w, h) : null;

            var mask = new bool[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (ex != null && ex[i].grayscale > 0.5f) continue;
                if (_include.Count > 0 && !InsideAny(x, h - 1 - y)) continue;
                Color.RGBToHSV(src[i], out float hh, out float s, out float v);
                float deg = hh * 360f;
                mask[i] = deg >= _hue.x && deg <= _hue.y && s >= _minSaturation && v >= _minValue;
            }

            RemoveSmallRegions(mask, w, h, _minRegion);

            int ow = Mathf.Max(8, Mathf.RoundToInt(w * _scale)), oh = Mathf.Max(8, Mathf.RoundToInt(h * _scale));
            var values = new float[w * h];
            for (int i = 0; i < values.Length; i++) values[i] = mask[i] ? 1f : 0f;
            values = BoxBlur(values, w, h, Mathf.RoundToInt(_blur));

            var outTex = new Texture2D(ow, oh, TextureFormat.RGBA32, false, true);
            var px = new Color[ow * oh];
            for (int y = 0; y < oh; y++)
            for (int x = 0; x < ow; x++)
            {
                float v = values[Mathf.Min(h - 1, y * h / oh) * w + Mathf.Min(w - 1, x * w / ow)];
                px[y * ow + x] = new Color(v, v, v, 1f);
            }
            outTex.SetPixels(px);
            outTex.Apply();

            string mapPath = AssetDatabase.GetAssetPath(_map);
            string outPath = Path.Combine(Path.GetDirectoryName(mapPath) ?? "Assets", Path.GetFileNameWithoutExtension(mapPath) + "_water.png").Replace("\\", "/");
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(outPath);
            ConfigureMaskImport(outPath);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(outPath));
            Debug.Log("[Water2D] 已生成水面遮罩：" + outPath);
        }

        /// <summary>把一张图设成水面遮罩该用的导入方式：线性、不压缩成 Sprite、Clamp。</summary>
        public static void ConfigureMaskImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private bool InsideAny(int x, int yTopDown)
        {
            foreach (var r in _include)
                if (x >= r.xMin && x < r.xMax && yTopDown >= r.yMin && yTopDown < r.yMax) return true;
            return false;
        }

        private static Color[] ReadPixels(Texture2D tex, out int w, out int h)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            var copy = new Texture2D(2, 2);
            copy.LoadImage(File.ReadAllBytes(path));
            w = copy.width; h = copy.height;
            var px = copy.GetPixels();
            DestroyImmediate(copy);
            return px;
        }

        private static Color[] Resize(Color[] src, int sw, int sh, int dw, int dh)
        {
            if (sw == dw && sh == dh) return src;
            var dst = new Color[dw * dh];
            for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
                dst[y * dw + x] = src[(y * sh / dh) * sw + x * sw / dw];
            return dst;
        }

        private static void RemoveSmallRegions(bool[] mask, int w, int h, int minSize)
        {
            var seen = new bool[mask.Length];
            var stack = new Stack<int>();
            var region = new List<int>();
            for (int start = 0; start < mask.Length; start++)
            {
                if (!mask[start] || seen[start]) continue;
                region.Clear();
                stack.Push(start);
                seen[start] = true;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    region.Add(i);
                    int x = i % w, y = i / w;
                    if (x > 0) Visit(i - 1);
                    if (x < w - 1) Visit(i + 1);
                    if (y > 0) Visit(i - w);
                    if (y < h - 1) Visit(i + w);
                }
                if (region.Count < minSize)
                    foreach (int i in region) mask[i] = false;
            }

            void Visit(int j)
            {
                if (mask[j] && !seen[j]) { seen[j] = true; stack.Push(j); }
            }
        }

        private static float[] BoxBlur(float[] v, int w, int h, int r)
        {
            if (r <= 0) return v;
            var tmp = new float[v.Length];
            var dst = new float[v.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                // 横向
                for (int y = 0; y < h; y++)
                {
                    float sum = 0; int n = 0;
                    for (int x = -r; x < w; x++)
                    {
                        if (x + r < w) { sum += v[y * w + x + r]; n++; }
                        if (x - r - 1 >= 0) { sum -= v[y * w + x - r - 1]; n--; }
                        if (x >= 0) tmp[y * w + x] = sum / n;
                    }
                }
                // 纵向
                for (int x = 0; x < w; x++)
                {
                    float sum = 0; int n = 0;
                    for (int y = -r; y < h; y++)
                    {
                        if (y + r < h) { sum += tmp[(y + r) * w + x]; n++; }
                        if (y - r - 1 >= 0) { sum -= tmp[(y - r - 1) * w + x]; n--; }
                        if (y >= 0) dst[y * w + x] = sum / n;
                    }
                }
                System.Array.Copy(dst, v = new float[v.Length], v.Length);
            }
            return v;
        }
    }
}
