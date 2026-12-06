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
    /// 循环规则（剧本 v2）：
    /// - 回溯回到“回溯断点”（初始 8 月 12 日 16:20）的码头；周目数 +1；本周目变量重置。
    /// - 每次回溯断点后移 breakpointStepMinutes；如果后移后的断点追上了回溯发生时的时间，
    ///   就无法再回溯：判定最终失败（BAD_END_BREAKPOINT），之后重新开始新游戏。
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

        [Header("回溯断点")]
        [Tooltip("每次回溯后，断点往后推移的分钟数。")]
        [Min(0)] public int breakpointStepMinutes = 60;
        [Tooltip("断点追上现在时播放的结局节点。")]
        public string breakpointCaughtNodeId = "BAD_END_BREAKPOINT";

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

            int now = state.NowAbsolute;
            int nextBreakpoint = state.BreakpointAbsolute + breakpointStepMinutes;
            bool caught = nextBreakpoint >= now;

            if (view != null) yield return view.PlayOut(now);

            if (caught)
            {
                game.Notebook?.AddEntry("回溯断点（" + GameState.FormatAbsolute(nextBreakpoint) + "）追上了现在（"
                    + GameState.FormatAbsolute(now) + "）。没有下一次了。");
                if (view != null) yield return view.PlayCaught(now, nextBreakpoint);
                state.SetInt(StoryKeys.Breakpoint, nextBreakpoint); // 结局台词里的 {breakpoint} 显示追上的那个断点
                IsRewinding = false;
                _gameOver = true;
                game.Dialogue?.StartNode(breakpointCaughtNodeId);
                yield break;
            }

            state.SetInt(StoryKeys.Breakpoint, nextBreakpoint);
            ApplyRewindToWorld(reason, cause);

            if (view != null) yield return view.PlayIn(now, nextBreakpoint, state.loopIndex);
            IsRewinding = false;

            if (state.tideMark >= StoryKeys.TideMax)
            {
                CheckTideOverflow();
                yield break;
            }

            GameEvents.RaiseLoopStarted(state.loopIndex);
            string node = cause == RewindCause.Bell && !string.IsNullOrEmpty(bellRewindNodeId) ? bellRewindNodeId : rewindNodeId;
            game.Dialogue?.StartNode(node);
        }

        /// <summary>在白光遮住画面时执行：重置周目、道具、调查点，把玩家放回码头。</summary>
        private void ApplyRewindToWorld(string reason, RewindCause cause)
        {
            var game = Game;
            var state = game.State;

            state.AddInt(StoryKeys.LoopIndex, 1);
            if (cause == RewindCause.BadEnd) state.AddInt(StoryKeys.TideMark, 1);

            state.ResetLoop();
            _minuteAccumulator = 0f;
            game.Inventory?.ResetForNewLoop();
            InvestigationPoint.ResetAllForNewLoop();

            string label = string.IsNullOrEmpty(reason) ? "回溯" : reason;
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
