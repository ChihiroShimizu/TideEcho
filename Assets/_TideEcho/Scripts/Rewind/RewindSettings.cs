using UnityEngine;

namespace TideEcho
{
    [CreateAssetMenu(menuName = "Tide Echo/Rewind Settings", fileName = "RewindSettings")]
    public class RewindSettings : ScriptableObject, IRewindRule
    {
        public const string ResourcePath = "Story/RewindSettings";

        [Tooltip("每次回溯退回几个存档点（从本周目到达的最后一个算起）。0 = 一直退到回溯断点。")]
        [Min(0)] public int stepsBack = 0;

        [Tooltip("每次回溯后，回溯断点往后挪几个存档点。0 = 断点不动（不会因断点失败）。")]
        [Min(0)] public int breakpointAdvance = 1;

        [Tooltip("关闭后：断点追上现在时不判失败，而是回到最后到达的存档点（调试 / 简单模式）。")]
        public bool failWhenCaught = true;

        public RewindPlan Plan(RewindContext c)
        {
            int latest = Mathf.Max(0, c.latestReachedIndex);
            int floor = Mathf.Max(0, c.breakpointIndex);
            int target = stepsBack <= 0 ? floor : Mathf.Max(floor, latest - stepsBack);

            // 断点在本周目到达的最后一个存档点之后：没有“现在之前”的存档点可回 = 被追上。
            bool caught = floor > latest;
            if (caught && !failWhenCaught)
            {
                caught = false;
                target = latest;
            }

            return new RewindPlan
            {
                caught = caught,
                targetIndex = Mathf.Min(target, latest),
                nextBreakpointIndex = Mathf.Min(floor + breakpointAdvance, c.checkpointCount)
            };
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
