#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace TideEcho.EditorTools
{
    /// <summary>Play 模式下的剧情调试入口：跳过前置流程，直接测试某一段。</summary>
    public static class TideEchoDebugMenu
    {
        private const string Menu = "Tide Echo/Debug (Play Mode)/";

        [MenuItem(Menu + "Jump: Darkroom Done (note found)")]
        private static void JumpDarkroomDone()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            game.State.SetFlag("seen_S00_02", true);
            game.State.SetFlag("note_found", true);
            game.Inventory.AddItem("anchor_shell");
            Debug.Log("[Tide Echo][Debug] 已设置：见过璃、找到便条、持有贝壳。");
        }

        [MenuItem(Menu + "Start: Ruri Ready For Night")]
        private static void StartRuriReady()
        {
            TideEchoGame.Instance?.Dialogue?.StartNode("RURI_READY_FOR_NIGHT");
        }

        [MenuItem(Menu + "Give: All Tools")]
        private static void GiveTools()
        {
            var inv = TideEchoGame.Instance?.Inventory;
            if (inv == null) return;
            inv.AddItem("old_camera");
            inv.AddItem("flashlight");
            inv.AddItem("crowbar");
        }

        [MenuItem(Menu + "Time: Night (22:30)")]
        private static void Night()
        {
            TideEchoGame.Instance?.TimeLoop?.SetTime(TideEchoGame.Instance.State.loop.day, 22 * 60 + 30);
        }

        [MenuItem(Menu + "Rewind: Bell Now")]
        private static void BellNow()
        {
            TideEchoGame.Instance?.TimeLoop?.TriggerRewind("调试：潮钟", RewindCause.Bell);
        }

        [MenuItem(Menu + "Tide: Set To Max - 1")]
        private static void TideNearMax()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            // 下一次（非免费）回溯必然浸透。
            game.State.SetInt(StoryKeys.TideMark, StoryKeys.TideMax - 1);
        }

        [MenuItem(Menu + "Tide: Reset To 0")]
        private static void TideReset() => TideEchoGame.Instance?.State.SetInt(StoryKeys.TideMark, 0);

        [MenuItem(Menu + "Rewind: Crisis Failed (BadEnd)")]
        private static void CrisisFailed() => TideEchoGame.Instance?.TimeLoop?.TriggerRewind("调试：危机失败", RewindCause.BadEnd);

        [MenuItem(Menu + "Rewind: Crisis Cleared (debug)")]
        private static void CrisisCleared() => TideEchoGame.Instance?.TimeLoop?.MarkCrisisCleared("debug_" + UnityEngine.Random.Range(0, 99999));

        [MenuItem(Menu + "Rewind: Cost +1")]
        private static void CostUp() => TuneRule(1, 0);

        [MenuItem(Menu + "Rewind: Cost -1")]
        private static void CostDown() => TuneRule(-1, 0);

        [MenuItem(Menu + "Rewind: Tide Max +2")]
        private static void MaxUp() => TuneRule(0, 2);

        [MenuItem(Menu + "Rewind: Tide Max -2")]
        private static void MaxDown() => TuneRule(0, -2);

        // 直接改 RewindSettings 资源（Play 结束后保留），方便边玩边调。
        private static void TuneRule(int cost, int max)
        {
            var loop = TideEchoGame.Instance?.TimeLoop;
            var settings = loop?.Settings;
            if (settings == null) return;
            settings.rewindCost = Mathf.Max(0, settings.rewindCost + cost);
            settings.tideMax = Mathf.Max(1, settings.tideMax + max);
            loop.Rule = settings; // 同步潮位上限
            EditorUtility.SetDirty(settings);
            GameEvents.RaiseStateChanged();
            Debug.Log("[Tide Echo][Debug] RewindSettings：rewindCost=" + settings.rewindCost + " tideMax=" + settings.tideMax);
        }

        [MenuItem(Menu + "Dialogue: Force End")]
        private static void ForceEndDialogue()
        {
            TideEchoGame.Instance?.Dialogue?.ForceEnd();
            CgView.Instance?.HideImmediate();   // 强制结束时不会走到关 CG 的那一句
            ChapterCardView.Hide();
        }

        [MenuItem(Menu + "Checkpoint: Reach Next")]
        private static void ReachNext()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            var next = CheckpointCatalog.Get(CheckpointCatalog.LatestReached(game.State) + 1);
            if (next == null) { Debug.Log("[Tide Echo][Debug] 已到达最后一个回溯点。"); return; }
            game.TimeLoop?.MarkCheckpoint(next.id);
        }

        [MenuItem(Menu + "Log: Checkpoints")]
        private static void LogCheckpoints()
        {
            var game = TideEchoGame.Instance;
            if (game == null || game.TimeLoop == null) return;
            var s = game.State;
            var plan = game.TimeLoop.PreviewPlan(RewindCause.BadEnd);
            var sb = new System.Text.StringBuilder("[Tide Echo][Debug] 潮位 " + s.tideMark + "/" + StoryKeys.TideMax
                + "  危机失败将回到：" + CheckpointCatalog.Get(plan.targetIndex)?.label + "（潮位 +" + plan.tideCost + "）");
            for (int i = 0; i < CheckpointCatalog.Count; i++)
            {
                var def = CheckpointCatalog.Get(i);
                var snap = s.persistent.FindCheckpoint(def.id);
                sb.Append("\n  " + i + " " + def.id + " reachedThisLoop=" + CheckpointCatalog.IsReachedThisLoop(s, i)
                    + " segmentDone=" + def.IsSegmentComplete() + (def.IsSegmentComplete() ? "" : " 缺：" + def.MissingClueText())
                    + (snap != null ? " snapshot=" + GameState.FormatAbsolute(snap.AbsoluteTime) + " @" + snap.areaId + " loop" + snap.capturedInLoop : ""));
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem(Menu + "Prologue: Go To Inn (after S00-02)")]
        private static void JumpInn()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            game.State.SetFlag("seen_S00_02", true);
            game.TimeLoop?.SetTime(12, 19 * 60);
            AreaManager.Instance?.PlaceAt("inn", "door");
        }

        [MenuItem(Menu + "Prologue: Start Night Stealth (S00-04)")]
        private static void JumpStealth()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            game.State.SetFlag("seen_S00_02", true);
            game.State.SetFlag("seen_S00_03", true);
            game.Dialogue?.StartNode("S00_04_SMS");
        }

        [MenuItem(Menu + "Prologue: Festival (S00-05)")]
        private static void JumpFestival() => TideEchoGame.Instance?.Dialogue?.StartNode("S00_05_MONTAGE");

        [MenuItem(Menu + "Prologue: Log Stealth")]
        private static void LogStealth()
        {
            var d = StealthDirector.Instance;
            var p = PlayerController2D.Instance;
            Debug.Log("[Tide Echo][Debug] stealth active=" + (d != null && d.IsActive) + " suspicion=" + (d != null ? d.Suspicion : 0f)
                + " player=" + (p != null ? (Vector2)p.transform.position : Vector2.zero)
                + " area=" + (AreaManager.Instance?.CurrentArea != null ? AreaManager.Instance.CurrentArea.areaId : "")
                + " battery=" + (p != null ? p.GetComponent<ToolUseSystem>().Battery : 0f));
        }

        [MenuItem(Menu + "Log: State")]
        private static void LogState()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            var s = game.State;
            Debug.Log("[Tide Echo][Debug] loop=" + s.loopIndex + " time=" + s.currentTimeLabel + " loc=" + s.currentLocationLabel
                + " objective=" + (game.Objectives != null ? game.Objectives.CurrentId : "")
                + " flags=[" + string.Join(",", s.loop.flags) + "] items=[" + string.Join(",", game.Inventory.ItemIds) + "]"
                + " sprites=" + ProceduralSprites.Count + " tide=" + s.tideMark + "/" + StoryKeys.TideMax);

            int total = 0, active = 0, withIcon = 0, iconShown = 0;
            foreach (var p in Object.FindObjectsOfType<InvestigationPoint>(true))
            {
                total++;
                if (p.gameObject.activeInHierarchy) active++;
                var icon = p.visualRoot != null ? p.visualRoot.transform.Find(InvestigationPoint.IconName) : null;
                var r = icon != null ? icon.GetComponent<SpriteRenderer>() : null;
                if (r != null && r.sprite != null) withIcon++;
                if (r != null && r.sprite != null && r.gameObject.activeInHierarchy) iconShown++;
            }
            var player = Object.FindObjectOfType<PlayerController2D>();
            var use = player != null ? player.GetComponent<ToolUseSystem>() : null;
            var sb = new System.Text.StringBuilder("[Tide Echo][Debug] player=" + (player != null ? (Vector2)player.transform.position : Vector2.zero)
                + " facing=" + (player != null ? player.Facing.ToString() : "?") + " flashlight=" + (use != null && use.FlashlightOn)
                + " registry=" + InvestigationPoint.All.Count);
            foreach (var p in Object.FindObjectsOfType<InvestigationPoint>(true))
            {
                if (!p.hiddenUntilLit && p.requiredTool == ToolType.None) continue;
                sb.Append("\n  " + p.displayName + " pos=" + (Vector2)p.transform.position + " active=" + p.gameObject.activeInHierarchy
                    + " lit=" + p.IsLit + " consumed=" + p.IsConsumed + " visual=" + (p.visualRoot != null && p.visualRoot.activeSelf)
                    + " inRegistry=" + System.Linq.Enumerable.Contains(InvestigationPoint.All, p));
            }
            Debug.Log(sb.ToString());
            Debug.Log("[Tide Echo][Debug] points=" + total + " active=" + active + " iconSprite=" + withIcon + " iconVisible=" + iconShown);
        }

        [MenuItem(Menu + "Jump: Darkroom Done (note found)", true)]
        [MenuItem(Menu + "Start: Ruri Ready For Night", true)]
        [MenuItem(Menu + "Give: All Tools", true)]
        [MenuItem(Menu + "Time: Night (22:30)", true)]
        [MenuItem(Menu + "Rewind: Bell Now", true)]
        [MenuItem(Menu + "Tide: Set To Max - 1", true)]
        [MenuItem(Menu + "Tide: Reset To 0", true)]
        [MenuItem(Menu + "Rewind: Crisis Failed (BadEnd)", true)]
        [MenuItem(Menu + "Rewind: Crisis Cleared (debug)", true)]
        [MenuItem(Menu + "Rewind: Cost +1", true)]
        [MenuItem(Menu + "Rewind: Cost -1", true)]
        [MenuItem(Menu + "Rewind: Tide Max +2", true)]
        [MenuItem(Menu + "Rewind: Tide Max -2", true)]
        [MenuItem(Menu + "Dialogue: Force End", true)]
        [MenuItem(Menu + "Checkpoint: Reach Next", true)]
        [MenuItem(Menu + "Log: Checkpoints", true)]
        [MenuItem(Menu + "Prologue: Go To Inn (after S00-02)", true)]
        [MenuItem(Menu + "Prologue: Start Night Stealth (S00-04)", true)]
        [MenuItem(Menu + "Prologue: Festival (S00-05)", true)]
        [MenuItem(Menu + "Prologue: Log Stealth", true)]
        [MenuItem(Menu + "Log: State", true)]
        private static bool PlayModeOnly() => Application.isPlaying && TideEchoGame.Instance != null;
    }
}
#endif
