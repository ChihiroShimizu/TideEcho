using System;
using UnityEngine;

namespace TideEcho
{
    public enum WeatherKind { Clear, Cloudy, Rain, Fog }

    /// <summary>
    /// 天气与室外光照。天气按 Resources/Story/weather.json 的时间表决定（同一天每个周目都一样，
    /// 时间循环里天气不会变），剧情可以用对话效果 {"op":"weather","text":"rain"} 临时覆盖，
    /// {"op":"weather","text":"auto"} 恢复时间表。
    ///
    /// OutsideLight：0 = 漆黑，1 = 晴天正午。各区域的暗度 = baseDarkness − daylight × OutsideLight。
    /// </summary>
    public static class Weather
    {
        public const string OverrideKey = "weatherOverride";   // 0 = 按时间表，1+ = WeatherKind + 1
        public const string ConfigPath = "Story/weather";

        [Serializable] private class Entry { public int day; public string from; public string to; public string weather; }
        [Serializable] private class Config { public Entry[] schedule; public string fallback = "clear"; }

        private static Config _config;
        private static bool _loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _config = null; _loaded = false; }

        // 开始变暗 / 完全天黑 / 天亮（当天分钟）
        public const int DuskStart = 18 * 60 + 30;
        public const int NightFull = 20 * 60 + 30;
        public const int DawnStart = 4 * 60 + 30;
        public const int DawnFull = 6 * 60;

        public static WeatherKind Current
        {
            get
            {
                var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
                if (state == null) return WeatherKind.Clear;
                int o = state.GetInt(OverrideKey);
                if (o > 0) return (WeatherKind)Mathf.Clamp(o - 1, 0, 3);
                return Scheduled(state.loop.day, state.loop.minuteOfDay);
            }
        }

        public static WeatherKind Scheduled(int day, int minute)
        {
            Load();
            if (_config?.schedule != null)
                foreach (var e in _config.schedule)
                {
                    if (e.day != 0 && e.day != day) continue;
                    int a = ParseClock(e.from, 0), b = ParseClock(e.to, 24 * 60);
                    bool inside = a <= b ? minute >= a && minute < b : minute >= a || minute < b;   // 可以跨午夜
                    if (inside) return Parse(e.weather);
                }
            return Parse(_config != null ? _config.fallback : "clear");
        }

        /// <summary>白天程度：0 = 深夜，1 = 白天。</summary>
        public static float DayAmount(int minute)
        {
            if (minute >= NightFull || minute < DawnStart) return 0f;
            if (minute < DawnFull) return Mathf.InverseLerp(DawnStart, DawnFull, minute);
            if (minute >= DuskStart) return 1f - Mathf.InverseLerp(DuskStart, NightFull, minute);
            return 1f;
        }

        /// <summary>室外光照 0–1（时间 × 天气；夜里晴天有月光）。</summary>
        public static float OutsideLight()
        {
            var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
            if (state == null) return 1f;
            float day = DayAmount(state.loop.minuteOfDay);
            var w = Current;
            float moon, mul;
            switch (w)
            {
                case WeatherKind.Cloudy: moon = 0.07f; mul = 0.72f; break;
                case WeatherKind.Rain: moon = 0.02f; mul = 0.5f; break;
                case WeatherKind.Fog: moon = 0.06f; mul = 0.62f; break;
                default: moon = 0.16f; mul = 1f; break;
            }
            return Mathf.Lerp(moon, mul, day);
        }

        public static void SetOverride(string text)
        {
            var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
            if (state == null) return;
            if (string.IsNullOrEmpty(text) || text == "auto") state.SetInt(OverrideKey, 0);
            else state.SetInt(OverrideKey, (int)Parse(text) + 1);
        }

        public static WeatherKind Parse(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "cloudy": case "阴": return WeatherKind.Cloudy;
                case "rain": case "雨": return WeatherKind.Rain;
                case "fog": case "雾": return WeatherKind.Fog;
                default: return WeatherKind.Clear;
            }
        }

        public static string DisplayName(WeatherKind w)
        {
            switch (w)
            {
                case WeatherKind.Cloudy: return "阴";
                case WeatherKind.Rain: return "雨";
                case WeatherKind.Fog: return "雾";
                default: return "晴";
            }
        }

        private static int ParseClock(string s, int fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            var parts = s.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int h) || !int.TryParse(parts[1], out int m)) return fallback;
            return h * 60 + m;
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            var asset = Resources.Load<TextAsset>(ConfigPath);
            if (asset != null) _config = JsonUtility.FromJson<Config>(asset.text);
        }
    }
}
