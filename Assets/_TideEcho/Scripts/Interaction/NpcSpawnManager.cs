using UnityEngine;
using CharacterAnim2D;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 按 NpcSpawnDatabase 生成 NPC（prefab 实例），并按每条定义的 showWhen 管理日程显示。
    /// 数据只有一份：Resources/NPC/ChapterOneNpcs.asset（位置由 areas.json + 区域构建工具写入）。
    /// </summary>
    public class NpcSpawnManager : MonoBehaviour
    {
        private const string DefaultDatabaseResourcePath = "NPC/ChapterOneNpcs";
        private const string RuntimeRootName = "RuntimeNpcs";

        public NpcSpawnDatabase database;
        public bool spawnOnStart = true;
        public bool removeSceneAuthoredNpcs = true;

        private readonly ConditionalPresenceSet _presence = new ConditionalPresenceSet();
        private bool _spawned;

        public static NpcSpawnManager EnsureExists()
        {
            var manager = FindObjectOfType<NpcSpawnManager>();
            if (manager == null) manager = new GameObject("NpcSpawnManager").AddComponent<NpcSpawnManager>();
            manager.SpawnAll();
            return manager;
        }

        private void OnEnable()
        {
            GameEvents.StateChanged += _presence.MarkDirty;
            GameEvents.InventoryChanged += _presence.MarkDirty;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= _presence.MarkDirty;
            GameEvents.InventoryChanged -= _presence.MarkDirty;
        }

        private void Start()
        {
            if (spawnOnStart) SpawnAll();
        }

        private void LateUpdate()
        {
            _presence.EvaluateIfDirty();
        }

        public void SpawnAll()
        {
            if (_spawned) return;
            _spawned = true;

            if (database == null) database = Resources.Load<NpcSpawnDatabase>(DefaultDatabaseResourcePath);
            if (database == null || database.npcs == null)
            {
                Debug.LogError("[Tide Echo] 找不到 NPC 数据：Resources/" + DefaultDatabaseResourcePath);
                return;
            }

            if (removeSceneAuthoredNpcs) RemoveSceneAuthoredNpcs();
            ClearRuntimeRoot();

            // 先在未激活的父节点下生成并配置好，再统一激活：保证 Awake 读到的是配置后的数据。
            Transform root = new GameObject(RuntimeRootName).transform;
            root.SetParent(transform, false);
            root.gameObject.SetActive(false);

            _presence.Clear();
            foreach (var definition in database.npcs)
            {
                if (definition == null) continue;
                var go = SpawnNpc(definition, root);
                _presence.Add(go, definition.showWhen);
            }

            _presence.MarkDirty();
            _presence.EvaluateIfDirty(true);
            root.gameObject.SetActive(true);
        }

        private static GameObject SpawnNpc(NpcSpawnDefinition definition, Transform root)
        {
            if (definition.prefab == null)
            {
                Debug.LogError("[Tide Echo] NPC 没有 prefab：" + definition.displayName);
                var empty = new GameObject("NPC_" + definition.displayName);
                empty.transform.SetParent(root, false);
                return empty;
            }

            var go = Instantiate(definition.prefab, definition.position, Quaternion.identity, root);
            ConfigureNpc(go, definition);
            go.SetActive(true); // 父节点未激活，Awake 会在整体激活时才执行
            return go;
        }

        private static void ConfigureNpc(GameObject go, NpcSpawnDefinition definition)
        {
            go.name = "NPC_" + definition.Key;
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
            point.notebookEntry = "";
            point.showIcon = false;
            point.hideHintAfterInteract = false;
            point.hintLocalOffset = new Vector3(0f, definition.hintOffsetY > 0f ? definition.hintOffsetY : 1.05f, 0f);

            var actor = go.GetComponent<ReusableCinematicActor>();
            if (actor == null) actor = go.AddComponent<ReusableCinematicActor>();
            actor.actorId = definition.characterId;

            var bridge = go.GetComponent<TideEchoCinematicActorBridge>();
            if (bridge == null) bridge = go.AddComponent<TideEchoCinematicActorBridge>();
            bridge.animator = go.GetComponent<CompositeCharacterAnimator>();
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
    }
}
