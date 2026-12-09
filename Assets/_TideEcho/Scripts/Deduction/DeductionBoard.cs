using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    // ---------------- 数据（Resources/Story/deduction_ch1.json） ----------------

    [Serializable]
    public class DeductionBlank
    {
        public string[] options;
        public string answer;
    }

    [Serializable]
    public class DeductionGroup
    {
        public string id;
        public string title;
        public string tag;
        /// <summary>句子，空位写 {0} {1} …</summary>
        public string text;
        public DeductionBlank[] blanks;
        public string[] hints;
        /// <summary>确认后笔记本上显示的一句话。</summary>
        public string done;
        /// <summary>满足才在推理板上出现。</summary>
        public DialogueCondition[] unlock;
        /// <summary>确认后（关掉推理板时）播放的节点，只播一次。</summary>
        public string node;
    }

    [Serializable]
    public class TonightEntry
    {
        public string id;
        /// <summary>显示用的时间，例如「18:30 以后」。</summary>
        public string at;
        /// <summary>排序用：当天的分钟数；跨到第二天写 1440 以上。</summary>
        public int minute;
        public string place;
        public string text;
        /// <summary>来源：「上一次的记忆」或者谁说的。</summary>
        public string source;
        /// <summary>开局就知道（上一次的记忆）。</summary>
        public bool memory;
    }

    [Serializable]
    public class DeathInfo
    {
        public string id;
        public string title;
        public string note;
    }

    [Serializable]
    public class DeductionFile
    {
        public DeductionGroup[] groups;
        public TonightEntry[] tonight;
        public DeathInfo[] deaths;
    }

    // ---------------- 状态（存在 PersistentState 里，跨周目） ----------------

    [Serializable]
    public class BoardFill
    {
        public string group;
        public int index;
        public string value;
    }

    [Serializable]
    public class DeathRecord
    {
        public string id;
        public string title;
        public string note;
        public int loop;
        public string at;
    }

    [Serializable]
    public class DeductionState
    {
        public List<string> words = new List<string>();
        public List<string> newWords = new List<string>();
        public List<BoardFill> fills = new List<BoardFill>();
        public List<string> confirmed = new List<string>();
        public List<string> struck = new List<string>();
        /// <summary>"B:1"：按这一空去做，结果不对（标红，不清空）。</summary>
        public List<string> wrong = new List<string>();
        public List<IntVar> hints = new List<IntVar>();
        public List<string> tonight = new List<string>();
        public List<DeathRecord> deaths = new List<DeathRecord>();
        public List<string> nodesPlayed = new List<string>();
    }

    public enum ConfirmResult { Incomplete, Wrong, AlmostRight, Confirmed }

    /// <summary>
    /// 推理板：词卡、填空、「今晚」时间线、死亡档案。数据只改状态并发 Changed，不碰界面。
    ///
    /// 对话里的写法：
    ///   ⟦词⟧            高亮并收进词卡（显示这句台词时收进）
    ///   {board:B:1}     推理板 B 组第 2 空填的词（没填显示“＿＿”）
    /// 对话效果：word（text = 逗号分隔的词）、tonight（key = 条目 id）、deathLog（key = 死法 id）、
    ///          boardStrike（key = 组）、boardWrong（key = "B:1"）
    /// 条件：board / !board（key = 组，已确认）、boardFill（key = "B:1"）、boardIs / !boardIs（key = "B:1=22:15"）、
    ///       word / !word、tonight（key = 条目 id，已知道）
    /// </summary>
    public static class DeductionBoard
    {
        public const string DataPath = "Story/deduction_ch1";
        public static event Action Changed;

        private static DeductionFile _data;
        private static readonly List<string> PendingToasts = new List<string>();
        private static float _toastAt;

        public static DeductionFile Data
        {
            get
            {
                if (_data == null)
                {
                    var asset = Resources.Load<TextAsset>(DataPath);
                    _data = asset != null ? JsonUtility.FromJson<DeductionFile>(asset.text) : new DeductionFile();
                    if (_data.groups == null) _data.groups = new DeductionGroup[0];
                    if (_data.tonight == null) _data.tonight = new TonightEntry[0];
                    if (_data.deaths == null) _data.deaths = new DeathInfo[0];
                }
                return _data;
            }
        }

        public static DeductionState State
        {
            get
            {
                var game = TideEchoGame.Instance;
                if (game == null) return null;
                var p = game.State.persistent;
                if (p.board == null) p.board = new DeductionState();
                return p.board;
            }
        }

        public static void RaiseChanged() => Changed?.Invoke();

        // ---------------- 词卡 ----------------

        public static bool HasWord(string w) => State != null && State.words.Contains(w);

        public static void AddWord(string w, bool toast = true)
        {
            var s = State;
            if (s == null || string.IsNullOrEmpty(w) || s.words.Contains(w)) return;
            s.words.Add(w);
            s.newWords.Add(w);
            if (toast) QueueToast(w);
            RaiseChanged();
        }

        public static void AddWords(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return;
            foreach (var w in csv.Split(',', '，'))
            {
                var t = w.Trim();
                if (t.Length > 0) AddWord(t);
            }
        }

        public static void ClearNewWords()
        {
            var s = State;
            if (s == null || s.newWords.Count == 0) return;
            s.newWords.Clear();
            RaiseChanged();
        }

        private static void QueueToast(string w)
        {
            PendingToasts.Add(w);
            _toastAt = Time.unscaledTime + 0.05f;
        }

        /// <summary>同一时刻收进的几个词合成一条提示。由 DeductionPanel 每帧调用。</summary>
        public static void FlushToasts()
        {
            if (PendingToasts.Count == 0 || Time.unscaledTime < _toastAt) return;
            var s = State;
            string tail = s != null && s.words.Count <= PendingToasts.Count ? "（N 打开笔记本）" : "";
            GameEvents.Toast("收进词卡：" + string.Join("、", PendingToasts) + tail);
            PendingToasts.Clear();
        }

        // ---------------- 「今晚」 ----------------

        public static TonightEntry FindTonight(string id)
        {
            foreach (var e in Data.tonight) if (e != null && e.id == id) return e;
            return null;
        }

        public static bool KnowsTonight(string id)
        {
            var s = State;
            if (s == null) return false;
            if (s.tonight.Contains(id)) return true;
            var e = FindTonight(id);
            return e != null && e.memory;
        }

        public static void AddTonight(string id)
        {
            var s = State;
            var e = FindTonight(id);
            if (s == null || e == null || KnowsTonight(id)) return;
            s.tonight.Add(id);
            GameEvents.Toast("笔记本「今晚」：" + e.at + "　" + e.place + "　" + e.text);
            RaiseChanged();
        }

        public static bool SeenThisLoop(string id)
        {
            var game = TideEchoGame.Instance;
            return game != null && game.State.HasFlag("tl_seen_" + id);
        }

        // ---------------- 推理板 ----------------

        public static DeductionGroup FindGroup(string id)
        {
            foreach (var g in Data.groups) if (g != null && g.id == id) return g;
            return null;
        }

        public static bool IsUnlocked(DeductionGroup g) => g != null && StoryLogic.Check(g.unlock);
        public static bool IsConfirmed(string g) => State != null && State.confirmed.Contains(g);
        public static bool IsStruck(string g) => State != null && State.struck.Contains(g);

        public static string GetFill(string group, int index)
        {
            var s = State;
            if (s == null) return null;
            foreach (var f in s.fills)
                if (f.group == group && f.index == index) return f.value;
            return null;
        }

        public static void SetFill(string group, int index, string value)
        {
            var s = State;
            if (s == null || IsConfirmed(group)) return;
            s.fills.RemoveAll(f => f.group == group && f.index == index);
            if (!string.IsNullOrEmpty(value)) s.fills.Add(new BoardFill { group = group, index = index, value = value });
            s.wrong.Remove(group + ":" + index);
            if (s.struck.Contains(group)) s.struck.Remove(group);
            RaiseChanged();
        }

        public static bool IsWrongMarked(string group, int index) => State != null && State.wrong.Contains(group + ":" + index);

        public static int HintLevel(string group)
        {
            var s = State;
            if (s == null) return 0;
            foreach (var h in s.hints) if (h.key == group) return h.value;
            return 0;
        }

        public static void RevealHint(string group)
        {
            var s = State;
            var g = FindGroup(group);
            if (s == null || g == null) return;
            int max = g.hints != null ? g.hints.Length : 0;
            int now = HintLevel(group);
            if (now >= max) return;
            s.hints.RemoveAll(h => h.key == group);
            s.hints.Add(new IntVar { key = group, value = now + 1 });
            RaiseChanged();
        }

        public static ConfirmResult Confirm(string group)
        {
            var s = State;
            var g = FindGroup(group);
            if (s == null || g == null || g.blanks == null) return ConfirmResult.Incomplete;
            if (IsConfirmed(group)) return ConfirmResult.Confirmed;
            int wrong = 0;
            for (int i = 0; i < g.blanks.Length; i++)
            {
                string v = GetFill(group, i);
                if (string.IsNullOrEmpty(v)) return ConfirmResult.Incomplete;
                if (v != g.blanks[i].answer) wrong++;
            }
            if (wrong == 0)
            {
                s.confirmed.Add(group);
                s.struck.Remove(group);
                var game = TideEchoGame.Instance;
                game?.State.SetFlag("board_" + group, true, true);
                RaiseChanged();
                GameEvents.RaiseStateChanged();
                return ConfirmResult.Confirmed;
            }
            return wrong == 1 ? ConfirmResult.AlmostRight : ConfirmResult.Wrong;
        }

        /// <summary>确认后要播的节点（没播过的第一个）。播放前标记为已播。</summary>
        public static string TakePendingNode()
        {
            var s = State;
            if (s == null) return null;
            foreach (var g in Data.groups)
            {
                if (g == null || string.IsNullOrEmpty(g.node) || !s.confirmed.Contains(g.id)) continue;
                if (s.nodesPlayed.Contains(g.node)) continue;
                s.nodesPlayed.Add(g.node);
                return g.node;
            }
            return null;
        }

        /// <summary>按这一组的结论行动，死了：清空填写、取消确认、标记划掉。</summary>
        public static void Strike(string group)
        {
            var s = State;
            if (s == null || string.IsNullOrEmpty(group)) return;
            s.fills.RemoveAll(f => f.group == group);
            s.confirmed.Remove(group);
            if (!s.struck.Contains(group)) s.struck.Add(group);
            TideEchoGame.Instance?.State.SetFlag("board_" + group, false);
            RaiseChanged();
        }

        public static void MarkWrong(string key)
        {
            var s = State;
            if (s == null || string.IsNullOrEmpty(key) || s.wrong.Contains(key)) return;
            s.wrong.Add(key);
            RaiseChanged();
        }

        // ---------------- 死亡档案 ----------------

        public static void LogDeath(string id)
        {
            var s = State;
            var game = TideEchoGame.Instance;
            if (s == null || game == null) return;
            DeathInfo info = null;
            foreach (var d in Data.deaths) if (d != null && d.id == id) info = d;
            s.deaths.Add(new DeathRecord
            {
                id = id,
                title = info != null ? info.title : id,
                note = info != null ? info.note : "",
                loop = game.State.loopIndex,
                at = game.State.currentTimeLabel
            });
            RaiseChanged();
        }

        public static int DeathCount(string id)
        {
            var s = State;
            if (s == null) return 0;
            int n = 0;
            foreach (var d in s.deaths) if (d.id == id) n++;
            return n;
        }

        // ---------------- 条件、效果、文本 ----------------

        public static bool TryCheck(DialogueCondition c, out bool result)
        {
            result = false;
            switch (c.op)
            {
                case "board": result = IsConfirmed(c.key); return true;
                case "!board": result = !IsConfirmed(c.key); return true;
                case "boardFill":
                {
                    SplitKey(c.key, out var g, out int i);
                    result = !string.IsNullOrEmpty(GetFill(g, i));
                    return true;
                }
                case "boardIs":
                case "!boardIs":
                {
                    int eq = c.key.IndexOf('=');
                    bool match = false;
                    if (eq > 0)
                    {
                        SplitKey(c.key.Substring(0, eq), out var g, out int i);
                        match = GetFill(g, i) == c.key.Substring(eq + 1);
                    }
                    result = c.op == "boardIs" ? match : !match;
                    return true;
                }
                case "word": result = HasWord(c.key); return true;
                case "!word": result = !HasWord(c.key); return true;
                case "tonight": result = KnowsTonight(c.key); return true;
            }
            return false;
        }

        public static bool TryApply(DialogueEffect e)
        {
            switch (e.op)
            {
                case "word": AddWords(!string.IsNullOrEmpty(e.text) ? e.text : e.key); return true;
                case "tonight": AddTonight(e.key); return true;
                case "deathLog": LogDeath(e.key); return true;
                case "boardStrike": Strike(e.key); return true;
                case "boardWrong": MarkWrong(e.key); return true;
            }
            return false;
        }

        private static void SplitKey(string key, out string group, out int index)
        {
            group = key; index = 0;
            int c = key.IndexOf(':');
            if (c > 0)
            {
                group = key.Substring(0, c);
                int.TryParse(key.Substring(c + 1), out index);
            }
        }

        public const string WordColor = "#E8C372";

        /// <summary>⟦词⟧ → 高亮并收进词卡；{board:B:1} → 推理板上填的词。</summary>
        public static string ExpandText(string line, bool collect)
        {
            if (string.IsNullOrEmpty(line)) return line;
            if (line.IndexOf("{board:", StringComparison.Ordinal) >= 0)
            {
                var sb = new StringBuilder();
                int i = 0;
                while (i < line.Length)
                {
                    int open = line.IndexOf("{board:", i, StringComparison.Ordinal);
                    if (open < 0) { sb.Append(line, i, line.Length - i); break; }
                    int close = line.IndexOf('}', open);
                    if (close < 0) { sb.Append(line, i, line.Length - i); break; }
                    sb.Append(line, i, open - i);
                    SplitKey(line.Substring(open + 7, close - open - 7), out var g, out int idx);
                    var v = GetFill(g, idx);
                    sb.Append(string.IsNullOrEmpty(v) ? "＿＿" : v);
                    i = close + 1;
                }
                line = sb.ToString();
            }
            if (line.IndexOf('⟦') >= 0)
            {
                var sb = new StringBuilder();
                int i = 0;
                while (i < line.Length)
                {
                    int open = line.IndexOf('⟦', i);
                    if (open < 0) { sb.Append(line, i, line.Length - i); break; }
                    int close = line.IndexOf('⟧', open);
                    if (close < 0) { sb.Append(line, i, line.Length - i); break; }
                    sb.Append(line, i, open - i);
                    string w = line.Substring(open + 1, close - open - 1);
                    // ⟦显示文字|词卡⟧：显示和收进的不一样（例如「十点一刻」收成「22:15」）
                    string shown = w, card = w;
                    int bar = w.IndexOf('|');
                    if (bar > 0) { shown = w.Substring(0, bar); card = w.Substring(bar + 1); }
                    if (collect) AddWord(card);
                    sb.Append("<color=").Append(WordColor).Append('>').Append(shown).Append("</color>");
                    i = close + 1;
                }
                line = sb.ToString();
            }
            return line;
        }

        /// <summary>给不支持富文本的地方用：去掉 ⟦⟧。</summary>
        public static string Plain(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('⟦') < 0) return line;
            var sb = new StringBuilder();
            int i = 0;
            while (i < line.Length)
            {
                int open = line.IndexOf('⟦', i);
                if (open < 0) { sb.Append(line, i, line.Length - i); break; }
                int close = line.IndexOf('⟧', open);
                if (close < 0) { sb.Append(line, i, line.Length - i); break; }
                sb.Append(line, i, open - i);
                string w = line.Substring(open + 1, close - open - 1);
                int bar = w.IndexOf('|');
                sb.Append(bar > 0 ? w.Substring(0, bar) : w);
                i = close + 1;
            }
            return sb.ToString();
        }
    }
}
