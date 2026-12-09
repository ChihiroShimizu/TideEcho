using System.Collections;
using UnityEngine;

namespace TideEcho
{
    public enum RewindCause
    {
        Bell,          // 送潮夜 23:17 第七响
        Interruption,  // 澄人意识中断
        BadEnd,        // 危机失败（坏结局）后回溯
        Story,         // 剧情强制回溯（章节结尾等），默认不涨潮
        Debug          // 开发测试
    }

    /// <summary>
    /// 循环规则（剧本 v2.1）：
    /// - 回溯点（Resources/Story/checkpoints.json）= 每次危机前的关键决策节点。剧情效果 checkpoint 标记到达，
    ///   当场拍下世界快照（本周目状态、背包、位置）。
    /// - 危机失败 / 潮钟 → 回溯：回到本周目到达过的回溯点里，第一个“关键线索没拿到”的那个；都拿到了就回到最后一个。
    ///   具体规则由 IRewindRule 决定（默认 RewindSettings，可调）。
    /// - 每次回溯，海岸上的潮水向澄人逼近（潮痕 += 回溯代价）；潮位到浸透线 = 无法再回溯 → 失败，重新开始。
    /// - 锚定的锚点物、回溯笔记、封存进度、潮痕跨周目保留。
    /// - 封存进度只由剧情点（seal 效果）推进，最多 6/7；6/7 后的第七响 = 7/7 永久封存（BAD END C）。
    /// </summary>
    public class TimeLoopManager : MonoBehaviour
    {
        public Vector3 dockSpawnPosition = Vector3.zero;
        public Transform player;

        [Header("回溯起点（有 AreaManager 时使用）")]
        public string rewindAreaId = "harbor";
        public string rewindSpawnId = "dock";

        [Header("剧情节点")]
        [Tooltip("回到起点后播放的节点。")]
        public string bellRewindNodeId = "S01_00_LOOP_START";
        [Tooltip("回到没有指定 rewindNodeId 的回溯点后播放的节点。")]
        public string checkpointRewindNodeId = "REWIND_TO_CHECKPOINT";
        public string permanentSealNodeId = "BAD_END_C_ETERNAL_SUMMER";
        [Tooltip("潮水浸透（潮位到浸透线，无法再回溯）时的结局节点。")]
        public string tideOverflowNodeId = "BAD_END_E_NO_ONE_BELIEVES";

        public const int FinalDay = 14;
        public const int BellMinute = 23 * 60 + 17;

        [Header("时间")]
        [Tooltip("每现实秒推进的游戏分钟数。默认现实 1 分钟 = 游戏 10 分钟。0 = 时间只由剧情推进。对话中、回溯演出中时间暂停。")]
        public float minutesPerRealSecond = 10f / 60f;

        [Header("回溯规则")]
        [Tooltip("潮位上限、每次回溯的代价等。空 = 读 Resources/Story/RewindSettings。")]
        public RewindSettings rewindSettings;

        private float _minuteAccumulator;
        private bool _rewindPending;
        private string _pendingReason;
        private RewindCause _pendingCause;
        private string _pendingNodeId;
        private bool _permanentlySealed;
        private bool _tideWarned;
        private bool _gameOver;
        private IRewindRule _rule;

        /// <summary>回溯演出进行中（锁定玩家输入、背包、存档）。</summary>
        public static bool IsRewinding { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsRewinding = false;

        public bool IsPermanentlySealed => _permanentlySealed;

        public RewindSettings Settings
        {
            get
            {
                if (rewindSettings == null) rewindSettings = RewindSettings.LoadDefault();
                return rewindSettings;
            }
        }

        /// <summary>回溯规则。默认用 RewindSettings；运行时可以换成任何 IRewindRule 实现。</summary>
        public IRewindRule Rule
        {
            get
            {
                if (_rule == null) _rule = Settings;
                StoryKeys.TideMax = _rule.TideMax;
                return _rule;
            }
            set
            {
                _rule = value;
                if (_rule != null) StoryKeys.TideMax = _rule.TideMax;
            }
        }

        private void Awake()
        {
            var _ = Rule; // 同步潮位上限
        }

        /// <summary>读档后按存档里的状态重建内部标记，并丢弃读档前排队的回溯/剧情。</summary>
        public void OnStateLoaded()
        {
            var state = Game != null ? Game.State : null;
            _permanentlySealed = state != null && state.sealProgress >= StoryKeys.SealMax;
            _tideWarned = state != null && state.tideMark >= Rule.TideMax;
            _rewindPending = false;
            _pendingNodeId = null;
            _minuteAccumulator = 0f;
            _gameOver = false;
        }

        private void Update()
        {
            bool dialogueActive = DialogueManager.IsDialogueActive;

            if (!_permanentlySealed && minutesPerRealSecond > 0f && !dialogueActive && !IsRewinding && !_rewindPending && !StoryUi.ModalOpen && !InventoryPanelController.IsOpen)
            {
                _minuteAccumulator += Time.deltaTime * minutesPerRealSecond;
                int whole = Mathf.FloorToInt(_minuteAccumulator);
                if (whole > 0)
                {
                    _minuteAccumulator -= whole;
                    AdvanceMinutes(whole);
                }
            }

            if (dialogueActive || IsRewinding) return;

            if (_gameOver)
            {
                // 最终失败的结局对话结束后，从头开始新游戏。
                _gameOver = false;
                Game?.StartNewGame();
                return;
            }

            if (!string.IsNullOrEmpty(_pendingNodeId))
            {
                string node = _pendingNodeId;
                _pendingNodeId = null;
                Game?.Dialogue?.StartNode(node);
                return;
            }

            if (_rewindPending)
            {
                _rewindPending = false;
                ExecuteRewind(_pendingReason, _pendingCause);
            }
        }

        private TideEchoGame Game => TideEchoGame.Instance;

        // ---------------- 回溯点 ----------------

        /// <summary>
        /// 剧情效果 checkpoint：到达一个回溯点（危机前的决策节点）。当场拍快照，
        /// 所以效果要写在决策“之前”（节点 effects 里，time / location 之后）。
        /// 同一节点里排队的 travel 会按目的地记录位置。
        /// </summary>
        public void MarkCheckpoint(string id)
        {
            var game = Game;
            int index = CheckpointCatalog.IndexOf(id);
            if (game == null || index < 0)
            {
                Debug.LogWarning("[Tide Echo] 未定义的回溯点：" + id);
                return;
            }
            if (index == 0 || IsRewinding) return; // 起点不需要快照

            var state = game.State;
            bool firstTime = state.persistent.FindCheckpoint(id) == null;
            state.SetFlag(CheckpointCatalog.ReachedFlagPrefix + id, true);

            var snapshot = new CheckpointSnapshot
            {
                id = id,
                capturedInLoop = state.loopIndex,
                loop = JsonUtility.FromJson<LoopState>(JsonUtility.ToJson(state.loop)),
                itemIds = game.Inventory != null ? game.Inventory.Snapshot() : new System.Collections.Generic.List<string>()
            };

            var area = AreaManager.Instance;
            if (area != null && area.TryGetPendingDestination(out string pendingArea, out Vector2 pendingPos))
            {
                snapshot.hasPosition = true;
                snapshot.areaId = pendingArea;
                snapshot.x = pendingPos.x;
                snapshot.y = pendingPos.y;
            }
            else
            {
                var p = PlayerTransform;
                if (p != null)
                {
                    snapshot.hasPosition = true;
                    snapshot.x = p.position.x;
                    snapshot.y = p.position.y;
                    snapshot.areaId = area != null && area.CurrentArea != null ? area.CurrentArea.areaId : "";
                }
            }
            state.persistent.StoreCheckpoint(snapshot);

            var def = CheckpointCatalog.Get(index);
            if (firstTime)
            {
                GameEvents.Toast("回溯点：" + def.label);
                game.Notebook?.AddEntry("回溯点「" + def.label + "」：" + def.decision);
            }
        }

        public const string CrisisClearedFlagPrefix = "crisis_cleared:";

        /// <summary>
        /// 危机解决（对话效果 crisisCleared，key = 危机 id）。潮位按 Rule.TideAfterCrisisCleared 退回去，
        /// 默认从头计算。“解决过”记在跨周目旗标里，用来区分第一次解决和补线索后的重解。
        /// </summary>
        public void MarkCrisisCleared(string crisisId)
        {
            var game = Game;
            if (game == null || string.IsNullOrEmpty(crisisId) || IsRewinding) return;
            var state = game.State;
            string flag = CrisisClearedFlagPrefix + crisisId;
            bool firstClear = !state.persistent.HasFlag(flag);
            state.SetFlag(flag, true, true);

            int before = state.tideMark;
            int after = Mathf.Clamp(Rule.TideAfterCrisisCleared(crisisId, before, firstClear), 0, Rule.TideMax);
            if (after == before) return;
            state.SetInt(StoryKeys.TideMark, after);
            _tideWarned = after >= Rule.TideMax;
            GameEvents.Toast("潮水退去了（潮位 " + after + "/" + Rule.TideMax + "）");
            game.Notebook?.AddEntry("危机解决：潮水退回了远处。");
            GameEvents.RaiseAll();
        }

        private Transform PlayerTransform =>
            player != null ? player : (PlayerToolController.Instance != null ? PlayerToolController.Instance.transform : null);

        /// <summary>本周目到达过的回溯点里，第一个关键线索没拿到的；-1 = 都拿到了。</summary>
        public int FindFirstIncompleteCheckpoint()
        {
            var state = Game != null ? Game.State : null;
            if (state == null) return -1;
            int latest = CheckpointCatalog.LatestReached(state);
            for (int i = 0; i <= latest; i++)
            {
                if (!CheckpointCatalog.IsReachedThisLoop(state, i)) continue;
                var def = CheckpointCatalog.Get(i);
                if (def != null && !def.IsSegmentComplete()) return i;
            }
            return -1;
        }

        public RewindPlan PreviewPlan(RewindCause cause)
        {
            var state = Game.State;
            return Rule.Plan(new RewindContext
            {
                cause = cause,
                loopIndex = state.loopIndex,
                tideMark = state.tideMark,
                tideMax = Rule.TideMax,
                latestReachedIndex = CheckpointCatalog.LatestReached(state),
                firstIncompleteIndex = FindFirstIncompleteCheckpoint()
            });
        }

        // ---------------- 时间 ----------------

        public void SetTime(int day, int minuteOfDay)
        {
            var game = Game;
            if (game == null) return;
            game.State.SetClock(day, Mathf.Clamp(minuteOfDay, 0, 24 * 60 - 1));
            CheckBell();
        }

        /// <summary>当前分钟里已经走过的比例（0–1），给画面做平滑过渡用。</summary>
        public float MinuteFraction => _minuteAccumulator;

        /// <summary>
        /// 等待 / 快进到某个时刻：只往后走，不会倒流。目标早于现在 = 第二天的这个时刻。
        /// 返回实际经过的分钟数。剧情效果 waitUntil、等待面板都走这里。
        /// </summary>
        public int WaitUntil(int targetMinuteOfDay, bool allowNextDay = true)
        {
            var game = Game;
            if (game == null) return 0;
            var loop = game.State.loop;
            int now = loop.day * 1440 + loop.minuteOfDay;
            int target = loop.day * 1440 + Mathf.Clamp(targetMinuteOfDay, 0, 1439);
            if (target <= now)
            {
                if (!allowNextDay) return 0;
                target += 1440;
            }
            int delta = target - now;
            _minuteAccumulator = 0f;
            AdvanceMinutes(delta);
            return delta;
        }

        public void AdvanceMinutes(int minutes)
        {
            var game = Game;
            if (game == null || minutes <= 0) return;
            var loop = game.State.loop;
            int total = loop.day * 1440 + loop.minuteOfDay + minutes;
            game.State.SetClock(total / 1440, total % 1440);
            CheckBell();
        }

        private void CheckBell()
        {
            if (_permanentlySealed || _rewindPending) return;
            var loop = Game.State.loop;
            bool reached = loop.day > FinalDay || (loop.day == FinalDay && loop.minuteOfDay >= BellMinute);
            if (!reached) return;

            Game.State.SetClock(FinalDay, BellMinute);
            OnSeventhBell();
        }

        private void OnSeventhBell()
        {
            var game = Game;
            var state = game.State;

            if (state.sealProgress >= StoryKeys.SealMax - 1)
            {
                state.SetInt(StoryKeys.SealProgress, StoryKeys.SealMax);
                _permanentlySealed = true;
                game.Notebook?.AddEntry("潮钟第七响：封存进度 7/7。不要把平静误认为幸福。");
                QueueNode(permanentSealNodeId);
                return;
            }

            TriggerRewind("送潮夜 23:17，潮钟第七响", RewindCause.Bell);
        }

        // ---------------- 封存进度 / 潮痕 ----------------

        /// <summary>剧情点推进封存进度。同一剧情点只计一次；剧情点最多推到 6/7。</summary>
        public bool AddSealPoint(string pointId, int amount = 1)
        {
            var game = Game;
            if (game == null || string.IsNullOrEmpty(pointId)) return false;

            var reached = game.State.persistent.sealPointsReached;
            if (reached.Contains(pointId)) return false;
            reached.Add(pointId);

            int next = Mathf.Min(game.State.sealProgress + Mathf.Max(1, amount), StoryKeys.SealMax - 1);
            game.State.SetInt(StoryKeys.SealProgress, next);
            GameEvents.Toast("封存进度：" + next + "/" + StoryKeys.SealMax);
            return true;
        }

        /// <summary>剧情改了潮痕后调用：潮位到浸透线时只提示，真正的失败发生在下一次回溯。</summary>
        public void CheckTideOverflow()
        {
            var game = Game;
            if (game == null || _tideWarned) return;
            if (game.State.tideMark < Rule.TideMax) return;
            _tideWarned = true;
            game.Notebook?.AddEntry("潮水已经漫到脚边。下一次回溯，就会被它吞没。");
            GameEvents.Toast("潮水漫到了脚边");
        }

        // ---------------- 回溯 ----------------

        public void TriggerRewind(string reason)
        {
            TriggerRewind(reason, RewindCause.Debug);
        }

        public void TriggerRewind(string reason, RewindCause cause)
        {
            if (_permanentlySealed || Game == null || IsRewinding || _gameOver) return;
            if (DialogueManager.IsDialogueActive)
            {
                // 对话中触发（例如选项效果）时，等对话结束再执行，避免打断当前节点。
                _rewindPending = true;
                _pendingReason = reason;
                _pendingCause = cause;
                return;
            }

            ExecuteRewind(reason, cause);
        }

        private void ExecuteRewind(string reason, RewindCause cause)
        {
            if (IsRewinding || Game == null) return;
            StartCoroutine(RewindRoutine(reason, cause));
        }

        private IEnumerator RewindRoutine(string reason, RewindCause cause)
        {
            IsRewinding = true;
            var game = Game;
            var state = game.State;
            var view = RewindTransitionView.Instance;
            var shore = TideShoreView.Instance;
            AreaManager.Instance?.CancelPendingTravel();

            int now = state.NowAbsolute;
            int tideMax = Rule.TideMax;
            int tideBefore = state.tideMark;
            int firstIncomplete = FindFirstIncompleteCheckpoint();
            var plan = PreviewPlan(cause);
            int tideAfter = tideBefore + plan.tideCost;
bool soaked = plan.tideCost > 0 && tideAfter >= tideMax;

            var target = CheckpointCatalog.Get(plan.targetIndex);
            string targetLabel = target != null ? target.label : "码头";
string missing = target != null && plan.tideCost > 0 && plan.targetIndex == firstIncomplete ? target.MissingClueText() : "";

            if (view != null) yield return view.PlayOut(now);
            CgView.Instance?.HideImmediate();
            ChapterCardView.Hide();
if (shore != null)
            {
                shore.Prepare(tideBefore, tideMax);
                if (view != null) yield return view.RevealUnderlay();
                string caption = soaked ? "" : "回到「" + targetLabel + "」"
                    + (!string.IsNullOrEmpty(missing) ? "\n还缺：" + missing : (target != null && !string.IsNullOrEmpty(target.decision) ? "\n" + target.decision : ""));
                yield return shore.Play(tideBefore, Mathf.Min(tideAfter, tideMax), tideMax, soaked, caption);
            }

            if (soaked)
            {
                state.SetInt(StoryKeys.TideMark, tideMax);
                game.Notebook?.AddEntry("潮水漫过了脚踝。没有下一次了。");
                if (shore != null) shore.Hide();
                view?.Hide();
                IsRewinding = false;
                _gameOver = true;
                game.Dialogue?.StartNode(tideOverflowNodeId);
                yield break;
            }

            if (view != null) yield return view.CoverWithFlash();
            if (shore != null) shore.Hide();

            var snapshot = plan.targetIndex > 0 && target != null ? state.persistent.FindCheckpoint(target.id) : null;
            int targetTime = snapshot != null ? snapshot.AbsoluteTime : GameState.ToAbsolute(LoopState.StartDay, LoopState.StartMinute);

            state.SetInt(StoryKeys.TideMark, tideAfter);
            ApplyRewindToWorld(reason, snapshot, targetLabel);

            if (view != null) yield return view.PlayIn(now, targetTime, "第 " + state.loopIndex + " 周目 · 回到 " + targetLabel);
            IsRewinding = false;

            GameEvents.RaiseLoopStarted(state.loopIndex);
            string node = snapshot == null ? bellRewindNodeId
                : (target != null && !string.IsNullOrEmpty(target.rewindNodeId) ? target.rewindNodeId : checkpointRewindNodeId);
            if (!string.IsNullOrEmpty(node)) game.Dialogue?.StartNode(node);
        }

        /// <summary>
        /// 在白光遮住画面时执行：周目 +1；有快照就把本周目状态、背包、位置换成快照，
        /// 没有（回到起点）就清空本周目并放回码头。锚定物和笔记跨周目保留。
        /// </summary>
        private void ApplyRewindToWorld(string reason, CheckpointSnapshot snapshot, string targetLabel)
        {
            var game = Game;
            var state = game.State;

            state.AddInt(StoryKeys.LoopIndex, 1);
            _minuteAccumulator = 0f;
            string label = string.IsNullOrEmpty(reason) ? "回溯" : reason;
            game.Notebook?.AddEntry("第 " + state.loopIndex + " 周目开始：" + label + " → 回到「" + targetLabel + "」");

            if (snapshot != null)
            {
                state.RestoreLoop(snapshot.loop);
                game.Inventory?.Restore(snapshot.itemIds);
                foreach (var id in state.persistent.anchoredItemIds) game.Inventory?.AddItem(id);
                InvestigationPoint.ResetAllForNewLoop();

                bool placed = snapshot.hasPosition && AreaManager.Instance != null
                    && AreaManager.Instance.PlaceAtPosition(snapshot.areaId, new Vector2(snapshot.x, snapshot.y));
                var p = PlayerTransform;
                if (!placed && snapshot.hasPosition && p != null)
                {
                    var g = p.GetComponent<WalkableGuard>();
                    var pos = new Vector3(snapshot.x, snapshot.y, p.position.z);
                    if (g != null) g.Teleport(pos); else p.position = pos;
                }
                GameEvents.RaiseAll();
                return;
            }

            state.ResetLoop();
            game.Inventory?.ResetForNewLoop();
            InvestigationPoint.ResetAllForNewLoop();

            if (AreaManager.Instance != null && AreaManager.Instance.PlaceAt(rewindAreaId, rewindSpawnId))
            {
                // 已由 AreaManager 传送并切换镜头范围
            }
            else if (player != null)
            {
                var guard = player.GetComponent<WalkableGuard>();
                if (guard != null) guard.Teleport(dockSpawnPosition);
                else player.position = dockSpawnPosition;
            }
            GameEvents.RaiseAll();
        }

        private void QueueNode(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return;
            if (DialogueManager.IsDialogueActive) _pendingNodeId = nodeId;
            else Game?.Dialogue?.StartNode(nodeId);
        }
    }
}
