using System;
using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>checkpoints.json 里的一条存档点定义。顺序 = 剧情时间顺序 = 断点序号。</summary>
    [Serializable]
    public class CheckpointDefinition
    {
        public string id;
        public string label;
        [Tooltip("回溯到这里后播放的节点；空 = TimeLoopManager.checkpointRewindNodeId。")]
        public string rewindNodeId;
    }

    [Serializable]
    public class CheckpointDatabase
    {
        public List<CheckpointDefinition> checkpoints = new List<CheckpointDefinition>();
    }

    /// <summary>
    /// 某个存档点被到达时的世界快照：本周目状态、背包、所在区域与位置。
    /// 跨周目只保留锚点物、笔记等持久内容，其余都以快照为准。
    /// </summary>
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

    /// <summary>存档点定义（Resources/Story/checkpoints.json）。序号 0 是周目起点：码头 8/12 16:20，不需要快照。</summary>
    public static class CheckpointCatalog
    {
        public const string ResourcePath = "Story/checkpoints";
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
                Debug.LogWarning("[Tide Echo] 缺少 Resources/" + ResourcePath + ".json，只使用起点存档点。");
                _all.Add(new CheckpointDefinition { id = "origin", label = "码头·抵岛" });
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

        /// <summary>用于 HUD / 台词：“照相馆（2/4）”。超出最后一个 = 已无存档点可回。</summary>
        public static string Describe(int index)
        {
            var def = Get(index);
            if (def == null) return "无（已越过最后一个存档点）";
            return def.label + "（" + (index + 1) + "/" + Count + "）";
        }
    }
}
