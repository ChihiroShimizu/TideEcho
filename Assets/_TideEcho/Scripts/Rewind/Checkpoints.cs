using System;
using System.Collections.Generic;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 回溯点之后、下一次危机之前应当拿到的一条关键线索 / 道具。
    /// 拿到了 = conditions 全部满足，并且 anyOf 为空或其中任意一条满足（例如“手电筒或旧相机”）。
    /// </summary>
    [Serializable]
    public class CheckpointClue
    {
        public string label;
        public DialogueCondition[] conditions;
        public DialogueCondition[] anyOf;

        public bool IsMet()
        {
            if (!StoryLogic.Check(conditions)) return false;
            if (anyOf == null || anyOf.Length == 0) return true;
            foreach (var c in anyOf)
                if (c != null && StoryLogic.Check(c)) return true;
            return false;
        }
    }

    /// <summary>
    /// checkpoints.json 里的一个回溯点：每次危机前的关键决策节点。顺序 = 剧情时间顺序。
    /// clues 是这个节点到下一次危机之间能拿到的关键线索；拿到 need 条就算“这一段做完了”。
    /// 危机失败时，回到第一个“还没做完”的回溯点（只在本周目到达过的回溯点里找）。
    /// </summary>
    [Serializable]
    public class CheckpointDefinition
    {
        public string id;
        public string label;
        [Tooltip("这个节点要做的关键决策（显示在回溯演出里）。")]
        public string decision;
        [Tooltip("这一段之后的危机。")]
        public string crisis;
        [Tooltip("回到这里后重新打开的节点（通常就是决策节点本身）；空 = 不自动打开。")]
        public string rewindNodeId;
        public int need = 1;
        public CheckpointClue[] clues;

        public bool IsSegmentComplete()
        {
            if (clues == null || clues.Length == 0) return true;
            int met = 0;
            foreach (var clue in clues)
                if (clue != null && clue.IsMet()) met++;
            return met >= Mathf.Max(1, need);
        }

        /// <summary>还没拿到的线索名，用“ / ”连接。</summary>
        public string MissingClueText()
        {
            if (clues == null) return "";
            var missing = new List<string>();
            foreach (var clue in clues)
                if (clue != null && !clue.IsMet()) missing.Add(clue.label);
            return string.Join(" / ", missing);
        }
    }

    [Serializable]
    public class CheckpointDatabase
    {
        public List<CheckpointDefinition> checkpoints = new List<CheckpointDefinition>();
    }

    /// <summary>某个回溯点被到达时的世界快照：本周目状态、背包、所在区域与位置。</summary>
    [Serializable]
    public class CheckpointSnapshot
    {
        public string id;
        public int capturedInLoop;
        public LoopState loop;
        public List<string> itemIds = new List<string>();
        public string areaId;
        public float x;
        public float y;
        public bool hasPosition;

        public int AbsoluteTime => loop != null ? GameState.ToAbsolute(loop.day, loop.minuteOfDay) : 0;
    }

    /// <summary>回溯点定义（Resources/Story/checkpoints.json）。序号 0 是周目起点：码头 8/12 16:20，不需要快照。</summary>
    public static class CheckpointCatalog
    {
        public const string ResourcePath = "Story/checkpoints";
        /// <summary>本周目到达过某个回溯点的旗标前缀（本周目旗标，回到更早的回溯点后自然失效）。</summary>
        public const string ReachedFlagPrefix = "cp:";
        private static List<CheckpointDefinition> _all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _all = null;

        public static IReadOnlyList<CheckpointDefinition> All
        {
            get
            {
                if (_all == null) Load();
                return _all;
            }
        }

        public static int Count => All.Count;

        public static void Load()
        {
            _all = new List<CheckpointDefinition>();
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null)
            {
                var db = JsonUtility.FromJson<CheckpointDatabase>(asset.text);
                if (db != null && db.checkpoints != null) _all.AddRange(db.checkpoints);
            }
            if (_all.Count == 0)
            {
                Debug.LogWarning("[Tide Echo] 缺少 Resources/" + ResourcePath + ".json，只使用起点回溯点。");
                _all.Add(new CheckpointDefinition { id = "origin", label = "码头·汽笛" });
            }
        }

        public static int IndexOf(string id)
        {
            var list = All;
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) return i;
            return -1;
        }

        public static CheckpointDefinition Get(int index)
        {
            var list = All;
            return index >= 0 && index < list.Count ? list[index] : null;
        }

        public static bool IsReachedThisLoop(GameState state, int index)
        {
            if (index == 0) return true;
            var def = Get(index);
            return def != null && state != null && state.loop.HasFlag(ReachedFlagPrefix + def.id)
                && state.persistent.FindCheckpoint(def.id) != null;
        }

        /// <summary>本周目到达过的最后一个回溯点。</summary>
        public static int LatestReached(GameState state)
        {
            for (int i = Count - 1; i > 0; i--)
                if (IsReachedThisLoop(state, i)) return i;
            return 0;
        }
    }
}
