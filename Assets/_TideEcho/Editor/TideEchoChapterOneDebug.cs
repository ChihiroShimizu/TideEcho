using UnityEditor;
using UnityEngine;

namespace TideEcho.EditorTools
{
    /// <summary>第一章测试用：传送到各区域、发测试道具。只在 Play 模式可用。</summary>
    public static class TideEchoChapterOneDebug
    {
        private const string Menu = "Tide Echo/Debug Ch1/";

        private static void Go(string area, string spawn)
        {
            if (AreaManager.Instance == null) return;
            AreaManager.Instance.Travel(area, spawn);
        }

        [MenuItem(Menu + "Go: Shop Door")] private static void Shop() => Go("shop", "door");
        [MenuItem(Menu + "Go: Shop Alley (clinic side)")] private static void Alley() => Go("shop", "alley_top");
        [MenuItem(Menu + "Go: Darkroom")] private static void Dark() => Go("darkroom", "door");
        [MenuItem(Menu + "Go: Clinic")] private static void Clinic() => Go("clinic", "door");
        [MenuItem(Menu + "Go: Inn Exterior")] private static void InnExt() => Go("inn_exterior", "road");
        [MenuItem(Menu + "Go: West Breakwater")] private static void West() => Go("west_night", "entrance");
        [MenuItem(Menu + "Go: Reef Cave")] private static void Cave() => Go("reef_cave", "entrance");

        [MenuItem(Menu + "Give: Night Kit (light, crowbar, route photos, film, notice)")]
        private static void Kit()
        {
            var inv = TideEchoGame.Instance?.Inventory;
            if (inv == null) return;
            foreach (var id in new[] { "flashlight", "old_camera", "crowbar", "drying_photos", "film_1996", "patrol_notice", "anchor_shell" })
                inv.AddItem(id);
        }

        [MenuItem(Menu + "Go: Cave Mouth (west passed, night kit)")]
        private static void CaveMouth()
        {
            Kit();
            var s = TideEchoGame.Instance?.State;
            if (s == null) return;
            foreach (var f in new[] { "s01_into_darkroom", "seen_S01_02", "night_go", "west_pass" }) s.SetFlag(f, true);
            GameEvents.RaiseAll();
            Go("west_night", "cave_mouth");
        }

        [MenuItem(Menu + "Weather: Auto (schedule)")] private static void WAuto() => SetWeather("auto");
        [MenuItem(Menu + "Weather: Clear")] private static void WClear() => SetWeather("clear");
        [MenuItem(Menu + "Weather: Rain")] private static void WRain() => SetWeather("rain");
        [MenuItem(Menu + "Weather: Fog")] private static void WFog() => SetWeather("fog");
        private static void SetWeather(string w) { Weather.SetOverride(w); GameEvents.RaiseAll(); }

        [MenuItem(Menu + "Time: Noon (12:00)")]
        private static void Noon()
        {
            TideEchoGame.Instance?.TimeLoop?.SetTime(12, 12 * 60);
            GameEvents.RaiseAll();
        }

        [MenuItem(Menu + "Go: Reef Cave With Ruri (loop 1, 22:40)")]
        private static void CaveWithRuri()
        {
            var game = TideEchoGame.Instance;
            if (game == null) return;
            if (game.State.loopIndex < 1) game.State.SetInt(StoryKeys.LoopIndex, 1);
            game.State.SetFlag("ruri_inside", true);
            game.State.SetFlag("in_cave", true);
            game.TimeLoop?.SetTime(12, 22 * 60 + 40);
            GameEvents.RaiseAll();
            Go("reef_cave", "entrance");
        }

        [MenuItem(Menu + "Log: Collision")]
        private static void LogCollision()
        {
            var sb = new System.Text.StringBuilder("[Tide Echo][Collision]\n");
            foreach (var c in Object.FindObjectsOfType<UnityEngine.CompositeCollider2D>(true))
                sb.AppendLine(c.transform.parent.parent.name + "  paths=" + c.pathCount + " points=" + c.pointCount + " enabled=" + c.enabled + " active=" + c.gameObject.activeInHierarchy + " shapes=" + c.shapeCount);
            foreach (var t in Object.FindObjectsOfType<UnityEngine.Tilemaps.TilemapCollider2D>(true))
            {
                var tm = t.GetComponent<UnityEngine.Tilemaps.Tilemap>();
                tm.CompressBounds();
                var b = tm.cellBounds;
                int used = tm.GetUsedTilesCount();
                string ct = "";
                foreach (var pos in b.allPositionsWithin) { if (tm.HasTile(pos)) { ct = tm.GetColliderType(pos) + " tile=" + tm.GetTile(pos)?.name; break; } }
                sb.AppendLine(t.transform.parent.parent.name + "  tilemapShapes=" + t.shapeCount + " usedByComposite=" + t.usedByComposite + " enabled=" + t.enabled + " usedTiles=" + used + " bounds=" + b + " collider=" + ct + " grid=" + tm.layoutGrid?.cellSize);
            }
            var p = PlayerController2D.Instance;
            if (p != null)
            {
                var col = p.GetComponent<Collider2D>();
                var rb = p.GetComponent<Rigidbody2D>();
                sb.AppendLine("player pos=" + p.transform.position + " collider=" + (col != null ? col.GetType().Name + " enabled=" + col.enabled + " trigger=" + col.isTrigger : "none") + " rb=" + (rb != null ? rb.bodyType + " simulated=" + rb.simulated : "none") + " layer=" + p.gameObject.layer);
                var hits = Physics2D.OverlapPointAll(p.transform.position + new Vector3(0f, -0.34f, 0f));
                foreach (var h in hits) sb.AppendLine("  overlap " + h.name + " (" + h.GetType().Name + ")");
            }
            Debug.Log(sb.ToString());
        }

        [MenuItem(Menu + "Fix: Regenerate Collision")]
        private static void Regen()
        {
            foreach (var b in Object.FindObjectsOfType<WorldBlocker>(true)) b.RebuildGeometry();
            LogCollision();
        }

        [MenuItem(Menu + "State: Loop 1 (chapter one)")]
        private static void LoopOne()
        {
            var s = TideEchoGame.Instance?.State;
            if (s == null) return;
            if (s.loopIndex < 1) s.SetInt(StoryKeys.LoopIndex, 1);
            GameEvents.RaiseAll();
        }

        [MenuItem(Menu + "State: Darkroom Done (seen S01-02, into darkroom)")]
        private static void DarkDone()
        {
            var s = TideEchoGame.Instance?.State;
            if (s == null) return;
            s.SetFlag("s01_into_darkroom", true);
            s.SetFlag("seen_S01_02", true);
            GameEvents.RaiseAll();
        }

        [MenuItem(Menu + "Autoplay: Chapter One · first-time, main path (x6)")] private static void AutoMain() => ChapterOneAutoplay.Run(6f, 1);
        [MenuItem(Menu + "Autoplay: Chapter One · first-time, sees everything (x6)")] private static void AutoAll() => ChapterOneAutoplay.Run(6f, 2);
        [MenuItem(Menu + "Autoplay: Chapter One · fast player (x6)")] private static void AutoFast() => ChapterOneAutoplay.Run(6f, 0);

        [MenuItem(Menu + "Autoplay: Chapter One · first-time, main path (x6)", true)] [MenuItem(Menu + "Autoplay: Chapter One · first-time, sees everything (x6)", true)]
        [MenuItem(Menu + "Autoplay: Chapter One · fast player (x6)", true)]
        [MenuItem(Menu + "Go: Shop Door", true)] [MenuItem(Menu + "Go: Shop Alley (clinic side)", true)]
        [MenuItem(Menu + "Go: Darkroom", true)] [MenuItem(Menu + "Go: Clinic", true)] [MenuItem(Menu + "Go: Inn Exterior", true)]
        [MenuItem(Menu + "Go: West Breakwater", true)] [MenuItem(Menu + "Go: Reef Cave", true)]
        [MenuItem(Menu + "Give: Night Kit (light, crowbar, route photos, film, notice)", true)]
        [MenuItem(Menu + "State: Darkroom Done (seen S01-02, into darkroom)", true)]
        [MenuItem(Menu + "Go: Cave Mouth (west passed, night kit)", true)]
        [MenuItem(Menu + "State: Loop 1 (chapter one)", true)]
        [MenuItem(Menu + "Go: Reef Cave With Ruri (loop 1, 22:40)", true)]
        [MenuItem(Menu + "Weather: Auto (schedule)", true)] [MenuItem(Menu + "Weather: Clear", true)]
        [MenuItem(Menu + "Weather: Rain", true)] [MenuItem(Menu + "Weather: Fog", true)] [MenuItem(Menu + "Time: Noon (12:00)", true)]
        private static bool Playing() => Application.isPlaying;
    }
}
