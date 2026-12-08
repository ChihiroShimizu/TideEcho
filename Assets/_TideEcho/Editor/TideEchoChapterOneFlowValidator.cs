#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using CharacterAnim2D;
using DialogueStage;

namespace TideEcho.EditorTools
{
    using TideEcho;

    public static class TideEchoChapterOneFlowValidator
    {

        private static bool GrantsShell(DialogueEffect[] effects)
        {
            return effects != null && effects.Any(e => e != null && e.op == "item" && e.key == "anchor_shell");
        }

        private const string Root = "Assets/_TideEcho";
        private const string ScenePath = Root + "/Scenes/Demo_TideEcho.unity";
        private const string DialoguePath = Root + "/Data/demo_dialogue.json";
        private const string InteractionSpawnDatabasePath = Root + "/Resources/Interaction/ChapterOneInteractables.asset";
        private const string NpcSpawnDatabasePath = Root + "/Resources/NPC/ChapterOneNpcs.asset";
        private static readonly HashSet<string> CriticalCinematicNodes = new HashSet<string>
        {
            "S00_00_PROLOGUE",
            "S00_01_DOCK_ARRIVAL",
            "S00_02_PHOTO_SHOP",
            "S00_03_WATARU_PHOTO",
            "S00_04_DARKROOM_NEGATIVE",
            "S00_05_DARKROOM_NOTE",
            "RENJI_KEY_WARNING",
            "WATARU_ECHO",
            "S00_BELL",
            "S01_00_LOOP_START",
            "REWIND_TEST"
        };

        [MenuItem("Tide Echo/Validate Chapter One Flow")]
        public static void ValidateChapterOneFlow()
        {
            int errors = RunValidation();
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(errors == 0 ? 0 : 1);
            }
        }

        public static int RunValidation()
        {
            var errors = new List<string>();

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ValidateDialogueGraph(errors);
            ValidateSceneReferences(errors);
            ValidateExpandedMap(errors);
            ValidateInventoryUi(errors);
            ValidateInventoryGridPopulation(errors);
            ValidateCompositeCharacterOffsets(errors);
            ValidateInteractableReachability(errors);
            ValidateStructure(errors);

            if (errors.Count == 0)
            {
                Debug.Log("[Tide Echo][FlowValidation] Chapter one flow validation passed.");
            }
            else
            {
                foreach (string error in errors) Debug.LogError("[Tide Echo][FlowValidation] " + error);
            }

            return errors.Count;
        }

        private static void ValidateDialogueGraph(List<string> errors)
        {
            var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DialoguePath);
            if (textAsset == null)
            {
                errors.Add("Missing dialogue database: " + DialoguePath);
                return;
            }

            var database = JsonUtility.FromJson<DialogueDatabase>(textAsset.text);
            if (database?.nodes == null || database.nodes.Length == 0)
            {
                errors.Add("Dialogue database has no nodes.");
                return;
            }

            var ids = new HashSet<string>();
            foreach (var node in database.nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.id))
                {
                    errors.Add("Dialogue database contains an empty node id.");
                    continue;
                }

                if (!ids.Add(node.id)) errors.Add("Duplicate dialogue node id: " + node.id);
                if (node.lines == null || node.lines.Length == 0) errors.Add("Node has no lines: " + node.id);
                if (node.useCinematic && !CriticalCinematicNodes.Contains(node.id))
                    errors.Add("Only critical story nodes should use cinematic mode: " + node.id);
                if (node.cinematicBeats != null && node.lines != null && node.cinematicBeats.Length > node.lines.Length)
                    errors.Add("Node has more cinematic beats than dialogue lines: " + node.id);
            }

            foreach (string criticalNode in CriticalCinematicNodes)
            {
                var node = database.nodes.FirstOrDefault(n => n != null && n.id == criticalNode);
                if (node == null)
                {
                    errors.Add("Missing critical cinematic dialogue node: " + criticalNode);
                }
                else if (!node.useCinematic)
                {
                    errors.Add("Critical story node must use cinematic mode: " + criticalNode);
                }
            }

            var prologue = database.nodes.FirstOrDefault(n => n != null && n.id == "S00_00_PROLOGUE");
            bool prologueGrantsShell = prologue?.cinematicBeats != null
                && prologue.cinematicBeats.Any(beat => beat != null && GrantsShell(beat.effects));
            if (prologueGrantsShell)
                errors.Add("Opening prologue should show the shell but must not auto-grant anchor_shell.");

            if (!InventorySystem.CarriedItemIds.Contains("anchor_shell"))
                errors.Add("anchor_shell is Sumito's own keepsake and must be carried from the start of every loop.");
            if (database.nodes.Any(n => n != null && (GrantsShell(n.effects) || (n.choices != null && n.choices.Any(c => c != null && GrantsShell(c.effects))))))
                errors.Add("No dialogue node may grant anchor_shell: it is never picked up on the map.");

            foreach (var node in database.nodes)
            {
                if (node?.branches != null)
                {
                    foreach (var branch in node.branches)
                    {
                        if (branch != null && !string.IsNullOrEmpty(branch.nextNode) && branch.nextNode != "END" && !ids.Contains(branch.nextNode))
                            errors.Add("Branch in node " + node.id + " points to missing node: " + branch.nextNode);
                    }
                }

                if (node?.choices == null) continue;
                foreach (var choice in node.choices)
                {
                    if (choice == null) continue;
                    if (string.IsNullOrEmpty(choice.text)) errors.Add("Empty choice text in node: " + node.id);
                    if (!string.IsNullOrEmpty(choice.nextNode) && choice.nextNode != "END" && !ids.Contains(choice.nextNode))
                    {
                        errors.Add("Choice in node " + node.id + " points to missing node: " + choice.nextNode);
                    }
                }
            }
        }

        private static void ValidateSceneReferences(List<string> errors)
        {
            var game = Object.FindObjectOfType<TideEchoGame>();
            if (game == null) errors.Add("Missing TideEchoGame.");

            var dialogue = Object.FindObjectOfType<DialogueManager>();
            if (dialogue == null)
            {
                errors.Add("Missing DialogueManager.");
            }
            else
            {
                if (dialogue.dialogueJson == null) errors.Add("DialogueManager.dialogueJson is not assigned.");
                if (dialogue.view == null) errors.Add("DialogueManager.view is not assigned.");
                if (dialogue.cinematicDirector == null) errors.Add("DialogueManager.cinematicDirector is not assigned.");
            }

            var director = Object.FindObjectOfType<ReusableCinematicDirector>();
            if (director == null)
            {
                errors.Add("Missing ReusableCinematicDirector.");
            }
            else
            {
                if (director.dialogueView == null) errors.Add("CinematicDirector.dialogueView is not assigned.");
                if (director.topMask == null || director.bottomMask == null) errors.Add("Cinematic masks are not assigned.");
                if (director.subtitleRoot == null) errors.Add("Cinematic subtitle fallback is not assigned.");
            }

            var player = Object.FindObjectOfType<PlayerController2D>();
            if (player == null)
            {
                errors.Add("Missing PlayerController2D.");
            }
            else if ((player.interactableMask.value & (1 << player.gameObject.layer)) == 0)
            {
                errors.Add("Player interactableMask does not include the Default/player interaction layer.");
            }

            var spawnDatabase = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(InteractionSpawnDatabasePath);
            if (spawnDatabase == null)
            {
                errors.Add("Missing interaction spawn database: " + InteractionSpawnDatabasePath);
            }
            else
            {
                if (spawnDatabase.pointPrefab == null) errors.Add("Interaction spawn database has no pointPrefab.");
                if (spawnDatabase.points == null || spawnDatabase.points.Length < 12)
                    errors.Add("Interaction spawn database should contain at least 12 points.");
            }
        }

        private static void ValidateExpandedMap(List<string> errors)
        {
            // 手绘地图区域结构：每个 MapArea 都要有由行走遮罩生成的 Collision_Blocked 碰撞 Tilemap 和至少一个出生点。
            var areas = Object.FindObjectsOfType<MapArea>();
            if (areas.Length == 0)
                errors.Add("No MapArea found. Run Tide Echo/Map/Build Areas From Painted Maps.");
            foreach (var area in areas)
            {
                if (area == null) continue;
                var blocked = area.GetComponentsInChildren<Tilemap>(true).FirstOrDefault(t => t.name == "Collision_Blocked");
                if (blocked == null || blocked.GetComponent<TilemapCollider2D>() == null)
                    errors.Add("MapArea " + area.areaId + " has no Collision_Blocked tilemap collider.");
                else if (blocked.GetComponent<WorldBlocker>() == null)
                    errors.Add("MapArea " + area.areaId + " collision is missing WorldBlocker.");
                if (area.GetComponentsInChildren<AreaSpawnPoint>(true).Length == 0)
                    errors.Add("MapArea " + area.areaId + " has no AreaSpawnPoint.");
            }

            var camera = Camera.main;
            var follow = camera != null ? camera.GetComponent<CameraFollow2D>() : null;
            if (follow == null)
            {
                errors.Add("Main Camera is missing CameraFollow2D.");
            }
            else
            {
                if (follow.target == null) errors.Add("CameraFollow2D.target is not assigned.");
                // 相机边界由 AreaManager 按当前区域设置，这里不再检查固定大小。
            }

            var spawnDatabase = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(InteractionSpawnDatabasePath);
            int configuredInteractables = spawnDatabase?.points != null ? spawnDatabase.points.Length : 0;
            var npcSpawnDatabase = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcSpawnDatabasePath);
            int configuredNpcs = npcSpawnDatabase?.npcs != null ? npcSpawnDatabase.npcs.Length : 0;
            var npcInteractables = Object.FindObjectsOfType<InvestigationPoint>()
                .Count(p => p != null && !p.gameObject.name.StartsWith("Interactable_"));
            if (configuredInteractables + configuredNpcs + npcInteractables < 12)
                errors.Add("Expanded chapter one should have at least 12 configured interactable/NPC investigation points, found " + (configuredInteractables + configuredNpcs + npcInteractables) + ".");

            if (npcSpawnDatabase == null)
            {
                errors.Add("Missing NPC spawn database: " + NpcSpawnDatabasePath);
            }
            else if (configuredNpcs < 5)
            {
                errors.Add("NPC spawn database should contain at least 5 NPCs, found " + configuredNpcs + ".");
            }
            else
            {
                foreach (var npc in npcSpawnDatabase.npcs)
                {
                    if (npc == null) continue;
                    if (npc.prefab == null) errors.Add("NPC spawn definition has no prefab: " + npc.displayName);
                    if (npc.scale == Vector3.zero) errors.Add("NPC spawn definition has zero scale: " + npc.displayName);
                }
            }
        }

        private static void ValidateCompositeCharacterOffsets(List<string> errors)
        {
            var animators = Object.FindObjectsOfType<CompositeCharacterAnimator>();
            if (animators.Length == 0)
            {
                errors.Add("No CompositeCharacterAnimator instances found.");
                return;
            }

            foreach (var animator in animators)
            {
                if (animator == null) continue;
                if (animator.mainRenderer == null && animator.lowerRenderer == null)
                    errors.Add(animator.name + " has no single-frame SpriteRenderer assigned.");

                if (animator.upperRenderer != null && animator.upperRenderer.enabled)
                    errors.Add(animator.name + " still has an enabled upperRenderer; single-frame animation should not composite upper/lower sprites.");
            }
        }

        private static void ValidateInventoryUi(List<string> errors)
        {
            var controller = Object.FindObjectOfType<InventoryPanelController>();
            if (controller == null)
            {
                errors.Add("Missing InventoryPanelController.");
                return;
            }

            if (!controller.isActiveAndEnabled)
                errors.Add("InventoryPanelController must be active so Tab/I can open inventory when it is empty.");
            if (controller.root == null)
                errors.Add("InventoryPanelController.root is not assigned.");
            else if (controller.root == controller.gameObject)
                errors.Add("InventoryPanelController should not live on the inactive inventory root panel.");
        }

        private static void ValidateInventoryGridPopulation(List<string> errors)
        {
            var game = Object.FindObjectOfType<TideEchoGame>();
            var inventory = Object.FindObjectOfType<InventorySystem>();
            var controller = Object.FindObjectOfType<InventoryPanelController>();
            if (game == null || inventory == null || controller == null) return;

            // 校验会往场景里的背包塞测试道具并生成格子，结束后必须还原，
            // 否则这些道具和格子会留在编辑器里的场景中，进入 Play 或保存场景后被带进游戏。
            var savedItems = inventory.Snapshot();
            inventory.LoadDefinitions();
            inventory.AddItem("anchor_shell");
            inventory.AddItem("old_camera");
            inventory.AddItem("dock_timetable");
            try
            {
                controller.Open();
                if (controller.listRoot == null)
                {
                    errors.Add("InventoryPanelController.listRoot is not assigned after opening.");
                    return;
                }

                int visibleCells = controller.listRoot.Cast<Transform>()
                    .Count(child => child != null && child.gameObject.activeSelf && child.name.StartsWith("InventoryRow_"));
                if (visibleCells <= 0)
                    errors.Add("InventoryPanelController did not populate visible inventory icon cells after collecting items.");
            }
            finally
            {
                controller.Close();
                controller.DestroyGeneratedRows();
                inventory.Restore(savedItems);
            }
        }

        /// <summary>结构约束：视觉层在 prefab 里、NPC 日程 key 唯一、目标数据可读、HUD 有目标文本。</summary>
        private static void ValidateStructure(List<string> errors)
        {
            var pointDb = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(InteractionSpawnDatabasePath);
            if (pointDb != null && pointDb.pointPrefab != null && pointDb.pointPrefab.transform.Find(InvestigationPoint.VisualRootName) == null)
                errors.Add("InvestigationPoint prefab has no InteractionVisual. Run Tide Echo/Setup/Apply Structure Upgrade.");

            var npcDb = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcSpawnDatabasePath);
            if (npcDb?.npcs != null)
            {
                var keys = new HashSet<string>();
                foreach (var npc in npcDb.npcs)
                {
                    if (npc == null) continue;
                    if (!keys.Add(npc.Key)) errors.Add("Duplicate NPC spawn key (set spawnId): " + npc.Key);
                    if (npc.prefab != null && npc.prefab.transform.Find(InvestigationPoint.VisualRootName) == null)
                        errors.Add("NPC prefab has no InteractionVisual: " + npc.prefab.name);
                }
            }

            var objectives = Resources.Load<TextAsset>(ObjectiveSystem.DefaultResourcePath);
            var objectiveDb = objectives != null ? JsonUtility.FromJson<ObjectiveDatabase>(objectives.text) : null;
            if (objectiveDb?.objectives == null || objectiveDb.objectives.Length == 0)
                errors.Add("Missing or empty Resources/" + ObjectiveSystem.DefaultResourcePath + ".json");
            else if (objectiveDb.objectives[objectiveDb.objectives.Length - 1].conditions?.Length > 0)
                errors.Add("Last objective should have no conditions (fallback objective).");

            var player = Object.FindObjectOfType<PlayerController2D>(true);
            var toolUse = player != null ? player.GetComponent<ToolUseSystem>() : null;
            if (toolUse == null || toolUse.flashlightCone == null || toolUse.flashlightCone.GetComponent<SpriteMask>() == null)
                errors.Add("Player is missing ToolUseSystem / FlashlightCone(SpriteMask). Run Tide Echo/Setup/Apply Structure Upgrade.");
            if (Shader.Find("Lumen2D/Composite") == null) errors.Add("Missing Lumen2D shaders (Assets/Lumen2D/Runtime/Resources/Lumen2D).");
            var vfx = Object.FindObjectOfType<VfxPool>(true);
            if (vfx == null || vfx.template == null || vfx.flashBurst == null) errors.Add("Missing VfxPool or its template / sprites.");
            var rewind = Object.FindObjectOfType<RewindTransitionView>(true);
            if (rewind == null || rewind.root == null || rewind.clock == null || rewind.timeText == null) errors.Add("Missing RewindTransitionView UI.");
            if (Object.FindObjectOfType<ScreenFlash>(true) == null) errors.Add("Missing ScreenFlash UI.");

            var hud = Object.FindObjectOfType<HUDController>(true);
            if (hud != null && hud.objectiveText == null)
                errors.Add("HUDController.objectiveText is not assigned. Run Tide Echo/Setup/Apply Structure Upgrade.");
        }

        private static void ValidateInteractableReachability(List<string> errors)
        {
            var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DialoguePath);
            var database = textAsset != null ? JsonUtility.FromJson<DialogueDatabase>(textAsset.text) : null;
            var ids = new HashSet<string>((database?.nodes ?? new DialogueNode[0]).Where(n => n != null).Select(n => n.id));

            var player = Object.FindObjectOfType<PlayerController2D>();
            var spawnDatabase = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(InteractionSpawnDatabasePath);
            var configuredInteractables = spawnDatabase?.points;
            var npcSpawnDatabase = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcSpawnDatabasePath);
            var configuredNpcs = npcSpawnDatabase?.npcs;
            var sceneInteractables = Object.FindObjectsOfType<InvestigationPoint>();
            if (player == null) return;
            if ((configuredInteractables == null || configuredInteractables.Length == 0) && (configuredNpcs == null || configuredNpcs.Length == 0) && sceneInteractables.Length == 0) return;

            var solidColliders = Object.FindObjectsOfType<Collider2D>()
                .Where(c => c != null && c.enabled && !c.isTrigger && c.GetComponent<PlayerController2D>() == null)
                .ToArray();

            if (configuredInteractables != null)
            {
                foreach (var point in configuredInteractables)
                {
                    if (point == null) continue;
                    ValidateInteractablePoint(errors, ids, player.transform.position, solidColliders, point.displayName, point.dialogueNodeId, point.position);
                }
            }

            if (configuredNpcs != null)
            {
                foreach (var npc in configuredNpcs)
                {
                    if (npc == null) continue;
                    ValidateInteractablePoint(errors, ids, player.transform.position, solidColliders, "NPC_" + npc.displayName, npc.dialogueNodeId, npc.position);
                }
            }

            foreach (var point in sceneInteractables)
            {
                if (point == null || point.gameObject.name.StartsWith("Interactable_")) continue;
                ValidateInteractablePoint(errors, ids, player.transform.position, solidColliders, point.name, point.dialogueNodeId, point.transform.position);
            }
        }

        private static void ValidateInteractablePoint(
            List<string> errors,
            HashSet<string> dialogueIds,
            Vector2 playerPosition,
            Collider2D[] solidColliders,
            string pointName,
            string dialogueNodeId,
            Vector2 pointPosition)
        {
            if (!string.IsNullOrEmpty(dialogueNodeId) && !dialogueIds.Contains(dialogueNodeId))
                errors.Add(pointName + " points to missing dialogue node: " + dialogueNodeId);

            if (IsBlocked(playerPosition, solidColliders))
                errors.Add("Player spawn is inside a solid collider.");

            if (IsBlocked(pointPosition, solidColliders))
                errors.Add(pointName + " is inside a solid collider.");

            // 地图按区域（MapArea）拆分，区域之间靠 AreaExit 传送。
            // 和玩家不在同一区域的点，从它所在区域的出生点（各入口）出发检查可达性。
            var starts = new List<Vector2>();
            var areas = Object.FindObjectsOfType<MapArea>();
            var pointArea = areas.FirstOrDefault(a => a != null && a.Contains(pointPosition));
            var playerArea = areas.FirstOrDefault(a => a != null && a.Contains(playerPosition));
            if (areas.Length > 0 && pointArea == null)
            {
                errors.Add(pointName + " is outside every MapArea.");
                return;
            }
            if (pointArea != null && pointArea != playerArea)
            {
                foreach (var spawn in pointArea.GetComponentsInChildren<AreaSpawnPoint>(true))
                    if (spawn != null) starts.Add(spawn.transform.position);
                if (starts.Count == 0) errors.Add("MapArea " + pointArea.areaId + " has no AreaSpawnPoint.");
            }
            else
            {
                starts.Add(playerPosition);
            }

            if (starts.Count > 0 && !starts.Any(start => HasGridPath(start + new Vector2(0f, -0.34f), pointPosition, solidColliders)))
                errors.Add("No coarse walkable path to " + pointName + (pointArea != null ? " (area " + pointArea.areaId + ")" : "") + ".");
        }

        private static bool IsBlocked(Vector2 point, Collider2D[] solidColliders)
        {
            return solidColliders.Any(c => c.OverlapPoint(point));
        }

        private static bool HasGridPath(Vector2 start, Vector2 goal, Collider2D[] solidColliders)
        {
            const float cell = 0.25f;
            // 与玩家脚底碰撞一致：0.5 × 0.26 的盒子，BFS 的格子中心就是脚底中心。
            var feetHalf = new Vector2(0.25f, 0.13f);
            const int maxVisited = 400000;
            const int maxSearchDistanceCells = 400;

            Vector2Int ToCell(Vector2 p) => new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.y / cell));
            Vector2 ToWorld(Vector2Int p) => new Vector2(p.x * cell, p.y * cell);

            Vector2Int s = ToCell(start);
            Vector2Int g = ToCell(goal);
            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            Vector2Int[] dirs =
            {
                new Vector2Int(1, 0),
                new Vector2Int(-1, 0),
                new Vector2Int(0, 1),
                new Vector2Int(0, -1),
            };

            queue.Enqueue(s);
            visited.Add(s);

            while (queue.Count > 0 && visited.Count < maxVisited)
            {
                var current = queue.Dequeue();
                if (Vector2Int.Distance(current, g) <= Mathf.CeilToInt(1.1f / cell)) return true;

                foreach (var dir in dirs)
                {
                    var next = current + dir;
                    if (visited.Contains(next)) continue;
                    if (Vector2Int.Distance(next, s) > maxSearchDistanceCells) continue;
                    if (IsBoxBlocked(ToWorld(next), feetHalf, solidColliders)) continue;

                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }

            return false;
        }

        private static readonly Vector2[] BoxSamples =
        {
            new Vector2(0, 0), new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1),
            new Vector2(0, -1), new Vector2(0, 1), new Vector2(-1, 0), new Vector2(1, 0)
        };

        private static bool IsBoxBlocked(Vector2 center, Vector2 half, Collider2D[] solidColliders)
        {
            foreach (var s in BoxSamples)
            {
                var p = center + new Vector2(s.x * half.x, s.y * half.y);
                foreach (var collider in solidColliders)
                    if (collider.OverlapPoint(p)) return true;
            }
            return false;
        }

        private static bool IsCircleBlocked(Vector2 center, float radius, Collider2D[] solidColliders)
        {
            foreach (var collider in solidColliders)
            {
                if (collider.OverlapPoint(center)) return true;

                Vector2 closest = collider.ClosestPoint(center);
                if (closest == center) continue;

                if ((closest - center).sqrMagnitude < radius * radius) return true;
            }

            return false;
        }
    }
}
#endif
