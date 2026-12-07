using System;
using UnityEngine;

namespace Lumen2D
{
    /// <summary>
    /// 天空光曲线：太阳下山开始变暗，到全黑为止；日出反过来。只描述“天空给的环境光”，
    /// 室内 / 洞穴能吃到多少由 LumenZone.skyExposure 决定，灯光由 LumenLight 叠加。
    /// </summary>
    [Serializable]
    public class LumenSky
    {
        [Header("时刻（当天分钟）")]
        [Tooltip("开始天亮")] public float dawnStart = 4 * 60 + 40;
        [Tooltip("完全天亮")] public float dawnEnd = 5 * 60 + 40;
        [Tooltip("太阳下山，开始变暗")] public float duskStart = 18 * 60 + 30;
        [Tooltip("完全天黑")] public float duskEnd = 19 * 60 + 40;

        [Header("颜色")]
        public Color dayColor = Color.white;
        [Tooltip("日落 / 日出时的暖色。")]
        public Color twilightColor = new Color(1f, 0.72f, 0.55f);
        [Tooltip("夜空在 NightSkyLevel = 1 时的颜色（月光）。")]
        public Color nightColor = new Color(0.32f, 0.42f, 0.78f);

        /// <summary>白天程度 0（夜）–1（白天）。</summary>
        public float DayAmount(float minute)
        {
            minute = Mathf.Repeat(minute, 1440f);
            if (minute >= duskEnd || minute < dawnStart) return 0f;
            if (minute < dawnEnd) return Smooth(Mathf.InverseLerp(dawnStart, dawnEnd, minute));
            if (minute >= duskStart) return 1f - Smooth(Mathf.InverseLerp(duskStart, duskEnd, minute));
            return 1f;
        }

        /// <summary>暖色权重：日落、日出前后最大。</summary>
        public float TwilightAmount(float minute)
        {
            float d = DayAmount(minute);
            return Mathf.Clamp01(1f - Mathf.Abs(d - 0.5f) * 2f) * (d > 0f && d < 1f ? 1f : 0f);
        }

        /// <summary>天空环境光颜色（线性，0–1）。</summary>
        public Color Evaluate(ILumenEnvironment env)
        {
            float minute = env != null ? env.MinuteOfDay : 12 * 60;
            float dayMul = env != null ? Mathf.Clamp01(env.DaylightMultiplier) : 1f;
            float nightLevel = env != null ? Mathf.Clamp01(env.NightSkyLevel) : 0.3f;

            float day = DayAmount(minute);
            Color sun = Color.Lerp(dayColor, twilightColor, TwilightAmount(minute) * 0.85f);
            // 阴天把日光往灰里拉，不只是变暗
            Color dayPart = Color.Lerp(Gray(sun), sun, dayMul) * (day * Mathf.Lerp(0.35f, 1f, dayMul));
            Color nightPart = nightColor * (nightLevel * (1f - day));
            var c = dayPart + nightPart;
            c.a = 1f;
            return c;
        }

        private static Color Gray(Color c)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            return new Color(l, l, l, 1f);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
