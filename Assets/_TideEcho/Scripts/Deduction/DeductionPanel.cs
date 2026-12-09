using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 回溯笔记界面（N 键）：推理板 / 今晚 / 词卡 / 死亡档案。运行时搭建，不需要场景里预先摆好。
    /// 打开时游戏暂停（StoryUi.ModalOpen），关掉时如果有刚确认的组，接着播它的节点。
    /// </summary>
    public class DeductionPanel : MonoBehaviour
    {
        public const KeyCode Key = KeyCode.N;
        public static DeductionPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root != null && Instance._root.gameObject.activeSelf;

        private enum Tab { Board, Tonight, Cards, Deaths }

        private static readonly Color Paper = new Color(0.93f, 0.90f, 0.82f, 1f);
        private static readonly Color PaperDark = new Color(0.86f, 0.82f, 0.72f, 1f);
        private static readonly Color Ink = new Color(0.16f, 0.15f, 0.14f, 1f);
        private static readonly Color InkSoft = new Color(0.38f, 0.36f, 0.33f, 1f);
        private static readonly Color Red = new Color(0.66f, 0.16f, 0.12f, 1f);
        private static readonly Color Green = new Color(0.18f, 0.42f, 0.30f, 1f);
        private static readonly Color Sea = new Color(0.10f, 0.20f, 0.27f, 1f);

        private RectTransform _root;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _clock;
        private readonly Dictionary<Tab, Button> _tabs = new Dictionary<Tab, Button>();
        private Tab _tab = Tab.Board;
        private bool _dirty;
        private Button _corner;
        private Text _cornerLabel;
        private readonly Dictionary<string, string> _messages = new Dictionary<string, string>();
        private bool _tonightTutorialShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Object.FindObjectOfType<TideEchoGame>() == null || Instance != null) return;
            var go = new GameObject("DeductionPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<DeductionPanel>();
        }

        private void Awake()
        {
            Instance = this;
            DeductionBoard.Changed += MarkDirty;
            GameEvents.StateChanged += MarkDirty;
        }

        private void OnDestroy()
        {
            DeductionBoard.Changed -= MarkDirty;
            GameEvents.StateChanged -= MarkDirty;
            if (Instance == this) Instance = null;
        }

        private void MarkDirty() => _dirty = true;

        private static bool CanOpenNow()
        {
            if (DialogueManager.IsDialogueActive || AreaManager.IsTransitioning || TimeLoopManager.IsRewinding) return false;
            if (StoryUi.ModalOpen || InventoryPanelController.IsOpen) return false;
            var director = ReusableCinematicDirector.Instance;
            return director == null || !director.IsActive;
        }

        private void Update()
        {
            DeductionBoard.FlushToasts();
            EnsureCorner();
            UpdateCorner();

            if (IsOpen)
            {
                if (Input.GetKeyDown(Key) || Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
                if (Input.GetKeyDown(KeyCode.Alpha1)) SetTab(Tab.Board);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SetTab(Tab.Tonight);
                if (Input.GetKeyDown(KeyCode.Alpha3)) SetTab(Tab.Cards);
                if (Input.GetKeyDown(KeyCode.Alpha4)) SetTab(Tab.Deaths);
                if (_dirty) Rebuild();
                if (_clock != null && TideEchoGame.Instance != null) _clock.text = TideEchoGame.Instance.State.currentTimeLabel;
            }
            else if (Input.GetKeyDown(Key) && CanOpenNow())
            {
                Open();
            }
        }

        // ---------------- 打开 / 关闭 ----------------

        public void Open() => Open(_tab);

        private void Open(Tab tab)
        {
            if (!EnsureBuilt()) return;
            _tab = tab;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            StoryUi.ModalOpen = true;
            Rebuild();
        }

        /// <summary>剧情里要求玩家去看推理板时调用（例如「今晚」页第一次打开）。</summary>
        public static void OpenTonight()
        {
            if (Instance == null) return;
            Instance.StartCoroutine(Instance.OpenWhenFree(Tab.Tonight));
        }

        public static void OpenBoard()
        {
            if (Instance == null) return;
            Instance.StartCoroutine(Instance.OpenWhenFree(Tab.Board));
        }

        private System.Collections.IEnumerator OpenWhenFree(Tab tab)
        {
            while (!CanOpenNow()) yield return null;
            Open(tab);
        }

        public void Close()
        {
            if (_root == null) return;
            _root.gameObject.SetActive(false);
            StoryUi.ModalOpen = false;
            if (_tab == Tab.Cards) DeductionBoard.ClearNewWords();
            _messages.Clear();
            var node = DeductionBoard.TakePendingNode();
            if (!string.IsNullOrEmpty(node)) TideEchoGame.Instance?.Dialogue?.StartNode(node);
        }

        private void SetTab(Tab t)
        {
            if (_tab == Tab.Cards && t != Tab.Cards) DeductionBoard.ClearNewWords();
            _tab = t;
            Rebuild();
        }

        // ---------------- 右上角按钮 ----------------

        private void EnsureCorner()
        {
            if (_corner != null) return;
            var canvas = StoryUi.RootCanvas();
            if (canvas == null) return;
            var img = StoryUi.Image("NotebookButton", canvas.transform, null, Vector2.zero, new Vector2(210f, 54f));
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
            r.pivot = new Vector2(1f, 1f);
            r.anchoredPosition = new Vector2(-24f, -24f);
            img.color = new Color(0.08f, 0.13f, 0.18f, 0.88f);
            _corner = img.gameObject.AddComponent<Button>();
            _corner.onClick.AddListener(() => { if (IsOpen) Close(); else if (CanOpenNow()) Open(); });
            _cornerLabel = MakeText("Label", r, "笔记本  N", 24, new Color(0.95f, 0.93f, 0.88f, 1f), TextAnchor.MiddleCenter);
            Stretch(_cornerLabel.rectTransform);
        }

        private void UpdateCorner()
        {
            if (_corner == null) return;
            var s = DeductionBoard.State;
            bool show = s != null && (s.words.Count > 0 || s.tonight.Count > 0 || TideEchoGame.Instance.State.loopIndex >= 1);
            bool busy = DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding;
            _corner.gameObject.SetActive(show && !busy && !IsOpen);
            if (_cornerLabel != null && s != null)
                _cornerLabel.text = s.newWords.Count > 0 ? "笔记本  N  <color=#E8C372>●</color>" : "笔记本  N";
        }

        // ---------------- 搭界面 ----------------

        private bool EnsureBuilt()
        {
            if (_root != null) return true;
            var canvas = StoryUi.RootCanvas();
            if (canvas == null) return false;

            _root = StoryUi.Rect("RewindNotebookPanel", canvas.transform);
            Stretch(_root);
            var sub = _root.gameObject.AddComponent<Canvas>();
            sub.overrideSorting = true;
            sub.sortingOrder = 165;
            _root.gameObject.AddComponent<GraphicRaycaster>();
            var dim = _root.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.03f, 0.05f, 0.72f);

            var book = Box("Book", _root, Paper, Vector2.zero, new Vector2(1560f, 920f));
            var title = MakeText("Title", book, "回溯笔记", 38, Ink, TextAnchor.UpperLeft);
            Place(title.rectTransform, new Vector2(40f, -26f), new Vector2(400f, 54f));
            _clock = MakeText("Clock", book, "", 28, InkSoft, TextAnchor.UpperRight);
            Place(_clock.rectTransform, new Vector2(1100f, -32f), new Vector2(420f, 44f));
            var hint = MakeText("Close", book, "N / Esc 关闭　1–4 切换页签", 20, InkSoft, TextAnchor.LowerRight);
            Place(hint.rectTransform, new Vector2(1020f, -880f), new Vector2(500f, 30f));

            string[] names = { "推理板", "今晚", "词卡", "死亡档案" };
            for (int i = 0; i < 4; i++)
            {
                var t = (Tab)i;
                var b = MakeButton(book, names[i], 26, new Vector2(40f + i * 190f, -92f), new Vector2(176f, 52f), () => SetTab(t));
                _tabs[t] = b;
            }

            var view = StoryUi.Rect("View", book);
            view.anchorMin = view.anchorMax = new Vector2(0f, 1f);
            view.pivot = new Vector2(0f, 1f);
            view.anchoredPosition = new Vector2(40f, -160f);
            view.sizeDelta = new Vector2(1480f, 700f);
            view.gameObject.AddComponent<RectMask2D>();
            var viewImg = view.gameObject.AddComponent<Image>();
            viewImg.color = new Color(0f, 0f, 0f, 0f);

            _content = StoryUi.Rect("Content", view);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 0f);
            var vlg = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.padding = new RectOffset(0, 24, 0, 24);
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            var fit = _content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = view.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40f;
            _scroll.viewport = view;

            _root.gameObject.SetActive(false);
            return true;
        }

        private void Rebuild()
        {
            _dirty = false;
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            foreach (var kv in _tabs)
            {
                var img = kv.Value.GetComponent<Image>();
                img.color = kv.Key == _tab ? Sea : PaperDark;
                var label = kv.Value.GetComponentInChildren<Text>();
                if (label != null) label.color = kv.Key == _tab ? Paper : Ink;
            }
            var s = DeductionBoard.State;
            if (s == null) return;
            switch (_tab)
            {
                case Tab.Board: BuildBoard(s); break;
                case Tab.Tonight: BuildTonight(s); break;
                case Tab.Cards: BuildCards(s); break;
                case Tab.Deaths: BuildDeaths(s); break;
            }
            if (_tabs.TryGetValue(Tab.Cards, out var cardsTab))
            {
                var label = cardsTab.GetComponentInChildren<Text>();
                if (label != null) label.text = s.newWords.Count > 0 ? "词卡 ●" : "词卡 " + s.words.Count;
            }
        }

        // ---------------- 推理板 ----------------

        private void BuildBoard(DeductionState s)
        {
            int shown = 0;
            foreach (var g in DeductionBoard.Data.groups)
            {
                if (g == null) continue;
                if (!DeductionBoard.IsUnlocked(g))
                {
                    var locked = Row(_content, 40f);
                    var t = MakeText("Locked", locked, g.id + " · ？？？　还没有线索", 24, InkSoft, TextAnchor.MiddleLeft);
                    Stretch(t.rectTransform);
                    continue;
                }
                shown++;
                BuildGroup(g, s);
            }
            if (shown == 0)
                Note(_content, "推理板还是空的。对话和调查里高亮的词会收进词卡；有了线索，这里会出现要想清楚的事。", InkSoft);
            else
                Note(_content, "每一空只能从词卡里选。一组全对才能确认。没确认的 B 组也能拿去用：填了什么，出发时就按你填的去做。", InkSoft);
        }

        private void BuildGroup(DeductionGroup g, DeductionState s)
        {
            bool done = DeductionBoard.IsConfirmed(g.id);
            var card = Column(_content, done ? new Color(0.86f, 0.90f, 0.84f, 1f) : PaperDark, 12f, new RectOffset(26, 26, 18, 20));

            var head = MakeText("Head", card, g.id + " · " + g.title + (string.IsNullOrEmpty(g.tag) ? "" : "　<size=20><color=#6B6458>" + g.tag + "</color></size>"), 30, Ink, TextAnchor.UpperLeft);
            Fit(head);

            var parts = new object[g.blanks.Length];
            for (int i = 0; i < g.blanks.Length; i++)
            {
                string v = DeductionBoard.GetFill(g.id, i);
                string mark = Circled(i);
                bool wrong = DeductionBoard.IsWrongMarked(g.id, i);
                parts[i] = string.IsNullOrEmpty(v)
                    ? "<color=#8A8274>［" + mark + "＿＿＿＿］</color>"
                    : "<color=" + (wrong ? "#A8291F" : done ? "#2E6B4C" : "#1B3D52") + ">［" + mark + v + "］</color>";
            }
            string sentence;
            try { sentence = string.Format(g.text, parts); } catch { sentence = g.text; }
            var sent = MakeText("Sentence", card, sentence, 30, Ink, TextAnchor.UpperLeft);
            sent.lineSpacing = 1.25f;
            Fit(sent);

            if (done)
            {
                var ok = MakeText("Done", card, "已确认。" + (g.done ?? ""), 24, Green, TextAnchor.UpperLeft);
                Fit(ok);
                return;
            }

            for (int i = 0; i < g.blanks.Length; i++)
            {
                int idx = i;
                var row = Row(card, 50f);
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 10f;
                hl.childControlWidth = false;
                hl.childControlHeight = false;
                hl.childForceExpandWidth = false;
                hl.childAlignment = TextAnchor.MiddleLeft;
                var lab = MakeText("N", row, Circled(i), 28, Ink, TextAnchor.MiddleCenter);
                lab.rectTransform.sizeDelta = new Vector2(44f, 46f);
                string current = DeductionBoard.GetFill(g.id, i);
                foreach (var opt in g.blanks[i].options)
                {
                    string o = opt;
                    bool owned = DeductionBoard.HasWord(o);
                    bool selected = current == o;
                    var b = MakeButton(row, owned ? o : "？？？", 24, Vector2.zero, new Vector2(Mathf.Max(120f, 30f * o.Length + 40f), 46f),
                        () => { DeductionBoard.SetFill(g.id, idx, selected ? null : o); _messages.Remove(g.id); });
                    b.interactable = owned;
                    var img = b.GetComponent<Image>();
                    img.color = selected ? Sea : owned ? Paper : new Color(0.80f, 0.77f, 0.70f, 1f);
                    var t = b.GetComponentInChildren<Text>();
                    t.color = selected ? Paper : owned ? Ink : InkSoft;
                }
                if (DeductionBoard.IsWrongMarked(g.id, i))
                {
                    var w = MakeText("Wrong", row, "上一次按这个去做，不对。", 20, Red, TextAnchor.MiddleLeft);
                    w.rectTransform.sizeDelta = new Vector2(320f, 46f);
                }
            }

            var btns = Row(card, 54f);
            var bh = btns.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 14f;
            bh.childControlWidth = false;
            bh.childControlHeight = false;
            bh.childForceExpandWidth = false;
            bh.childAlignment = TextAnchor.MiddleLeft;
            var confirm = MakeButton(btns, "确认", 26, Vector2.zero, new Vector2(150f, 50f), () => DoConfirm(g));
            confirm.GetComponent<Image>().color = Sea;
            confirm.GetComponentInChildren<Text>().color = Paper;
            int level = DeductionBoard.HintLevel(g.id);
            int max = g.hints != null ? g.hints.Length : 0;
            var hint = MakeButton(btns, level >= max ? "提示已看完" : "笔记本的提示（" + level + "/" + max + "）", 22, Vector2.zero, new Vector2(300f, 50f), () => DeductionBoard.RevealHint(g.id));
            hint.interactable = level < max;
            if (_messages.TryGetValue(g.id, out var msg))
            {
                var m = MakeText("Msg", btns, msg, 22, Red, TextAnchor.MiddleLeft);
                m.rectTransform.sizeDelta = new Vector2(700f, 50f);
            }

            if (DeductionBoard.IsStruck(g.id))
                Fit(MakeText("Struck", card, "上一轮按这条结论行动，死了。已经划掉，重新想。", 22, Red, TextAnchor.UpperLeft));

            if (level > 0 && g.hints != null)
            {
                var lines = new List<string>();
                for (int i = 0; i < level && i < g.hints.Length; i++) lines.Add((i + 1) + ". " + g.hints[i]);
                Fit(MakeText("Hints", card, string.Join("\n", lines), 22, InkSoft, TextAnchor.UpperLeft));
            }
        }

        private void DoConfirm(DeductionGroup g)
        {
            var r = DeductionBoard.Confirm(g.id);
            switch (r)
            {
                case ConfirmResult.Incomplete: _messages[g.id] = "还有空没填。"; break;
                case ConfirmResult.AlmostRight: _messages[g.id] = "有一处对不上。"; break;
                case ConfirmResult.Wrong: _messages[g.id] = "和看到的对不上。"; break;
                case ConfirmResult.Confirmed:
                    _messages.Remove(g.id);
                    GameEvents.Toast("推理板 " + g.id + " · " + g.title + "：确认");
                    break;
            }
            _dirty = true;
        }

        private static string Circled(int i)
        {
            string[] c = { "①", "②", "③", "④", "⑤", "⑥" };
            return i < c.Length ? c[i] : (i + 1).ToString();
        }

        // ---------------- 今晚 ----------------

        private void BuildTonight(DeductionState s)
        {
            Note(_content, "上一次的记忆，加上今天听来的别人的安排。灰色的是还没打听到的。", InkSoft);
            var game = TideEchoGame.Instance;
            int now = game != null ? game.State.loop.minuteOfDay + (game.State.loop.day - LoopState.StartDay) * 1440 : 0;
            foreach (var e in DeductionBoard.Data.tonight.OrderBy(x => x.minute))
            {
                bool known = DeductionBoard.KnowsTonight(e.id);
                var row = Column(_content, known ? Paper : new Color(0.88f, 0.85f, 0.78f, 1f), 4f, new RectOffset(20, 20, 10, 12));
                string status = "";
                if (known)
                {
                    if (DeductionBoard.SeenThisLoop(e.id)) status = "　<color=#2E6B4C>✓ 这一轮看到了</color>";
                    else if (e.minute + 20 < now) status = "　<color=#A8291F>错过了。下一轮还会发生</color>";
                }
                string head = known ? "<b>" + e.at + "</b>　" + e.place + "　" + e.text : "<color=#8A8274>？？：？？　还不知道</color>";
                Fit(MakeText("T", row, head, 26, Ink, TextAnchor.UpperLeft));
                if (known)
                    Fit(MakeText("S", row, (e.memory ? "上一次的记忆" : "来源：" + e.source) + status, 20, InkSoft, TextAnchor.UpperLeft));
            }
        }

        // ---------------- 词卡 ----------------

        private void BuildCards(DeductionState s)
        {
            if (s.words.Count == 0)
            {
                Note(_content, "还没有词卡。对话和调查里高亮的词，会自动收进来。", InkSoft);
                return;
            }
            Note(_content, "对话里高亮的词会自动收进来。推理板的每一空只能从这里选。", InkSoft);
            var grid = StoryUi.Rect("Grid", _content);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(220f, 56f);
            gl.spacing = new Vector2(14f, 14f);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 6;
            var le = grid.gameObject.AddComponent<LayoutElement>();
            int rows = (s.words.Count + 5) / 6;
            le.preferredHeight = rows * 70f;
            foreach (var w in s.words)
            {
                bool isNew = s.newWords.Contains(w);
                var chip = Box("Chip", grid, isNew ? new Color(0.98f, 0.88f, 0.62f, 1f) : PaperDark, Vector2.zero, Vector2.zero);
                var t = MakeText("W", chip, w + (isNew ? "　<size=18><color=#A8291F>新</color></size>" : ""), 24, Ink, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform);
            }
        }

        // ---------------- 死亡档案 ----------------

        private void BuildDeaths(DeductionState s)
        {
            if (s.deaths.Count == 0)
            {
                Note(_content, "还没有。", InkSoft);
                return;
            }
            Note(_content, "死前看到的东西会变成词卡。按某一组结论行动死了，那一组会被划掉。", InkSoft);
            for (int i = s.deaths.Count - 1; i >= 0; i--)
            {
                var d = s.deaths[i];
                var row = Column(_content, Paper, 4f, new RectOffset(20, 20, 10, 12));
                Fit(MakeText("T", row, "<b>" + d.title + "</b>　第 " + d.loop + " 周目　" + d.at, 26, Ink, TextAnchor.UpperLeft));
                if (!string.IsNullOrEmpty(d.note)) Fit(MakeText("N", row, d.note, 22, InkSoft, TextAnchor.UpperLeft));
            }
        }

        // ---------------- 小工具 ----------------

        private static Text MakeText(string name, Transform parent, string value, int size, Color color, TextAnchor anchor)
        {
            var r = StoryUi.Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = StoryUi.DefaultFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = value;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>放进纵向布局里的文字：高度由布局按文字的 preferredHeight 决定，这里不用再加 ContentSizeFitter。</summary>
        private static void Fit(Text t) { }

        private static RectTransform Box(string name, Transform parent, Color color, Vector2 pos, Vector2 size)
        {
            var r = StoryUi.Rect(name, parent);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            var img = r.gameObject.AddComponent<Image>();
            img.color = color;
            return r;
        }

        private static void Place(RectTransform r, Vector2 topLeft, Vector2 size)
        {
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = topLeft;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        private static Button MakeButton(Transform parent, string label, int size, Vector2 topLeft, Vector2 box, System.Action onClick)
        {
            var r = StoryUi.Rect("Button", parent);
            if (parent.GetComponent<LayoutGroup>() == null) Place(r, topLeft, box);
            else r.sizeDelta = box;
            var img = r.gameObject.AddComponent<Image>();
            img.color = PaperDark;
            var b = r.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onClick());
            var t = MakeText("Label", r, label, size, Ink, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform);
            return b;
        }

        private static RectTransform Row(Transform parent, float height)
        {
            var r = StoryUi.Rect("Row", parent);
            var le = r.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return r;
        }

        private static RectTransform Column(Transform parent, Color bg, float spacing, RectOffset padding)
        {
            var r = StoryUi.Rect("Card", parent);
            var img = r.gameObject.AddComponent<Image>();
            img.color = bg;
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childForceExpandWidth = true;
            return r;
        }

        private static void Note(Transform parent, string text, Color color)
        {
            var t = MakeText("Note", parent, text, 22, color, TextAnchor.UpperLeft);
            Fit(t);
        }
    }
}
