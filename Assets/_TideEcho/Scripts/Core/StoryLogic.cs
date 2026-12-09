using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 对话 JSON 的条件判断与效果执行。
    ///
    /// 条件 op：">=" "<=" "==" "!=" ">" "<"（比较整数变量 key 与 value，省略 op 视为 ">="）
    ///          "flag" "!flag"（旗标） "item" "!item"（持有道具） "anchored" "!anchored"（锚点物是否已锚定）
    ///
    /// 效果 op："add" "set"（整数变量） "flag" "clearFlag"（旗标，persistent=true 为跨周目）
    ///          "item" "removeItem" "anchor"（锚定锚点物，key=道具 id）
    ///          "notebook"（text=笔记内容） "seal"（key=剧情点 id，value=增量，默认 1）
    ///          "time"（text="12 17:05"，即 8 月 12 日 17:05；"today 22:30" = 今天或下一天的 22:30） "advance"（value=推进分钟）
    ///          "location"（text=地点名） "rewind"（key=Bell/Interruption/BadEnd/Debug，text=原因）
///          "ending"（key=结局 id，记录已见结局）
    ///          "screenFlash"（text=white/blue/red/black，value=毫秒）  "cg"（key=CG 名，"off" 隐藏；text=blue 为蓝色调闪回）
    ///          "refillBattery"（手电充满）  "toast"（屏幕提示 text）  "weather"（text = clear/cloudy/rain/fog/auto）
    ///          "checkpoint"（key=回溯点 id：到达危机前的决策节点，当场拍快照；写在决策之前）
    ///          "negatives"（key=排对底片后进入的节点；对话结束后打开看片台）
    ///          "tideTimer"（value=秒数，key=超时节点；value=0 停止）
    ///          "crisisCleared"（key=危机 id：危机解决，潮位按 RewindSettings 退回，默认从头计算）
    ///          "rewind" 的 key 还可以是 Story（剧情强制回溯，默认不涨潮）
    ///          "travel"（key=区域 id，text=出生点 id；对话结束后带淡入淡出移动过去）
    ///
    /// 推理板：条件 board / !board / boardFill / boardIs / !boardIs / word / !word / tonight；
    ///         效果 word / tonight / deathLog / boardStrike / boardWrong / openBoard / openTonight（见 DeductionBoard）
    ///
    /// 只读变量：day（日期）、minute（当天分钟数，22:00 = 1320），可用于条件。
    /// </summary>
    public static class StoryLogic
    {
        public static bool Check(DialogueCondition[] conditions)
        {
            if (conditions == null) return true;
            foreach (var c in conditions)
            {
                if (c != null && !Check(c)) return false;
            }
            return true;
        }

        public static bool Check(DialogueCondition c)
        {
            var game = TideEchoGame.Instance;
            if (game == null || c == null || string.IsNullOrEmpty(c.key)) return true;

            var state = game.State;
            var inventory = game.Inventory;
            string op = string.IsNullOrEmpty(c.op) ? ">=" : c.op;
            if (DeductionBoard.TryCheck(c, out bool boardResult)) return boardResult;

            switch (op)
            {
                case "flag": return state.HasFlag(c.key);
                case "!flag": return !state.HasFlag(c.key);
                case "item": return inventory != null && inventory.HasItem(c.key);
                case "!item": return inventory == null || !inventory.HasItem(c.key);
                case "anchored": return state.IsAnchored(c.key);
                case "!anchored": return !state.IsAnchored(c.key);
            }

            int v = state.GetInt(c.key);
            switch (op)
            {
                case ">=": return v >= c.value;
                case "<=": return v <= c.value;
                case "==": return v == c.value;
                case "!=": return v != c.value;
                case ">": return v > c.value;
                case "<": return v < c.value;
                default:
                    Debug.LogWarning("[Tide Echo] 未知条件 op：" + op);
                    return false;
            }
        }

        public static void Apply(DialogueEffect[] effects)
        {
            if (effects == null || effects.Length == 0) return;
            var game = TideEchoGame.Instance;
            if (game == null) return;

            foreach (var e in effects)
            {
                if (e != null) Apply(e, game);
            }

            // 各数据源（GameState / 背包 / 笔记）自己会发事件，这里不再直接刷新 HUD。
        }

        private static void Apply(DialogueEffect e, TideEchoGame game)
        {
            var state = game.State;
            switch (e.op)
            {
                case "add":
                    state.AddInt(e.key, e.value);
                    if (e.key == StoryKeys.TideMark) game.TimeLoop?.CheckTideOverflow();
                    break;
                case "set":
                    state.SetInt(e.key, e.value);
                    if (e.key == StoryKeys.TideMark) game.TimeLoop?.CheckTideOverflow();
                    break;
                case "flag":
                    state.SetFlag(e.key, true, e.persistent);
                    break;
                case "clearFlag":
                    state.SetFlag(e.key, false);
                    break;
                case "item":
                    game.Inventory?.AddItem(e.key);
                    break;
                case "removeItem":
                    game.Inventory?.RemoveItem(e.key);
                    break;
                case "anchor":
                    game.Inventory?.Anchor(e.key);
                    break;
                case "notebook":
                    game.Notebook?.AddEntry(e.text);
                    break;
                case "seal":
                    game.TimeLoop?.AddSealPoint(e.key, e.value <= 0 ? 1 : e.value);
                    break;
                case "time":
                    // 时间会自己流动：剧情只把时钟往后拨，已经过了就保持现在（不会倒流）
                    if (TryParseTime(e.text, out int day, out int minute))
                    {
                        if (day * 1440 + minute > state.NowAbsolute) game.TimeLoop?.SetTime(day, minute);
                    }
                    else Debug.LogWarning("[Tide Echo] time 效果格式应为 \"12 17:05\"：" + e.text);
                    break;
                case "advance":
                    game.TimeLoop?.AdvanceMinutes(e.value);
                    break;
                case "location":
                    state.SetLocation(e.text);
                    break;
                case "travel":
                    if (AreaManager.Instance != null) AreaManager.Instance.RequestTravel(e.key, e.text);
                    break;
                case "screenFlash":
                    ScreenFlash.Instance?.Flash(ParseColor(e.text), 0.85f, e.value > 0 ? e.value / 1000f : 0.6f);
                    break;
                case "cg":
                    CgView.Instance?.Show(e.key, e.text == "blue" ? new Color(0.55f, 0.75f, 1f, 1f) : Color.white);
                    break;
                case "waitUntil":
                    // 等到某个时刻（"HH:MM"），只往后走；已经过了就不动
                    if (TryParseClock(e.text, out int wm)) game.TimeLoop?.WaitUntil(wm, false);
                    break;
                case "weather":
                    Weather.SetOverride(e.text);
                    break;
                case "toast":
                    GameEvents.Toast(e.text);
                    break;
                case "refillBattery":
                    PlayerController2D.Instance?.GetComponent<ToolUseSystem>()?.RefillBattery();
                    break;
                case "checkpoint":
                    game.TimeLoop?.MarkCheckpoint(e.key);
                    break;
                case "chapterCard":
                    ChapterCardView.Show(e.key, e.text);
                    break;
                case "negatives":
                    NegativeSortPanel.OpenAfterDialogue(e.key);
                    break;
                case "tideTimer":
                    if (e.value > 0) TideGateTimer.Begin(e.value, e.key); else TideGateTimer.Stop();
                    break;
                case "crisisCleared":
                    game.TimeLoop?.MarkCrisisCleared(e.key);
                    break;
                case "rewind":
                    game.TimeLoop?.TriggerRewind(e.text, ParseCause(e.key));
                    break;
                case "ending":
                    if (!string.IsNullOrEmpty(e.key) && !state.persistent.endingsSeen.Contains(e.key))
                        state.persistent.endingsSeen.Add(e.key);
                    break;
                case "openBoard":
                    DeductionPanel.OpenBoard();
                    break;
                case "openTonight":
                    DeductionPanel.OpenTonight();
                    break;
                default:
                    if (DeductionBoard.TryApply(e)) break;
                    Debug.LogWarning("[Tide Echo] 未知效果 op：" + e.op);
                    break;
            }
        }

        public static bool TryParseClock(string text, out int minuteOfDay)
        {
            minuteOfDay = 0;
            if (string.IsNullOrEmpty(text)) return false;
            var hm = text.Trim().Split(':');
            if (hm.Length != 2 || !int.TryParse(hm[0], out int h) || !int.TryParse(hm[1], out int m)) return false;
            minuteOfDay = h * 60 + m;
            return true;
        }

        public static bool TryParseTime(string text, out int day, out int minuteOfDay)
        {
            day = LoopState.StartDay;
            minuteOfDay = LoopState.StartMinute;
            if (string.IsNullOrEmpty(text)) return false;

            var parts = text.Trim().Split(' ');
            if (parts.Length != 2) return false;

            var hm = parts[1].Split(':');
            if (hm.Length != 2 || !int.TryParse(hm[0], out int h) || !int.TryParse(hm[1], out int m)) return false;
            minuteOfDay = h * 60 + m;

            // "today 22:30"：今天的这个时刻；如果已经过了（断点后移导致），就是下一天的这个时刻。
            if (parts[0] == "today")
            {
                var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
                day = state != null ? state.loop.day : LoopState.StartDay;
                if (state != null && GameState.ToAbsolute(day, minuteOfDay) < state.NowAbsolute) day++;
                return true;
            }

            return int.TryParse(parts[0], out day);
        }

        private static Color ParseColor(string name)
        {
            switch (name)
            {
                case "blue": return new Color(0.35f, 0.6f, 1f, 1f);
                case "red": return new Color(1f, 0.2f, 0.2f, 1f);
                case "black": return Color.black;
                default: return Color.white;
            }
        }

        private static RewindCause ParseCause(string key)
        {
            switch (key)
            {
                case "Bell": return RewindCause.Bell;
                case "Interruption": return RewindCause.Interruption;
                case "BadEnd": return RewindCause.BadEnd;
                case "Story": return RewindCause.Story;
                default: return RewindCause.Debug;
            }
        }
    }
}
