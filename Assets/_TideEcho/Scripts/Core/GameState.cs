using System;
using System.Collections.Generic;

namespace TideEcho
{
    /// <summary>
    /// 剧情变量名与规则常量（对应剧本 v2「三、循环规则 FAQ」）。
    /// 对话 JSON 的 conditions / effects 用这里的 key。
    /// </summary>
    public static class StoryKeys
    {
        // ---- 跨周目整数 ----
        public const string LoopIndex = "loopIndex";        // 当前周目（第 0 周目 = 序章）
        public const string SealProgress = "sealProgress";  // 封存进度 0–7
        public const string TideMark = "tideMark";          // 潮痕值 0–10
        public const string ConcealCount = "concealCount";  // 隐瞒计数
public const string Breakpoint = "breakpoint";      // 回溯断点 = 存档点序号（checkpoints.json 里的顺序），每次回溯按 RewindSettings 后移

        // ---- 本周目整数（回溯时清零）----
        public const string RuriTrust = "ruriTrust";
        public const string NagiTrust = "nagiTrust";
        public const string RenjiTrust = "renjiTrust";
        public const string MasagoAlert = "masagoAlert";
        public const string EchoRuriHostility = "echoRuriHostility";
        public const string RescueCount = "rescueCount";

        // ---- 跨周目旗标 ----
        public const string PastConfessed = "pastConfessed"; // 第四章已坦白前史
        public const string TrustRift = "trustRift";         // 信任裂痕（隐瞒路线被揭穿）

        public const int SealMax = 7;
        public const int TideMax = 10;
        public const int AnchorTotal = 5;

        // 只读的“虚拟变量”，条件里可以直接用：{"key":"minute","op":">=","value":1320} = 22:00 以后。
        public const string Day = "day";
        public const string Minute = "minute";
        public const int NightStartMinute = 22 * 60;

        /// <summary>五件锚点物。锚定后随澄人跨周目。</summary>
        public static readonly string[] AnchorItemIds =
        {
            "anchor_shell", "clinic_recorder", "police_badge", "lighthouse_key", "old_camera"
        };

        private static readonly HashSet<string> PersistentIntKeys = new HashSet<string>
        {
            LoopIndex, SealProgress, TideMark, ConcealCount, Breakpoint
        };

        private static readonly HashSet<string> PersistentFlagKeys = new HashSet<string>
        {
            PastConfessed, TrustRift
        };

        public static bool IsPersistentInt(string key) => key != null && PersistentIntKeys.Contains(key);
        public static bool IsPersistentFlag(string key) => key != null && PersistentFlagKeys.Contains(key);
        public static bool IsAnchorItem(string id) => id != null && Array.IndexOf(AnchorItemIds, id) >= 0;
    }

    [Serializable]
    public class IntVar
    {
        public string key;
        public int value;
    }

    /// <summary>可被 JsonUtility 序列化的变量容器。</summary>
    [Serializable]
    public class VarBag
    {
        public List<IntVar> ints = new List<IntVar>();
        public List<string> flags = new List<string>();

        public int GetInt(string key)
        {
            foreach (var v in ints)
                if (v != null && v.key == key) return v.value;
            return 0;
        }

        public void SetInt(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) return;
            foreach (var v in ints)
            {
                if (v != null && v.key == key)
                {
                    v.value = value;
                    return;
                }
            }
            ints.Add(new IntVar { key = key, value = value });
        }

        public bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && flags.Contains(flag);

        public void SetFlag(string flag, bool on)
        {
            if (string.IsNullOrEmpty(flag)) return;
            if (on)
            {
                if (!flags.Contains(flag)) flags.Add(flag);
            }
            else
            {
                flags.Remove(flag);
            }
        }
    }

    /// <summary>跨周目保留：周目数、封存进度、潮痕、隐瞒计数、锚定的锚点物、全局旗标。</summary>
    [Serializable]
    public class PersistentState : VarBag
    {
        public List<string> anchoredItemIds = new List<string>();
        public List<string> sealPointsReached = new List<string>();
        public List<string> endingsSeen = new List<string>();
        /// <summary>每个存档点最近一次到达时的快照（跨周目保留，存档一起写入）。</summary>
        public List<CheckpointSnapshot> checkpoints = new List<CheckpointSnapshot>();

        public CheckpointSnapshot FindCheckpoint(string id)
        {
            for (int i = 0; i < checkpoints.Count; i++)
                if (checkpoints[i] != null && checkpoints[i].id == id) return checkpoints[i];
            return null;
        }

        public void StoreCheckpoint(CheckpointSnapshot snapshot)
        {
            if (snapshot == null || string.IsNullOrEmpty(snapshot.id)) return;
            for (int i = 0; i < checkpoints.Count; i++)
            {
                if (checkpoints[i] != null && checkpoints[i].id == snapshot.id)
                {
                    checkpoints[i] = snapshot;
                    return;
                }
            }
            checkpoints.Add(snapshot);
        }
    }

    /// <summary>每个周目重置：时间、地点、信任、本周目旗标。</summary>
    [Serializable]
    public class LoopState : VarBag
    {
        public const int StartDay = 12;
        public const int StartMinute = 16 * 60 + 20;

        public int day = StartDay;
        public int minuteOfDay = StartMinute;
        public string locationLabel = "星见岛码头";
    }

    [Serializable]
    public class GameState
    {
        public PersistentState persistent = new PersistentState();
        public LoopState loop = new LoopState();

        public int GetInt(string key)
        {
            if (key == StoryKeys.Day) return loop.day;
            if (key == StoryKeys.Minute) return loop.minuteOfDay;
            return StoryKeys.IsPersistentInt(key) ? persistent.GetInt(key) : loop.GetInt(key);
        }

        public void SetInt(string key, int value)
        {
            if (key == StoryKeys.Day || key == StoryKeys.Minute)
            {
                UnityEngine.Debug.LogWarning("[Tide Echo] day / minute 是只读变量，请用 time / advance 效果改时间。");
                return;
            }
            if (key == StoryKeys.TideMark) value = Clamp(value, 0, StoryKeys.TideMax);
            if (key == StoryKeys.SealProgress) value = Clamp(value, 0, StoryKeys.SealMax);

            if (StoryKeys.IsPersistentInt(key)) persistent.SetInt(key, value);
            else loop.SetInt(key, value);
            GameEvents.RaiseStateChanged();
        }

        public void AddInt(string key, int delta)
        {
            SetInt(key, GetInt(key) + delta);
        }

        public bool HasFlag(string flag)
        {
            return persistent.HasFlag(flag) || loop.HasFlag(flag);
        }

        /// <param name="isPersistent">true = 跨周目旗标；已登记的跨周目旗标会自动视为 true。</param>
        public void SetFlag(string flag, bool on, bool isPersistent = false)
        {
            if (!on)
            {
                persistent.SetFlag(flag, false);
                loop.SetFlag(flag, false);
            }
            else if (isPersistent || StoryKeys.IsPersistentFlag(flag)) persistent.SetFlag(flag, true);
            else loop.SetFlag(flag, true);
            GameEvents.RaiseStateChanged();
        }

        /// <summary>改时间的唯一入口（TimeLoopManager 调用），会通知表现层。</summary>
        public void SetClock(int day, int minuteOfDay)
        {
            loop.day = day;
            loop.minuteOfDay = minuteOfDay;
            GameEvents.RaiseStateChanged();
        }

        public void SetLocation(string label)
        {
            if (string.IsNullOrEmpty(label) || loop.locationLabel == label) return;
            loop.locationLabel = label;
            GameEvents.RaiseStateChanged();
        }

        public bool IsAnchored(string itemId) => persistent.anchoredItemIds.Contains(itemId);

        // ---------------- 时间换算 ----------------
        public static int ToAbsolute(int day, int minuteOfDay) => day * 1440 + minuteOfDay;
        public static string FormatAbsolute(int absolute) =>
            "8月" + (absolute / 1440) + "日 " + (absolute % 1440 / 60).ToString("00") + ":" + (absolute % 60).ToString("00");

        /// <summary>当前游戏时间（绝对分钟）。</summary>
        public int NowAbsolute => ToAbsolute(loop.day, loop.minuteOfDay);

        // ---------------- 存档点 / 回溯断点 ----------------
        public const string CheckpointFlagPrefix = "cp:";

        /// <summary>回溯断点：存档点序号。回溯不会早于它；它超过本周目到达的最后一个存档点时 = 追上了现在。</summary>
        public int BreakpointIndex => Math.Max(0, persistent.GetInt(StoryKeys.Breakpoint));

        public string BreakpointLabel => CheckpointCatalog.Describe(BreakpointIndex);

        /// <summary>本周目是否到达过某个存档点（本周目旗标，回溯到更早的存档点后自然失效）。</summary>
        public bool HasReachedCheckpoint(string id) => loop.HasFlag(CheckpointFlagPrefix + id);

        /// <summary>本周目到达的最后一个存档点序号。起点（序号 0）永远算已到达。</summary>
        public int LatestReachedCheckpointIndex
        {
            get
            {
                var list = CheckpointCatalog.All;
                for (int i = list.Count - 1; i > 0; i--)
                    if (HasReachedCheckpoint(list[i].id)) return i;
                return 0;
            }
        }

        /// <summary>新周目：清空本周目状态，回到 8/12 16:20（起点存档点）。</summary>
        public void ResetLoop()
        {
            loop = new LoopState();
            GameEvents.RaiseStateChanged();
        }

        /// <summary>回到某个存档点：本周目状态换成快照里的副本（快照本身不被修改）。</summary>
        public void RestoreLoop(LoopState snapshot)
        {
            loop = snapshot != null ? UnityEngine.JsonUtility.FromJson<LoopState>(UnityEngine.JsonUtility.ToJson(snapshot)) : new LoopState();
            GameEvents.RaiseStateChanged();
        }

        // ---- 便捷只读属性（HUD / 旧代码用）----
        public int loopIndex => GetInt(StoryKeys.LoopIndex);
        public int tideMark => GetInt(StoryKeys.TideMark);
        public int sealProgress => GetInt(StoryKeys.SealProgress);
        public int ruriTrust => GetInt(StoryKeys.RuriTrust);
        public int AnchorCount => persistent.anchoredItemIds.Count;

        public string currentTimeLabel =>
            "8月" + loop.day + "日 " + (loop.minuteOfDay / 60).ToString("00") + ":" + (loop.minuteOfDay % 60).ToString("00");

        public string currentLocationLabel => loop.locationLabel;

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
