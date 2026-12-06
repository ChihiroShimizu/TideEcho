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

        [MenuItem(Menu + "Rewind: Breakpoint Catches Up")]
        private static void Caught()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            // 把断点推到“现在”之后，下一次回溯必然被追上。
            game.State.SetInt(StoryKeys.Breakpoint, game.State.NowAbsolute);
            game.TimeLoop?.TriggerRewind("调试：断点追上", RewindCause.Bell);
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
                + " sprites=" + ProceduralSprites.Count + " breakpoint=" + s.BreakpointLabel);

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
        [MenuItem(Menu + "Log: State", true)]
        [MenuItem(Menu + "Give: All Tools", true)]
        [MenuItem(Menu + "Time: Night (22:30)", true)]
        [MenuItem(Menu + "Rewind: Bell Now", true)]
        [MenuItem(Menu + "Rewind: Breakpoint Catches Up", true)]
        private static bool PlayModeOnly() => Application.isPlaying && TideEchoGame.Instance != null;
    }
}
#endif
