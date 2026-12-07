namespace Lumen2D
{
    /// <summary>
    /// 亮度系统从游戏里读取的环境信息。游戏实现这个接口并交给 LumenManager.Environment，
    /// 不接也能用：LumenManager 会退回到自带的 LumenSimpleClock。
    /// </summary>
    public interface ILumenEnvironment
    {
        /// <summary>当天第几分钟（0–1440，可以带小数，时间平滑流动时更顺）。</summary>
        float MinuteOfDay { get; }

        /// <summary>天气对日光的倍数：晴 = 1，阴天 / 雨 / 雾小于 1。</summary>
        float DaylightMultiplier { get; }

        /// <summary>夜里天空（月光、星光）的亮度 0–1：晴夜高，阴雨夜低。</summary>
        float NightSkyLevel { get; }
    }
}
