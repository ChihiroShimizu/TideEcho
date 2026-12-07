namespace TideEcho
{
    /// <summary>回溯发生时规则需要知道的信息。</summary>
    public struct RewindContext
    {
        public RewindCause cause;
        public int loopIndex;
        public int tideMark;
        public int tideMax;
        public int latestReachedIndex;     // 本周目到达过的最后一个回溯点
        public int firstIncompleteIndex;   // 本周目到达过的回溯点里，第一个“关键线索没拿到”的；-1 = 都拿到了
    }

    /// <summary>规则的结论：回到哪个回溯点、潮水涨多少。</summary>
    public struct RewindPlan
    {
        public int targetIndex;
        public int tideCost;
    }

    /// <summary>
    /// 回溯规则接口。默认实现是 RewindSettings（ScriptableObject，可在 Inspector / 调试菜单里调参）；
    /// 需要完全不同的规则时，实现这个接口后赋给 TimeLoopManager.Rule，回溯流程不用改。
    /// </summary>
    public interface IRewindRule
    {
        int TideMax { get; }
        RewindPlan Plan(RewindContext context);

        /// <summary>
        /// 解决一次危机后潮位变成多少。返回 currentTide 表示不变。
        /// firstClear = 这个危机是不是第一次被解决（回溯到更早的回溯点后重新解决同一个危机时为 false）。
        /// </summary>
        int TideAfterCrisisCleared(string crisisId, int currentTide, bool firstClear);
    }
}
