using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 按 InteractionSpawnDatabase 生成调查点（InvestigationPoint prefab 实例），并按 showWhen 管理显示。
    /// 数据只有一份：Resources/Interaction/ChapterOneInteractables.asset。
    /// </summary>
    public class InteractionSpawnManager : MonoBehaviour
    {
        private const string DefaultDatabaseResourcePath = "Interaction/ChapterOneInteractables";
        private const string RuntimeRootName = "RuntimeInteractables";

        public InteractionSpawnDatabase database;
        public GameObject pointPrefab;
        public bool spawnOnStart = true;
        public bool removeSceneAuthoredInteractables = true;

        private readonly ConditionalPresenceSet _presence = new ConditionalPresenceSet();
        private bool _spawned;

        public static InteractionSpawnManager EnsureExists()
        {
            var manager = FindObjectOfType<InteractionSpawnManager>();
            if (manager == null) manager = new GameObject("InteractionSpawnManager").AddComponent<InteractionSpawnManager>();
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

            if (database == null) database = Resources.Load<InteractionSpawnDatabase>(DefaultDatabaseResourcePath);
            if (database == null || database.points == null)
            {
                Debug.LogError("[Tide Echo] 找不到调查点数据：Resources/" + DefaultDatabaseResourcePath);
                return;
            }
            if (pointPrefab == null) pointPrefab = database.pointPrefab;
            if (pointPrefab == null)
            {
                Debug.LogError("[Tide Echo] 调查点数据没有指定 pointPrefab。");
                return;
            }

            if (removeSceneAuthoredInteractables) RemoveSceneAuthoredInteractables();
            ClearRuntimeRoot();

            // 先在未激活的父节点下生成并配置好，再统一激活：保证 Awake 读到的是配置后的数据。
            Transform root = new GameObject(RuntimeRootName).transform;
            root.SetParent(transform, false);
            root.gameObject.SetActive(false);

            _presence.Clear();
            foreach (var definition in database.points)
            {
                if (definition == null) continue;
                // 回溯测试点只在编辑器 / Development Build 里出现。
                if (!Debug.isDebugBuild && definition.dialogueNodeId == "REWIND_TEST") continue;

                var go = Instantiate(pointPrefab, definition.position, Quaternion.identity, root);
                go.name = "Interactable_" + definition.displayName;
                ConfigurePoint(go, definition);
                go.SetActive(true); // prefab 根节点保存为未激活；父节点未激活，所以这里不会提前触发 Awake
                _presence.Add(go, definition.showWhen);
            }

            _presence.MarkDirty();
            _presence.EvaluateIfDirty(true);
            root.gameObject.SetActive(true);
        }

        private static void ConfigurePoint(GameObject go, InteractionSpawnDefinition definition)
        {
            go.transform.position = definition.position;

            var collider = go.GetComponent<CircleCollider2D>();
            if (collider == null) collider = go.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            collider.radius = definition.colliderRadius > 0f ? definition.colliderRadius : 0.6f;

            var point = go.GetComponent<InvestigationPoint>();
            if (point == null) point = go.AddComponent<InvestigationPoint>();
            point.displayName = definition.displayName;
            point.dialogueNodeId = definition.dialogueNodeId;
            point.evidenceId = definition.evidenceId;
            point.notebookEntry = definition.notebookEntry;
            point.hideHintAfterInteract = definition.hideHintAfterInteract;
            point.showIcon = definition.showIcon;
            point.iconScale = definition.iconScale;
            point.requiredTool = definition.requiredTool;
            point.hiddenUntilLit = definition.hiddenUntilLit;

            var gaze = go.GetComponent<GazeTrigger>();
            if (definition.gazeSeconds > 0f && !string.IsNullOrEmpty(definition.gazeNodeId))
            {
                if (gaze == null) gaze = go.AddComponent<GazeTrigger>();
                gaze.seconds = definition.gazeSeconds;
                gaze.nodeId = definition.gazeNodeId;
                gaze.conditions = definition.gazeWhen;
                gaze.radius = collider.radius + 0.4f;
            }
            else if (gaze != null) gaze.enabled = false;
            // 视觉层沿用 prefab 里的 InteractionVisual，不再清空后由脚本重建。
        }

        private static void RemoveSceneAuthoredInteractables()
        {
            foreach (var point in FindObjectsOfType<InvestigationPoint>(true))
            {
                if (point == null || point.transform.parent != null && point.transform.parent.name == RuntimeRootName) continue;
                if (!point.gameObject.name.StartsWith("Interactable_")) continue;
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
