using System.Collections;
using UnityEngine;

namespace TideEcho
{
    public enum RewindCause
    {
        Bell,          // 送潮夜 23:17 第七响
        Interruption,  // 澄人意识中断
        BadEnd,        // 坏结局后回溯（潮痕 +1）
        Debug          // 开发测试
    }

    /// <summary>
    /// 循环规则（剧本 v2 + 存档点）：
    /// - 剧情里有几个固定的存档点（Resources/Story/checkpoints.json，剧情效果 checkpoint 标记到达）。
    ///   到达时拍一张世界快照（本周目状态、背包、位置），跨周目保留。
    /// - 回溯回到某个存档点；回到哪个、断点每次挪多少由 IRewindRule 决定（默认 RewindSettings，可调）。
    /// - 回溯断点 = 存档点序号。断点越过了本周目到达的最后一个存档点 = 追上了现在：
    ///   最终失败（BAD_END_BREAKPOINT），之后重新开始新游戏。周目数 +1。
    /// - 只有锚定过的锚点物跨周目保留；回溯笔记保留。
    /// - 潮痕不再每次回溯 +1，只在坏结局回溯时 +1；满 10 进入 BAD END E。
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
        [Tooltip("潮钟（剧情）引发的回溯结束后播放的节点。")]
        public string bellRewindNodeId = "S01_00_LOOP_START";
        [Tooltip("调试 / 其他原因引发的回溯结束后播放的节点。")]
        public string rewindNodeId = "REWIND_TEST";
        public string permanentSealNodeId = "BAD_END_C_ETERNAL_SUMMER";
        public string tideOverflowNodeId = "BAD_END_E_NO_ONE_BELIEVES";

        public const int FinalDay = 14;
        public const int BellMinute = 23 * 60 + 17;

        [Header("时间")]
        [Tooltip("每现实秒推进的游戏分钟数。0 = 时间只由剧情 time / advance 效果推进。")]
        public float gameMinutesPerSecond = 0f;

        private float _minuteAccumulator;
        private bool _rewindPending;
        private string _pendingReason;
        private RewindCause _pendingCause;
        private string _pendingNodeId;
        private bool _permanentlySealed;
        private bool _tideOverflowTriggered;

        [Header("存档点 / 回溯断点")]
        [Tooltip("回溯规则参数（退回几个存档点、断点每次后移几个）。空 = 读 Resources/Story/RewindSettings。")]
        public RewindSettings rewindSettings;
        [Tooltip("断点追上现在时播放的结局节点。")]
        public string breakpointCaughtNodeId = "BAD_END_BREAKPOINT";
        [Tooltip("回到非起点存档点后播放的节点（存档点没有单独指定 rewindNodeId 时）。")]
        public string checkpointRewindNodeId = "REWIND_TO_CHECKPOINT";

        private IRewindRule _rule;
        private string _pendingCheckpointId;

        /// <summary>回溯规则。默认用 rewindSettings；运行时可以换成任何 IRewindRule 实现。</summary>
        public IRewindRule Rule
        {
            get
            {
                if (_rule == null)
                {
                    if (rewindSettings == null) rewindSettings = RewindSettings.LoadDefault();
                    _rule = rewindSettings;
                }
                return _rule;
            }
            set => _rule = value;
        }

        public RewindSettings Settings
        {
            get
            {
                if (rewindSettings == null) rewindSettings = RewindSettings.LoadDefault();
                return rewindSettings;
            }
        }

        /// <summary>回溯演出进行中（锁定玩家输入、背包、存档）。</summary>
        public static bool IsRewinding { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsRewinding = false;

        private bool _gameOver;

        public bool IsPermanentlySealed => _permanentlySealed;

        /// <summary>读档后按存档里的状态重建内部标记，并丢弃读档前排队的回溯/剧情。</summary>
        public void OnStateLoaded()
        {
            var state = Game != null ? Game.State : null;
            _permanentlySealed = state != null && state.sealProgress >= StoryKeys.SealMax;
            _tideOverflowTriggered = state != null && state.tideMark >= StoryKeys.TideMax;
            _rewindPending = false;
            _pendingNodeId = null;
            _minuteAccumulator = 0f;
            _gameOver = false;
            _pendingCheckpointId = null;
        }

        private void Update()
        {
            bool dialogueActive = DialogueManager.IsDialogueActive;

            if (!_permanentlySealed && gameMinutesPerSecond > 0f && !dialogueActive)
            {
                _minuteAccumulator += Time.deltaTime * gameMinutesPerSecond;
                int whole = Mathf.FloorToInt(_minuteAccumulator);
                if (whole > 0)
                {
                    _minuteAccumulator -= whole;
                    AdvanceMinutes(whole);
                }
            }

            if (dialogueActive || IsRewinding) return;

            if (_pendingCheckpointId != null && !AreaManagerBusy)
            {
                string id = _pendingCheckpointId;
                _pendingCheckpointId = null;
                CaptureCheckpoint(id);
            }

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

        private static bool AreaManagerBusy =>
            AreaManager.IsTransitioning || (AreaManager.Instance != null && AreaManager.Instance.HasPendingTravel);

        // ---------------- 存档点 ----------------

        /// <summary>
        /// 剧情效果 checkpoint：立即记为本周目已到达；快照等对话结束、传送完成后再拍，
        /// 这样同一节点里的 time / travel / item 效果都会包含在快照里。
        /// </summary>
        public void MarkCheckpoint(string id)
        {
            var game = Game;
            int index = CheckpointCatalog.IndexOf(id);
            if (game == null || index < 0)
            {
                Debug.LogWarning("[Tide Echo] 未定义的存档点：" + id);
                return;
            }
            if (index == 0) return; // 起点不需要快照

            bool first = !game.State.HasReachedCheckpoint(id);
            game.State.SetFlag(GameState.CheckpointFlagPrefix + id, true);
            _pendingCheckpointId = id;
            if (first) GameEvents.Toast("存档点：" + CheckpointCatalog.Get(index).label);
        }

        private void CaptureCheckpoint(string id)
        {
            var game = Game;
            if (game == null) return;
            var snapshot = new CheckpointSnapshot
            {
                id = id,
                capturedInLoop = game.State.loopIndex,
                loop = JsonUtility.FromJson<LoopState>(JsonUtility.ToJson(game.State.loop)),
                itemIds = game.Inventory != null ? game.Inventory.Snapshot() : new System.Collections.Generic.List<string>()
            };
            var p = player != null ? player : (PlayerToolController.Instance != null ? PlayerToolController.Instance.transform : null);
            if (p != null)
            {
                snapshot.hasPosition = true;
                snapshot.x = p.position.x;
                snapshot.y = p.position.y;
                snapshot.areaId = AreaManager.Instance != null && AreaManager.Instance.CurrentArea != null
                    ? AreaManager.Instance.CurrentArea.areaId : "";
            }
            game.State.persistent.StoreCheckpoint(snapshot);
        }

        // ---------------- 时间 ----------------

        public void SetTime(int day, int minuteOfDay)
        {
            var game = Game;
            if (game == null) return;
            game.State.SetClock(day, Mathf.Clamp(minuteOfDay, 0, 24 * 60 - 1));
            CheckBell();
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

        public void CheckTideOverflow()
        {
            var game = Game;
            if (game == null || _tideOverflowTriggered) return;
            if (game.State.tideMark < StoryKeys.TideMax) return;

            _tideOverflowTriggered = true;
            game.Notebook?.AddEntry("潮痕已满。没有人再相信你的话。");
            QueueNode(tideOverflowNodeId);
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

            _pendingCheckpointId = null; // 回溯前没来得及拍的快照作废
            int now = state.NowAbsolute;
            var plan = Rule.Plan(new RewindContext
            {
                breakpointIndex = state.BreakpointIndex,
                latestReachedIndex = state.LatestReachedCheckpointIndex,
                checkpointCount = CheckpointCatalog.Count,
                cause = cause
            });

            if (view != null) yield return view.PlayOut(now);

            if (plan.caught)
            {
                string bpLabel = CheckpointCatalog.Describe(state.BreakpointIndex);
                game.Notebook?.AddEntry("回溯断点（" + bpLabel + "）追上了现在（" + GameState.FormatAbsolute(now) + "）。没有下一次了。");
                if (view != null) yield return view.PlayCaught("断点 " + bpLabel + "  ≥  现在 " + GameState.FormatAbsolute(now));
                IsRewinding = false;
                _gameOver = true;
                game.Dialogue?.StartNode(breakpointCaughtNodeId);
                yield break;
            }

            var target = CheckpointCatalog.Get(plan.targetIndex);
            var snapshot = plan.targetIndex > 0 && target != null ? state.persistent.FindCheckpoint(target.id) : null;
            int targetTime = snapshot != null ? snapshot.AbsoluteTime : GameState.ToAbsolute(LoopState.StartDay, LoopState.StartMinute);

            state.SetInt(StoryKeys.Breakpoint, plan.nextBreakpointIndex);
            ApplyRewindToWorld(reason, cause, snapshot);

            string caption = "第 " + state.loopIndex + " 周目 · 回到 " + (target != null ? target.label : "码头");
            if (view != null) yield return view.PlayIn(now, targetTime, caption);
            IsRewinding = false;

            if (state.tideMark >= StoryKeys.TideMax)
            {
                CheckTideOverflow();
                yield break;
            }

            GameEvents.RaiseLoopStarted(state.loopIndex);
            string node;
            if (snapshot != null)
                node = target != null && !string.IsNullOrEmpty(target.rewindNodeId) ? target.rewindNodeId : checkpointRewindNodeId;
            else if (target != null && !string.IsNullOrEmpty(target.rewindNodeId) && cause == RewindCause.Bell)
                node = target.rewindNodeId;
            else
                node = cause == RewindCause.Bell && !string.IsNullOrEmpty(bellRewindNodeId) ? bellRewindNodeId : rewindNodeId;
            game.Dialogue?.StartNode(node);
        }

        /// <summary>
        /// 在白光遮住画面时执行：周目 +1；有快照就把本周目状态、背包、位置换成快照，
        /// 没有（回到起点）就清空本周目并放回码头。锚定物和笔记跨周目保留。
        /// </summary>
        private void ApplyRewindToWorld(string reason, RewindCause cause, CheckpointSnapshot snapshot)
        {
            var game = Game;
            var state = game.State;

            state.AddInt(StoryKeys.LoopIndex, 1);
            if (cause == RewindCause.BadEnd) state.AddInt(StoryKeys.TideMark, 1);

            _minuteAccumulator = 0f;
            string label = string.IsNullOrEmpty(reason) ? "回溯" : reason;

            if (snapshot != null)
            {
                state.RestoreLoop(snapshot.loop);
                game.Inventory?.Restore(snapshot.itemIds);
                foreach (var id in state.persistent.anchoredItemIds) game.Inventory?.AddItem(id);
                InvestigationPoint.ResetAllForNewLoop();
                var def = CheckpointCatalog.Get(CheckpointCatalog.IndexOf(snapshot.id));
                game.Notebook?.AddEntry("第 " + state.loopIndex + " 周目开始：" + label + " → 回到存档点「" + (def != null ? def.label : snapshot.id) + "」");

                bool placed = snapshot.hasPosition && AreaManager.Instance != null
                    && AreaManager.Instance.PlaceAtPosition(snapshot.areaId, new Vector2(snapshot.x, snapshot.y));
                if (!placed && snapshot.hasPosition && player != null)
                {
                    var g = player.GetComponent<WalkableGuard>();
                    var pos = new Vector3(snapshot.x, snapshot.y, player.position.z);
                    if (g != null) g.Teleport(pos); else player.position = pos;
                }
                GameEvents.RaiseAll();
                return;
            }

            state.ResetLoop();
            game.Inventory?.ResetForNewLoop();
            InvestigationPoint.ResetAllForNewLoop();
            game.Notebook?.AddEntry("第 " + state.loopIndex + " 周目开始：" + label);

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
