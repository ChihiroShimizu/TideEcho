using UnityEngine;

namespace TideEcho
{
    [CreateAssetMenu(menuName = "Tide Echo/Rewind Settings", fileName = "RewindSettings")]
    public class RewindSettings : ScriptableObject, IRewindRule
    {
        public const string ResourcePath = "Story/RewindSettings";

        [Header("潮位（回溯次数）")]
        [Tooltip("浸透线：潮位到这里就无法再回溯（失败）。")]
        [Min(1)] public int tideMax = 10;
        [Tooltip("每次回溯潮水上涨多少。tideMax / rewindCost = 大约能回溯几次。")]
        [Min(0)] public int rewindCost = 2;
        [Tooltip("每多退回一个回溯点（相对于本周目最后到达的回溯点）额外上涨多少。0 = 不论退多远都一样。")]
        [Min(0)] public int extraCostPerStepBack = 0;

        [Header("免费回溯")]
        [Tooltip("序章（第 0 周目）的潮钟回溯不涨潮：它是剧情演出，用来介绍规则。")]
        public bool prologueBellFree = true;
        [Tooltip("剧情强制的回溯（RewindCause.Story，例如章节结尾）不涨潮。")]
        public bool storyRewindFree = true;

        [Header("回到哪里")]
        [Tooltip("开：回到第一个关键线索没拿到的回溯点（设计规则）。关：总是回到本周目最后到达的回溯点（简单模式 / 调试）。")]
        public bool rewindToFirstIncomplete = true;

        [Header("解决危机后")]
        [Tooltip("开：每解决一次危机，潮水退回去（从头计算）。关：潮位一直累积到游戏结束。")]
        public bool resetTideOnCrisisCleared = true;
        [Tooltip("解决危机后潮位退到多少。0 = 完全复原。")]
        [Min(0)] public int tideAfterCrisisCleared = 0;
        [Tooltip("开：同一个危机只在第一次解决时退潮（为了补线索回到更早的回溯点、再解决一遍时不再退潮）。")]
        public bool resetOnlyOnFirstClear = true;

        public int TideMax => tideMax;

        public int TideAfterCrisisCleared(string crisisId, int currentTide, bool firstClear)
        {
            if (!resetTideOnCrisisCleared) return currentTide;
            if (resetOnlyOnFirstClear && !firstClear) return currentTide;
            return Mathf.Min(currentTide, Mathf.Clamp(tideAfterCrisisCleared, 0, tideMax));
        }

        public RewindPlan Plan(RewindContext c)
        {
            bool free = (prologueBellFree && c.cause == RewindCause.Bell && c.loopIndex == 0)
                     || (storyRewindFree && c.cause == RewindCause.Story);

            int target;
            if (free) target = 0; // 剧情回溯回到起点
            else if (rewindToFirstIncomplete && c.firstIncompleteIndex >= 0) target = c.firstIncompleteIndex;
            else target = c.latestReachedIndex;

            int cost = free ? 0 : rewindCost + extraCostPerStepBack * Mathf.Max(0, c.latestReachedIndex - target);
            return new RewindPlan { targetIndex = target, tideCost = cost };
        }

        public static RewindSettings LoadDefault()
        {
            var settings = Resources.Load<RewindSettings>(ResourcePath);
            if (settings == null)
            {
                settings = CreateInstance<RewindSettings>();
                settings.name = "RewindSettings (runtime default)";
            }
            return settings;
        }
    }
}
