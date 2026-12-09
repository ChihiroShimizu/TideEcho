#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 第一章自动试玩（调试用）：按「第一次玩、死一次」的路线走完第一章，同时估算玩家要花多少时间。
    /// 不模拟按键：读台词按「每秒 readCps 个字 + 翻页」等待，走路按距离 / 步速等待，
    /// 推理板、底片按思考时间等待。等待都用 Time.timeScale 加速，记录的是加速前的时间（= 玩家时间）。
    /// 调试菜单：Tide Echo/Debug Ch1/Autoplay …
    /// </summary>
    public class ChapterOneAutoplay : MonoBehaviour
    {
        public float timeScale = 6f;
        public float readCps = 8f;          // 每秒读几个字
        public float pageSeconds = 0.45f;   // 每翻一页的额外时间
        public float choiceSeconds = 2.5f;
        public float pathFactor = 1.35f;    // 实际走的路比直线长多少
        public float firstVisitLook = 8f;   // 第一次进一个区域，四处看看
        public bool fastReader;             // true = 只看重点、跳着读（老玩家）
        public bool thorough;               // true = 可选内容都看（诊所、阿哲、铁盒、相框、岗亭），推理板错一次

        private DialogueManager Dlg => TideEchoGame.Instance.Dialogue;
        private GameState S => TideEchoGame.Instance.State;
        private float _start;
        private float _segStart;
        private readonly Queue<string> _picks = new Queue<string>();
        private readonly StringBuilder _report = new StringBuilder();
        private readonly HashSet<string> _visited = new HashSet<string>();
        private string _segment = "";
        private const int Read = 0, Walk = 1, Think = 2, Idle = 3;
        private readonly float[] _spent = new float[4];
        private float _readSeconds => _spent[Read];
        private float _walkSeconds => _spent[Walk];
        private float _thinkSeconds => _spent[Think];
        private float _idleSeconds => _spent[Idle];

        /// <param name="profile">0 = 老玩家（跳着读）；1 = 第一次玩（只走主线）；2 = 第一次玩、可选内容都看</param>
        public static void Run(float scale, int profile)
        {
            var go = new GameObject("ChapterOneAutoplay");
            var a = go.AddComponent<ChapterOneAutoplay>();
            a.timeScale = scale;
            a.fastReader = profile == 0;
            a.thorough = profile == 2;
            if (a.fastReader) { a.readCps = 14f; a.pageSeconds = 0.3f; a.choiceSeconds = 1.2f; a.firstVisitLook = 3f; }
            if (a.thorough) { a.readCps = 7f; a.firstVisitLook = 14f; }
        }

        private void Start() => StartCoroutine(Play());

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (PlayerController2D.Instance != null) PlayerController2D.Instance.scriptedWalk = Vector2.zero;
        }

        // ---------------- 路线 ----------------

        private IEnumerator Play()
        {
            yield return null;
            var g = TideEchoGame.Instance;
            g.Dialogue.ForceEnd();
            Time.timeScale = timeScale;
            // 第一章开局：序章结束后的状态
            g.State.persistent = new PersistentState();
            g.State.loop = new LoopState();
            g.State.SetInt(StoryKeys.LoopIndex, 1);
            g.Inventory.ResetForNewLoop();
            AreaManager.Instance.PlaceAt("harbor", "dock");
            g.TimeLoop.SetTime(12, 16 * 60 + 20);
            _start = Time.time;

            yield return Seg("开场（醒来、笔记本）");
            g.Dialogue.StartNode("S01_00_LOOP_START");
            yield return Handle();

            yield return Seg("码头：璃、老岩、手电、撬棍");
            _picks.Enqueue("底片四十円");
            yield return Interact("NPC_RURI_DOCK", "harbor", 575, 1150);
            yield return Interact("S00_01_CREW", "harbor", 540, 1300);
            yield return Interact("GET_FLASHLIGHT", "harbor", 585, 1180);
            yield return Interact("CH1_CAT", "harbor", 640, 230);
            yield return Interact("GET_CROWBAR", "harbor", 700, 455);
            yield return Interact("KUGA_PATROL_NOTICE", "harbor", 585, 110);
            if (S.loop.minuteOfDay >= 1000 && S.loop.minuteOfDay < 1030) yield return Interact("NPC_KUGA_DOCK", "harbor", 530, 160);

            yield return Seg("照相馆：进店、冲胶卷、排底片、推理板 A");
            yield return WalkTo("shop", 640, 560);
            if (S.loop.minuteOfDay < 17 * 60) yield return WaitClock(17 * 60);
            _picks.Enqueue("好");
            yield return WalkTo("darkroom", 525, 1290);   // 走进店门 → 进店那场戏
            yield return Handle();
            _picks.Enqueue("我过过一次今天");
            yield return Board("A", new[] { "27分钟", "3分钟", "另一个人" }, 50f);
            yield return Handle();
            yield return Interact("DARK_DRAWER", "darkroom", 760, 900);
            yield return Interact("DARK_TANK", "darkroom", 430, 760);
            if (thorough) { yield return Interact("DARK_TINS", "darkroom", 350, 830); yield return Interact("NPC_RURI_DARK", "darkroom", 680, 900); }

            yield return Seg("傍晚：码头吵架、推理板 B、侧巷、晚饭");
            yield return WalkTo("harbor", 600, 700);
            if (S.loop.minuteOfDay < 17 * 60 + 40) yield return WaitClock(17 * 60 + 40);
            yield return Handle();
            if (thorough) { yield return Wait(60f, Walk); yield return Interact("AZHE_DOCK", "harbor", 600, 760); }
            yield return Board("B", new[] { "久我", "22:15", "退潮" }, 40f);
            yield return WalkTo("shop", 300, 420);
            if (S.loop.minuteOfDay < 18 * 60 + 40) yield return WaitClock(18 * 60 + 40);
            yield return Handle();
            yield return WalkTo("inn", 500, 900);
            if (S.loop.minuteOfDay < 19 * 60 + 10) yield return WaitClock(19 * 60 + 10);
            yield return Handle();
            yield return Interact("NPC_MASAGO_DINNER", "inn", 540, 640);
            yield return Interact("NPC_NAGI_DINNER", "inn", 365, 880);
            if (thorough) yield return Interact("INN_PHOTO_FRAME", "inn", 300, 760);
            yield return Board("C", new[] { "真砂", "18:40", "显影罐", "西岸旧仓库" }, 45f);
            if (thorough)
            {
                yield return WalkTo("clinic", 545, 900);
                if (S.loop.minuteOfDay < 20 * 60) yield return WaitClock(20 * 60);
                yield return Interact("NPC_NAGI_CLINIC", "clinic", 450, 760);
                yield return Interact("NPC_SAWAKO", "ward", 320, 520);
            }

            yield return Seg("入夜：等到九点半、饭团、等换班过西岸");
            _picks.Enqueue("等 22:15");
            yield return WaitClock(21 * 60 + 25);
            yield return WalkTo("darkroom", 680, 900);
            if (!DialogueManager.IsDialogueActive && !S.HasFlag("night_go")) Dlg.StartNode("NPC_RURI_DARK");
            yield return Handle();

            if (thorough) { yield return Interact("KUGA_BOOTH", "west_night", 610, 1230); yield return Interact("WEST_SIGN", "west_night", 600, 1300); }
            yield return Seg("礁洞（第一次：拧错阀门）");
            yield return Interact("NPC_RURI_CAVE_MOUTH", "west_night", 270, 300, "一起进去");
            yield return Interact("CAVE_MARKS", "reef_cave", 768, 462);
            yield return Interact("CAVE_SPEAKER", "reef_cave", 632, 353);
            yield return Interact("VALVE_LEFT", "reef_cave", 345, 370, "先不动");
            yield return Interact("VALVE_MID", "reef_cave", 530, 360, "拧它");   // 死法「倒灌」→ 回溯

            yield return Seg("回溯后：推理板 D、拧对阀门、门开了");
            _picks.Enqueue("一起进去");
            yield return Handle();
            yield return Interact("CAVE_CRACK", "reef_cave", 816, 604);
            yield return Board("D", new[] { "三", "右边", "左边" }, 45f);
            yield return Interact("VALVE_LEFT", "reef_cave", 345, 370, "拧它");
            yield return Interact("VALVE_MID", "reef_cave", 530, 360, "拧它");
            yield return Interact("VALVE_RIGHT", "reef_cave", 760, 370, "拧它");
            yield return Handle();

            yield return Seg("");
            float total = Time.time - _start;
            _report.AppendLine(string.Format("合计 {0:0.0} 分钟（读台词 {1:0.0}，走路 {2:0.0}，想 {3:0.0}，等待/演出 {4:0.0}）。第一章完成：{5}，周目 {6}，潮位 {7}",
                total / 60f, _readSeconds / 60f, _walkSeconds / 60f, _thinkSeconds / 60f, _idleSeconds / 60f,
                S.HasFlag("ch1_cleared"), S.loopIndex, S.tideMark));
            Debug.Log("[Autoplay] " + (fastReader ? "老玩家" : thorough ? "第一次玩·可选内容都看" : "第一次玩·只走主线") + "\n" + _report);
            Time.timeScale = 1f;
            Destroy(gameObject);
        }

        // ---------------- 步骤 ----------------

        private IEnumerator Seg(string name)
        {
            if (!string.IsNullOrEmpty(_segment))
                _report.AppendLine(string.Format("{0,-28} {1,5:0.0} 分钟　游戏时间 {2}", _segment, (Time.time - _segStart) / 60f, S.currentTimeLabel));
            _segment = name;
            _segStart = Time.time;
            yield break;
        }

        private IEnumerator Interact(string node, string area, float px, float py, string pick = null)
        {
            yield return WalkTo(area, px, py);
            yield return Handle();
            if (pick != null) _picks.Enqueue(pick);
            Dlg.StartNode(node);
            yield return Handle();
        }

        private static readonly Dictionary<string, string[][]> Hops = new Dictionary<string, string[][]>
        {
            // 区域：{ 邻居, 本区域出口像素 x, y, 邻居出生点 }
            { "harbor", new[] { new[] { "shop", "560", "20", "road_left" } } },
            { "shop", new[] { new[] { "harbor", "10", "900", "north" }, new[] { "inn_exterior", "1076", "720", "road" },
                              new[] { "darkroom", "640", "475", "door" }, new[] { "clinic", "212", "8", "door" } } },
            { "inn_exterior", new[] { new[] { "shop", "472", "1440", "road_right" }, new[] { "inn", "530", "884", "door" } } },
            { "inn", new[] { new[] { "inn_exterior", "505", "1144", "door" } } },
            { "darkroom", new[] { new[] { "shop", "527", "1433", "door" } } },
            { "clinic", new[] { new[] { "shop", "545", "1292", "alley_top" }, new[] { "ward", "164", "557", "door" } } },
            { "ward", new[] { new[] { "clinic", "530", "1430", "from_ward" } } },
        };

        private IEnumerator WalkTo(string area, float px, float py)
        {
            yield return Handle();
            var am = AreaManager.Instance;
            int guard = 0;
            while (am.CurrentArea != null && am.CurrentArea.areaId != area && guard++ < 8)
            {
                var path = FindPath(am.CurrentArea.areaId, area);
                if (path == null) { am.PlaceAtPosition(area, am.GetArea(area).PixelToWorld(px, py)); break; }
                var hop = path;
                var from = am.CurrentArea;
                yield return WalkWithin(from.PixelToWorld(float.Parse(hop[1]), float.Parse(hop[2])));
                if (hop[0] == "darkroom" && S.HasFlag("darkroom_locked"))
                {
                    Dlg.StartNode("SHOP_DOOR_GATE");
                    yield return Handle();
                    if (am.CurrentArea.areaId != "darkroom") { yield return WaitClock(17 * 60); continue; }
                }
                else
                {
                    am.PlaceAt(hop[0], hop[3]);
                    yield return Wait(0.6f, Walk);
                }
                yield return Handle();
                if (_visited.Add(am.CurrentArea.areaId)) yield return Wait(firstVisitLook, Walk);
            }
            if (am.CurrentArea != null && am.CurrentArea.areaId == area)
                yield return WalkWithin(am.CurrentArea.PixelToWorld(px, py));
        }

        private string[] FindPath(string from, string to)
        {
            var prev = new Dictionary<string, string[]>();
            var q = new Queue<string>();
            q.Enqueue(from);
            var seen = new HashSet<string> { from };
            while (q.Count > 0)
            {
                var a = q.Dequeue();
                if (!Hops.TryGetValue(a, out var list)) continue;
                foreach (var h in list)
                {
                    if (!seen.Add(h[0])) continue;
                    prev[h[0]] = new[] { a, h[0], h[1], h[2], h[3] };
                    if (h[0] == to)
                    {
                        // 回溯到第一步
                        string cur = to;
                        while (prev[cur][0] != from) cur = prev[cur][0];
                        var p = prev[cur];
                        return new[] { p[1], p[2], p[3], p[4] };
                    }
                    q.Enqueue(h[0]);
                }
            }
            return null;
        }

        private IEnumerator WalkWithin(Vector2 target)
        {
            var player = PlayerController2D.Instance;
            if (player == null) yield break;
            Vector2 start = player.transform.position;
            float dist = Vector2.Distance(start, target) * pathFactor;
            float seconds = dist / Mathf.Max(0.5f, player.walkSpeed);
            float t = 0f;
            // 先横后竖（和演出一样不斜着走），走的时候播对应方向的走路动画。
            // 注意：这里不寻路，会穿过墙和障碍；它只用来估算时间、验证剧情能走通。
            Vector2 corner = new Vector2(target.x, start.y);
            float d1 = Vector2.Distance(start, corner), d2 = Vector2.Distance(corner, target);
            float total = Mathf.Max(0.001f, d1 + d2);
            while (t < seconds)
            {
                if (Busy()) { player.scriptedWalk = Vector2.zero; yield return Handle(); continue; }
                float dt = Time.deltaTime;
                t += dt; _spent[Walk] += dt;
                float along = Mathf.Clamp01(t / seconds) * total;
                Vector2 pos, dir;
                if (along <= d1) { pos = Vector2.MoveTowards(start, corner, along); dir = corner - start; }
                else { pos = Vector2.MoveTowards(corner, target, along - d1); dir = target - corner; }
                player.scriptedWalk = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.zero;
                player.transform.position = pos;
                yield return null;
            }
            player.scriptedWalk = Vector2.zero;
        }

        private IEnumerator WaitClock(int minuteOfDay)
        {
            yield return Handle();
            if (S.loop.minuteOfDay >= minuteOfDay) yield break;
            // 玩家按 T 打开等待面板、调时间、确认
            yield return Wait(4f, Think);
            TideEchoGame.Instance.TimeLoop.WaitUntil(minuteOfDay, false);
            yield return Wait(1.2f, Idle);   // 等定时事件触发
            yield return Handle();
        }

        private IEnumerator Board(string group, string[] values, float think)
        {
            yield return Handle();
            var panel = DeductionPanel.Instance;
            if (!DeductionPanel.IsOpen) panel.Open();
            yield return Wait(think, Think);
            for (int i = 0; i < values.Length; i++)
            {
                if (!DeductionBoard.HasWord(values[i])) _report.AppendLine("  ! 推理板 " + group + " 缺词卡：" + values[i]);
                DeductionBoard.SetFill(group, i, values[i]);
            }
            if (thorough)
            {
                // 第一次填错一处，被提示「有一处对不上」，再想一会儿
                yield return Wait(20f, Think);
            }
            var r = DeductionBoard.Confirm(group);
            _report.AppendLine("  推理板 " + group + "：" + r + "（" + S.currentTimeLabel + "）");
            yield return Wait(1.5f, Think);
            panel.Close();
            yield return Handle();
        }

        // ---------------- 对话、界面 ----------------

        private static bool Busy() => DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding || AreaManager.IsTransitioning
                                       || NegativeSortPanel.Instance != null || DeductionPanel.IsOpen || StoryUi.ModalOpen;

        private IEnumerator Handle()
        {
            int guard = 0;
            while (guard++ < 4000)
            {
                if (TimeLoopManager.IsRewinding || AreaManager.IsTransitioning)
                {
                    _spent[Idle] += Time.deltaTime;
                    yield return null;
                    continue;
                }
                if (NegativeSortPanel.Instance != null)
                {
                    yield return Wait(40f, Think);
                    SolveNegatives();
                    yield return null;
                    continue;
                }
                if (DeductionPanel.IsOpen && !DialogueManager.IsDialogueActive)
                {
                    yield return Wait(6f, Read);   // 看一眼「今晚」页 / 推理板再关上
                    DeductionPanel.Instance.Close();
                    yield return null;
                    continue;
                }
                if (!DialogueManager.IsDialogueActive)
                {
                    // 对话刚结束时可能紧接着有排队的事（剧情回溯、切换区域、定时事件），多等两帧
                    yield return null; yield return null;
                    if (!Busy()) yield break;
                    continue;
                }
                var d = Dlg;
                if (d.IsAwaitingChoice)
                {
                    yield return Wait(choiceSeconds, Think);
                    PickChoice();
                    yield return null;
                    continue;
                }
                if (d.IsBeatPlaying) { _spent[Idle] += Time.deltaTime; yield return null; continue; }
                var node = d.CurrentNode;
                string line = node != null && node.lines != null && d.CurrentLineIndex < node.lines.Length ? node.lines[d.CurrentLineIndex] : "";
                float secs = DeductionBoard.Plain(line).Length / readCps + pageSeconds;
                var before = node;
                int beforeIdx = d.CurrentLineIndex;
                yield return Wait(secs, Read);
                if (DialogueManager.IsDialogueActive && d.CurrentNode == before && d.CurrentLineIndex == beforeIdx && !d.IsAwaitingChoice)
                    d.Continue();
                yield return null;
            }
            _report.AppendLine("  ! 等待超时：node=" + (Dlg.CurrentNode != null ? Dlg.CurrentNode.id : "-")
                + " rewinding=" + TimeLoopManager.IsRewinding + " transitioning=" + AreaManager.IsTransitioning
                + " negatives=" + (NegativeSortPanel.Instance != null) + " board=" + DeductionPanel.IsOpen + " modal=" + StoryUi.ModalOpen
                + " 时间 " + S.currentTimeLabel);
        }

        private void PickChoice()
        {
            var d = Dlg;
            var list = d.VisibleChoices;
            int pick = 0;
            if (_picks.Count > 0)
            {
                string want = _picks.Peek();
                for (int i = 0; i < list.Count; i++)
                {
                    string label = d.Hooks != null ? d.Hooks.ExpandText(list[i].text ?? "") : list[i].text ?? "";
                    if (label.Contains(want)) { pick = i; _picks.Dequeue(); break; }
                }
            }
            d.Choose(pick);
        }

        private static void SolveNegatives()
        {
            var p = NegativeSortPanel.Instance;
            if (p == null) return;
            var t = typeof(NegativeSortPanel);
            var slots = (int[])t.GetField("_slots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(p);
            for (int i = 0; i < slots.Length; i++) slots[i] = i;
            t.GetMethod("Check", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(p, null);
        }

        private IEnumerator Wait(float seconds, int bucket)
        {
            _spent[bucket] += seconds;
            return WaitRoutine(seconds);
        }

        private static IEnumerator WaitRoutine(float seconds)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; yield return null; }
        }
    }
}
#endif
