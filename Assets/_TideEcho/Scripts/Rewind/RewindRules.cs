using UnityEngine;

namespace TideEcho
{
    /// <summary>回溯发生时规则需要知道的信息。</summary>
    public struct RewindContext
    {
        public int breakpointIndex;    // 当前回溯断点（存档点序号）
        public int latestReachedIndex; // 本周目到达的最后一个存档点
        public int checkpointCount;
        public RewindCause cause;
    }

    /// <summary>规则的结论：回到哪个存档点、断点之后挪到哪；或者断点已经追上现在。</summary>
    public struct RewindPlan
    {
        public bool caught;
        public int targetIndex;
        public int nextBreakpointIndex;
    }

    /// <summary>
    /// 回溯规则接口。默认实现是 RewindSettings（ScriptableObject，可在 Inspector / 调试菜单里调参）；
    /// 需要完全不同的规则时，实现这个接口后赋给 TimeLoopManager.Rule 即可，不用改回溯流程。
    /// </summary>
    public interface IRewindRule
    {
        RewindPlan Plan(RewindContext context);
    }
}
