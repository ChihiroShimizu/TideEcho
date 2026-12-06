#if UNITY_EDITOR
using System.Linq;
using TideEcho;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TideEcho.EditorTools
{
    public static class TideEchoInteractionSpawnMigration
    {
        private const string ScenePath = "Assets/_TideEcho/Scenes/Demo_TideEcho.unity";
        private const string DatabasePath = "Assets/_TideEcho/Resources/Interaction/ChapterOneInteractables.asset";
        private const string PrefabPath = "Assets/_TideEcho/Resources/Prefabs/Interaction/InvestigationPoint.prefab";

        [MenuItem("Tide Echo/Migrate Interactables To Spawn Config")]
        public static void MigrateInteractablesToSpawnConfig()
        {
            var prefab = EnsurePrefab();
            var database = EnsureDatabase(prefab);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RemoveSceneAuthoredInteractables();
            EnsureSceneManager(database, prefab);
            EditorSceneManager.SaveOpenScenes();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Tide Echo][InteractionSpawn] Migrated interactables to prefab spawn config.");

            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        private static GameObject EnsurePrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;

            var go = new GameObject("InvestigationPoint");
            go.SetActive(false);

            var collider = go.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = 0.6f;

            var point = go.AddComponent<InvestigationPoint>();
            point.displayName = "调查点";
            point.dialogueNodeId = "";
            point.evidenceId = "";
            point.iconSprite = null;
            point.visualRoot = null;
            point.hintVfx = null;
            point.hideHintAfterInteract = true;
            point.showIcon = true;
            point.iconScale = 0.22f;
            point.hintLocalOffset = new Vector3(0f, 0.42f, 0f);

            prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static InteractionSpawnDatabase EnsureDatabase(GameObject prefab)
        {
            var database = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<InteractionSpawnDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
            }

            database.pointPrefab = prefab;
            if (database.points == null) database.points = new InteractionSpawnDefinition[0];
            EditorUtility.SetDirty(database);
            return database;
        }

        private static void RemoveSceneAuthoredInteractables()
        {
            var interactables = Object.FindObjectsOfType<InvestigationPoint>(true)
                .Where(p => p != null && p.gameObject.name.StartsWith("Interactable_"))
                .ToArray();

            foreach (var point in interactables)
            {
                Object.DestroyImmediate(point.gameObject);
            }
        }

        private static void EnsureSceneManager(InteractionSpawnDatabase database, GameObject prefab)
        {
            var manager = Object.FindObjectOfType<InteractionSpawnManager>();
            if (manager == null)
            {
                var go = new GameObject("InteractionSpawnManager");
                manager = go.AddComponent<InteractionSpawnManager>();
            }

            manager.database = database;
            manager.pointPrefab = prefab;
            manager.spawnOnStart = true;
            manager.removeSceneAuthoredInteractables = true;
            EditorUtility.SetDirty(manager);
        }
    }
}
#endif
