using UnityEngine;

namespace Lumen2D
{
    /// <summary>不接游戏时用的简单时钟（单独使用 / 测试场景）。</summary>
    public class LumenSimpleClock : MonoBehaviour, ILumenEnvironment
    {
        [Range(0f, 1440f)] public float minuteOfDay = 12 * 60;
        [Tooltip("每现实秒推进的分钟数。")] public float minutesPerSecond = 1f;
        [Range(0f, 1f)] public float daylightMultiplier = 1f;
        [Range(0f, 1f)] public float nightSkyLevel = 0.35f;

        public float MinuteOfDay => minuteOfDay;
        public float DaylightMultiplier => daylightMultiplier;
        public float NightSkyLevel => nightSkyLevel;

        private void Update()
        {
            minuteOfDay = Mathf.Repeat(minuteOfDay + minutesPerSecond * Time.deltaTime, 1440f);
        }
    }
}
