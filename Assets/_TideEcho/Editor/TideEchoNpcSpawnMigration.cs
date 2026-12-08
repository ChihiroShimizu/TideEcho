#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using CharacterAnim2D;
using DialogueStage;

namespace TideEcho.EditorTools
{
    using TideEcho;

    public static class TideEchoNpcSpawnMigration
    {
        private const string Root = "Assets/_TideEcho";
        private const string ScenePath = Root + "/Scenes/Demo_TideEcho.unity";
        private const string DatabasePath = Root + "/Resources/NPC/ChapterOneNpcs.asset";
        private const string PrefabRoot = Root + "/Resources/Prefabs/NPC";

        [MenuItem("Tide Echo/Migrate NPCs To Prefab Spawns")]
        public static void MigrateNpcsToPrefabSpawns()
        {
            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            Directory.CreateDirectory(PrefabRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath));

            var definitions = CreateDefinitions();
            foreach (var definition in definitions)
            {
                definition.prefab = CreateOrUpdateNpcPrefab(definition);
            }

            var database = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<NpcSpawnDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }

            database.npcs = definitions;
            EditorUtility.SetDirty(database);

            RemoveSceneNpcs();
            CreateOrUpdateManager(database);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Tide Echo][NpcSpawnMigration] NPC prefab spawn database generated at " + DatabasePath);
        }

        private static NpcSpawnDefinition[] CreateDefinitions()
        {
            return new[]
            {
                Def("七濑璃", "ruri_nanase", 6.6f, 2.8f, "NPC_RURI"),
                Def("久我莲司", "renji_kuga", 18.4f, 13.3f, "NPC_RENJI"),
                Def("白石凪", "nagi_shiraishi", -15.2f, 2.0f, "NPC_NAGI"),
                Def("御堂真砂", "masago_mido", 10.7f, 11.2f, "NPC_MASAGO"),
                Def("七濑航的回声", "wataru_nanase", -22.4f, -1.2f, "NPC_WATARU")
            };
        }

        private static NpcSpawnDefinition Def(string displayName, string characterId, float x, float y, string dialogueNodeId)
        {
            return new NpcSpawnDefinition
            {
                displayName = displayName,
                characterId = characterId,
                position = new Vector3(x, y, 0f),
                dialogueNodeId = dialogueNodeId,
                scale = Vector3.one,
                colliderRadius = 0.75f,
                hintOffsetY = 1.05f
            };
        }

        private static GameObject CreateOrUpdateNpcPrefab(NpcSpawnDefinition definition)
        {
            string path = PrefabRoot + "/" + definition.characterId + ".prefab";
            var root = new GameObject("NPC_" + definition.displayName);
            root.transform.localScale = Vector3.one;

            var sprite = new GameObject("Sprite");
            sprite.transform.SetParent(root.transform, false);
            var spriteRenderer = sprite.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = 18;

            var animator = root.AddComponent<CompositeCharacterAnimator>();
            animator.mainRenderer = spriteRenderer;
            animator.lowerRenderer = spriteRenderer;
            BuildCharacterFrameSets(animator, definition.characterId);

            var actor = root.AddComponent<ReusableCinematicActor>();
            actor.actorId = definition.characterId;

            var bridge = root.AddComponent<TideEchoCinematicActorBridge>();
            bridge.animator = animator;

            var collider = root.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = definition.colliderRadius;

            var point = root.AddComponent<InvestigationPoint>();
            point.displayName = definition.displayName;
            point.dialogueNodeId = definition.dialogueNodeId;
            point.evidenceId = "";
            point.notebookEntry = "与 " + definition.displayName + " 对话。";
            point.showIcon = false;
            point.hideHintAfterInteract = false;
            point.hintLocalOffset = new Vector3(0f, definition.hintOffsetY, 0f);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildCharacterFrameSets(CompositeCharacterAnimator animator, string characterId)
        {
            animator.actionSets = BuildFrameSets(Root + "/Art/CharacterFullBody/" + characterId);
            animator.lowerActionSets = animator.actionSets;
            animator.upperActionSets = BuildFrameSets(Root + "/Art/Characters/" + characterId + "/upper");
            animator.defaultAction = PickDefaultAction(animator.actionSets, "idle", "float_idle", "neutral");
        }

        private static ActionSpriteSet[] BuildFrameSets(string layerPath)
        {
            var result = new List<ActionSpriteSet>();
            if (!AssetDatabase.IsValidFolder(layerPath)) return result.ToArray();

            foreach (string actionDir in Directory.GetDirectories(layerPath))
            {
                string action = Path.GetFileName(actionDir).ToLowerInvariant();
                var directions = new List<DirectionalSpriteFrames>();

                foreach (string directionDir in Directory.GetDirectories(actionDir))
                {
                    string directionName = Path.GetFileName(directionDir).ToLowerInvariant();
                    if (!TryParseDirection(directionName, out var direction)) continue;

                    var frames = Directory.GetFiles(directionDir, "*.png")
                        .OrderBy(p => p)
                        .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(ToAssetPath(p)))
                        .Where(s => s != null)
                        .ToArray();

                    if (frames.Length > 0)
                    {
                        directions.Add(new DirectionalSpriteFrames { direction = direction, frames = frames });
                    }
                }

                if (directions.Count > 0)
                {
                    result.Add(new ActionSpriteSet { action = action, directions = directions.ToArray() });
                }
            }

            return result.ToArray();
        }

        private static string PickDefaultAction(ActionSpriteSet[] sets, params string[] preferred)
        {
            if (sets == null || sets.Length == 0) return "idle";
            foreach (string action in preferred)
            {
                var match = sets.FirstOrDefault(s => s != null && string.Equals(s.action, action, System.StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.action;
            }

            return sets[0] != null ? sets[0].action : "idle";
        }

        private static bool TryParseDirection(string name, out Direction4 direction)
        {
            direction = Direction4.Down;
            if (name.Contains("down")) { direction = Direction4.Down; return true; }
            if (name.Contains("left")) { direction = Direction4.Left; return true; }
            if (name.Contains("right")) { direction = Direction4.Right; return true; }
            if (name.Contains("up")) { direction = Direction4.Up; return true; }
            return false;
        }

        private static string ToAssetPath(string absoluteOrRelative)
        {
            string path = absoluteOrRelative.Replace("\\", "/");
            int index = path.IndexOf("Assets/");
            return index >= 0 ? path.Substring(index) : path;
        }

        private static void RemoveSceneNpcs()
        {
            foreach (var go in Object.FindObjectsOfType<GameObject>())
            {
                if (go != null && go.name.StartsWith("NPC_"))
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        private static void CreateOrUpdateManager(NpcSpawnDatabase database)
        {
            var existing = GameObject.Find("NpcSpawnManager");
            if (existing != null) Object.DestroyImmediate(existing);

            var go = new GameObject("NpcSpawnManager");
            var manager = go.AddComponent<NpcSpawnManager>();
            manager.database = database;
            manager.spawnOnStart = true;
            manager.removeSceneAuthoredNpcs = true;
        }
    }
}
#endif
