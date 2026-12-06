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

        [MenuItem(Menu + "Log: State")]
        private static void LogState()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            var s = game.State;
            Debug.Log("[Tide Echo][Debug] loop=" + s.loopIndex + " time=" + s.currentTimeLabel + " loc=" + s.currentLocationLabel
                + " objective=" + (game.Objectives != null ? game.Objectives.CurrentId : "")
                + " flags=[" + string.Join(",", s.loop.flags) + "] items=[" + string.Join(",", game.Inventory.ItemIds) + "]"
                + " sprites=" + ProceduralSprites.Count);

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
            Debug.Log("[Tide Echo][Debug] points=" + total + " active=" + active + " iconSprite=" + withIcon + " iconVisible=" + iconShown);
        }

        [MenuItem(Menu + "Jump: Darkroom Done (note found)", true)]
        [MenuItem(Menu + "Start: Ruri Ready For Night", true)]
        [MenuItem(Menu + "Log: State", true)]
        private static bool PlayModeOnly() => Application.isPlaying && TideEchoGame.Instance != null;
    }
}
#endif
