using Lumen2D;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 把游戏接到 Lumen2D 亮度系统上：
    ///   - 时间（游戏时钟，平滑到分钟以下）和天气 → ILumenEnvironment；
    ///   - 当前区域 → LumenZone（areas.json 的 lighting / lights 由区域搭建工具生成）；
    ///   - 玩家身边一圈很弱的光（眼睛适应黑暗，只够看清自己）。
    /// 场景里不需要手动放：进场景时自动挂到主相机上。
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class TideLighting : MonoBehaviour, ILumenEnvironment
    {
        public static TideLighting Instance { get; private set; }

        [Header("玩家身边")]
        public float playerGlowRadius = 1.3f;
        public float playerGlowIntensity = 0.25f;

        private LumenManager _lumen;
        private LumenLight _playerGlow;
        private MapArea _area;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var cam = Camera.main;
            if (cam == null || cam.GetComponent<TideLighting>() != null) return;
            if (FindObjectOfType<TideEchoGame>() == null) return;   // 只在游戏场景里接
            cam.gameObject.AddComponent<TideLighting>();
        }

        private void Awake()
        {
            Instance = this;
            _lumen = GetComponent<LumenManager>();
            if (_lumen == null) _lumen = gameObject.AddComponent<LumenManager>();
            _lumen.Environment = this;

            // 旧的夜色遮罩不再使用
            var old = transform.Find("NightOverlay");
            if (old != null) old.gameObject.SetActive(false);

            if (GetComponentInChildren<WeatherView>(true) == null)
            {
                var go = new GameObject("WeatherView");
                go.transform.SetParent(transform, false);
                go.AddComponent<WeatherView>();
            }
        }

        // ---------------- ILumenEnvironment ----------------

        public float MinuteOfDay
        {
            get
            {
                var game = TideEchoGame.Instance;
                if (game == null) return 12 * 60;
                float frac = game.TimeLoop != null ? game.TimeLoop.MinuteFraction : 0f;
                return game.State.loop.minuteOfDay + frac;
            }
        }

        public float DaylightMultiplier
        {
            get
            {
                switch (Weather.Current)
                {
                    case WeatherKind.Cloudy: return 0.7f;
                    case WeatherKind.Rain: return 0.5f;
                    case WeatherKind.Fog: return 0.6f;
                    default: return 1f;
                }
            }
        }

        public float NightSkyLevel
        {
            get
            {
                switch (Weather.Current)
                {
                    case WeatherKind.Cloudy: return 0.12f;
                    case WeatherKind.Rain: return 0.05f;
                    case WeatherKind.Fog: return 0.1f;
                    default: return 0.3f;   // 晴夜的月光
                }
            }
        }

        // ---------------- 每帧 ----------------

        private void LateUpdate()
        {
            if (_lumen == null) return;
            var area = AreaManager.Instance != null ? AreaManager.Instance.CurrentArea : null;
            if (area != _area)
            {
                _area = area;
                _lumen.SetZone(area != null ? area.lightingZone : null);
            }

            var player = PlayerController2D.Instance;
            if (player != null && _playerGlow == null)
            {
                var go = new GameObject("PlayerGlow");
                go.transform.SetParent(player.transform, false);
                go.transform.localPosition = new Vector3(0f, -0.1f, 0f);
                _playerGlow = go.AddComponent<LumenLight>();
                _playerGlow.mode = LumenLightMode.Always;
                _playerGlow.color = new Color(0.75f, 0.8f, 1f);
                _playerGlow.inner = 0.1f;
            }
            if (_playerGlow != null)
            {
                _playerGlow.radius = playerGlowRadius;
                _playerGlow.intensity = playerGlowIntensity;
            }
        }

        /// <summary>某点的能见度 0–1（没有亮度系统时当作看得见）。</summary>
        public static float Visibility(Vector2 worldPos)
        {
            var m = LumenManager.Instance;
            return m != null && m.isActiveAndEnabled ? m.SampleVisibility(worldPos) : 1f;
        }
    }
}
