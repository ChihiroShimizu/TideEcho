using UnityEngine;

namespace TideEcho
{
    public class NpcSpawnManager : MonoBehaviour
    {
        private const string DefaultDatabaseResourcePath = "NPC/ChapterOneNpcs";
        private const string RuntimeRootName = "RuntimeNpcs";

        public NpcSpawnDatabase database;
        public bool spawnOnStart = true;
        public bool removeSceneAuthoredNpcs = true;

        private bool _spawned;

        private void Start()
        {
            if (spawnOnStart) SpawnAll();
        }

        public static NpcSpawnManager EnsureExists()
        {
            var manager = FindObjectOfType<NpcSpawnManager>();
            if (manager == null)
            {
                var go = new GameObject("NpcSpawnManager");
                manager = go.AddComponent<NpcSpawnManager>();
            }

            manager.SpawnAll();
            return manager;
        }

        public void SpawnAll()
        {
            if (_spawned) return;

            if (database == null) database = Resources.Load<NpcSpawnDatabase>(DefaultDatabaseResourcePath);

            if (removeSceneAuthoredNpcs) RemoveSceneAuthoredNpcs();
            ClearRuntimeRoot();

            Transform root = new GameObject(RuntimeRootName).transform;
            root.SetParent(transform, false);

            var definitions = database != null && database.npcs != null ? database.npcs : CreateFallbackDefinitions();
            foreach (var definition in definitions)
            {
                if (definition == null) continue;
                SpawnNpc(definition, root);
            }

            _spawned = true;
        }

        private static void SpawnNpc(NpcSpawnDefinition definition, Transform root)
        {
            GameObject go;
            if (definition.prefab != null)
            {
                go = Instantiate(definition.prefab, definition.position, Quaternion.identity, root);
            }
            else
            {
                go = new GameObject("NPC_" + definition.displayName);
                go.transform.SetParent(root, false);
                go.transform.position = definition.position;
            }

            go.SetActive(false);
            ConfigureNpc(go, definition);
            go.SetActive(true);
        }

        private static void ConfigureNpc(GameObject go, NpcSpawnDefinition definition)
        {
            go.name = "NPC_" + definition.displayName;
            go.transform.position = definition.position;
            go.transform.localScale = definition.scale == Vector3.zero ? Vector3.one : definition.scale;

            var collider = go.GetComponent<CircleCollider2D>();
            if (collider == null) collider = go.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = definition.colliderRadius > 0f ? definition.colliderRadius : 0.75f;

            var point = go.GetComponent<InvestigationPoint>();
            if (point == null) point = go.AddComponent<InvestigationPoint>();
            point.displayName = definition.displayName;
            point.dialogueNodeId = definition.dialogueNodeId;
            point.evidenceId = "";
            point.notebookEntry = "与 " + definition.displayName + " 对话。";
            point.showIcon = false;
            point.hideHintAfterInteract = false;
            point.hintLocalOffset = new Vector3(0f, definition.hintOffsetY > 0f ? definition.hintOffsetY : 1.05f, 0f);

            var actor = go.GetComponent<ReusableCinematicActor>();
            if (actor == null) actor = go.AddComponent<ReusableCinematicActor>();
            actor.actorId = definition.characterId;

            var animator = go.GetComponent<CompositeCharacterAnimator>();
            var bridge = go.GetComponent<TideEchoCinematicActorBridge>();
            if (bridge == null) bridge = go.AddComponent<TideEchoCinematicActorBridge>();
            bridge.animator = animator;
        }

        private static void RemoveSceneAuthoredNpcs()
        {
            foreach (var point in FindObjectsOfType<InvestigationPoint>(true))
            {
                if (point == null) continue;
                if (point.transform.parent != null && point.transform.parent.name == RuntimeRootName) continue;
                if (!point.gameObject.name.StartsWith("NPC_")) continue;
                point.gameObject.SetActive(false);
                Destroy(point.gameObject);
            }
        }

        private void ClearRuntimeRoot()
        {
            Transform existing = transform.Find(RuntimeRootName);
            if (existing == null) return;
            existing.gameObject.SetActive(false);
            Destroy(existing.gameObject);
        }

        public static NpcSpawnDefinition[] CreateFallbackDefinitions()
        {
            return new[]
            {
                Def("七濑璃", "ruri_nanase", 6.6f, 2.8f, "S00_02_PHOTO_SHOP"),
                Def("久我莲司", "renji_kuga", 18.4f, 13.3f, "RENJI_PATROL"),
                Def("白石凪", "nagi_shiraishi", -15.2f, 2.0f, "NAGI_CLINIC"),
                Def("御堂真砂", "masago_mido", 10.7f, 11.2f, "MASAGO_SHRINE"),
                Def("七濑航的回声", "wataru_nanase", -22.4f, -1.2f, "WATARU_ECHO")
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
    }
}
