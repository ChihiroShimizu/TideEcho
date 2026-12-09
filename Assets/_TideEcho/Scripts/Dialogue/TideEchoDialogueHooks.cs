using DialogueStage;

namespace TideEcho
{
    /// <summary>潮汐回声的对话规则：条件和效果交给 StoryLogic，占位符换成当前时间、潮位等。</summary>
    public class TideEchoDialogueHooks : IDialogueHooks
    {
        public bool CheckConditions(DialogueCondition[] conditions) => StoryLogic.Check(conditions);

        public void ApplyEffects(DialogueEffect[] effects)
        {
            if (effects == null || effects.Length == 0) return;
            StoryLogic.Apply(effects);
            // 对话发放的道具：地图上对应的拾取点同时视为已拿走。
            foreach (var e in effects)
                if (e != null && (e.op == "item" || e.op == "anchor") && !string.IsNullOrEmpty(e.key))
                    InvestigationPoint.ConsumeCollectedPickups(e.key);
        }

        /// <summary>{time} 当前时间、{tide} 潮位、{checkpoint} 本周目最后到达的回溯点、{loop} 周目。</summary>
        public string ExpandText(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            line = DeductionBoard.ExpandText(line, true);
            if (line.IndexOf('{') < 0) return line;
            var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
            if (state == null) return line;
            return line.Replace("{time}", state.currentTimeLabel)
                       .Replace("{tide}", state.tideMark + "/" + StoryKeys.TideMax)
                       .Replace("{checkpoint}", CheckpointCatalog.Get(CheckpointCatalog.LatestReached(state))?.label ?? "")
                       .Replace("{loop}", state.loopIndex.ToString());
        }

        public void OnNodeStarted(DialogueNode node)
        {
            if (InventoryPanelController.IsOpen) InventoryPanelController.Instance?.Close();
        }

        public void OnMissingNode(string id)
        {
            GameEvents.Toast("找不到剧情节点：" + id);
        }
    }
}

