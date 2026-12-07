using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 雨和雾的画面（主相机子物体，由 NightLighting 自动创建）。室内区域不显示雨雾，
    /// 但亮度仍然受天气影响（见 MapArea.CurrentDarkness）。
    /// </summary>
    public class WeatherView : MonoBehaviour
    {
        public float rainSpeed = 9f;
        public Vector2 rainDirection = new Vector2(-0.25f, -1f);
        [Range(0f, 1f)] public float rainAlpha = 0.75f;
        [Range(0f, 1f)] public float fogAlpha = 0.42f;
        public float fogDrift = 0.15f;

        private Camera _camera;
        private SpriteRenderer _rain;
        private SpriteRenderer _fog;
        private float _rainAmount;
        private float _fogAmount;
        private Vector2 _rainOffset;
        private Vector2 _fogOffset;

        private const float RainTile = 3f;   // 世界单位
        private const float FogTile = 12f;

        private void Awake()
        {
            _camera = GetComponentInParent<Camera>();
            _rain = MakeLayer("Rain", RainSprite(), 498);
            _fog = MakeLayer("Fog", FogSprite(), 497);
        }

        private SpriteRenderer MakeLayer(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.sortingOrder = order;
            sr.color = new Color(1f, 1f, 1f, 0f);
            sr.enabled = false;
            return sr;
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            var area = AreaManager.Instance != null ? AreaManager.Instance.CurrentArea : null;
            bool outdoor = area == null || !area.indoor;
            var w = Weather.Current;
            float rainTarget = outdoor && w == WeatherKind.Rain ? 1f : 0f;
            float fogTarget = outdoor && w == WeatherKind.Fog ? 1f : 0f;
            _rainAmount = Mathf.MoveTowards(_rainAmount, rainTarget, Time.deltaTime * 0.8f);
            _fogAmount = Mathf.MoveTowards(_fogAmount, fogTarget, Time.deltaTime * 0.4f);

            float h = _camera.orthographicSize * 2f + 2f;
            float wdt = h * _camera.aspect + 2f;
            Vector3 camPos = _camera.transform.position;

            _rain.enabled = _rainAmount > 0.01f;
            if (_rain.enabled)
            {
                _rainOffset += rainDirection.normalized * rainSpeed * Time.deltaTime;
                Layout(_rain, camPos, wdt, h, RainTile, ref _rainOffset);
                _rain.color = new Color(0.75f, 0.82f, 0.95f, rainAlpha * _rainAmount);
            }
            _fog.enabled = _fogAmount > 0.01f;
            if (_fog.enabled)
            {
                _fogOffset += new Vector2(fogDrift, fogDrift * 0.3f) * Time.deltaTime;
                Layout(_fog, camPos, wdt, h, FogTile, ref _fogOffset);
                _fog.color = new Color(0.78f, 0.84f, 0.9f, fogAlpha * _fogAmount);
            }
        }

        // 平铺层比镜头多出一块，按偏移在一个图块内循环移动，看起来像在持续流动。
        private static void Layout(SpriteRenderer sr, Vector3 camPos, float w, float h, float tile, ref Vector2 offset)
        {
            offset.x = Mathf.Repeat(offset.x, tile);
            offset.y = Mathf.Repeat(offset.y, tile);
            sr.size = new Vector2(w + tile * 2f, h + tile * 2f);
            // 跟着世界坐标对齐，镜头移动时雨不会“粘”在屏幕上
            float ax = Mathf.Repeat(camPos.x, tile), ay = Mathf.Repeat(camPos.y, tile);
            sr.transform.position = new Vector3(camPos.x - ax + offset.x, camPos.y - ay + offset.y, camPos.z + 2f);
            sr.transform.localScale = Vector3.one;
        }

        private static Sprite RainSprite()
        {
            return ProceduralSprites.Get("weather_rain", () =>
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                var rng = new System.Random(7);
                for (int k = 0; k < 70; k++)
                {
                    int x0 = rng.Next(n), y0 = rng.Next(n), len = 6 + rng.Next(10);
                    byte a = (byte)(90 + rng.Next(130));
                    for (int i = 0; i < len; i++)
                    {
                        int x = ((x0 + i / 4) % n + n) % n, y = ((y0 + i) % n + n) % n;
                        px[y * n + x] = new Color32(255, 255, 255, a);
                    }
                }
                tex.SetPixels32(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / RainTile, 0, SpriteMeshType.FullRect);
            });
        }

        private static Sprite FogSprite()
        {
            return ProceduralSprites.Get("weather_fog", () =>
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // 可平铺的低频噪声（几层正弦叠加）
                        float u = x / (float)n * Mathf.PI * 2f, v = y / (float)n * Mathf.PI * 2f;
                        float f = 0.5f + 0.22f * Mathf.Sin(u + 0.7f * Mathf.Sin(v)) + 0.18f * Mathf.Sin(2f * v + 1.3f)
                                  + 0.1f * Mathf.Sin(3f * u + 2f * v);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(f) * 255f));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / FogTile, 0, SpriteMeshType.FullRect);
            });
        }
    }
}

