using UnityEngine;

namespace TideEcho
{
    public class InteractionSpawnManager : MonoBehaviour
    {
        private const string DefaultDatabaseResourcePath = "Interaction/ChapterOneInteractables";
        private const string RuntimeRootName = "RuntimeInteractables";

        public InteractionSpawnDatabase database;
        public GameObject pointPrefab;
        public bool spawnOnStart = true;
        public bool removeSceneAuthoredInteractables = true;

        private bool _spawned;

        private void Start()
        {
            if (spawnOnStart) SpawnAll();
        }

        public static InteractionSpawnManager EnsureExists()
        {
            var manager = FindObjectOfType<InteractionSpawnManager>();
            if (manager == null)
            {
                var go = new GameObject("InteractionSpawnManager");
                manager = go.AddComponent<InteractionSpawnManager>();
            }

            manager.SpawnAll();
            return manager;
        }

        public void SpawnAll()
        {
            if (_spawned) return;

            if (database == null) database = Resources.Load<InteractionSpawnDatabase>(DefaultDatabaseResourcePath);
            if (pointPrefab == null && database != null) pointPrefab = database.pointPrefab;

            if (removeSceneAuthoredInteractables) RemoveSceneAuthoredInteractables();
            ClearRuntimeRoot();

            Transform root = new GameObject(RuntimeRootName).transform;
            root.SetParent(transform, false);

            var definitions = database != null && database.points != null ? database.points : CreateFallbackDefinitions();
            foreach (var definition in definitions)
            {
                if (definition == null) continue;
                SpawnPoint(definition, root);
            }

            _spawned = true;
        }

        private void SpawnPoint(InteractionSpawnDefinition definition, Transform root)
        {
            // 回溯测试点只在编辑器 / Development Build 里出现。
            if (!Debug.isDebugBuild && definition.dialogueNodeId == "REWIND_TEST") return;
            GameObject go;
            if (pointPrefab != null)
            {
                go = Instantiate(pointPrefab, definition.position, Quaternion.identity, root);
                go.name = "Interactable_" + definition.displayName;
            }
            else
            {
                go = new GameObject("Interactable_" + definition.displayName);
                go.transform.SetParent(root, false);
                go.transform.position = definition.position;
            }

            go.SetActive(false);
            ConfigurePoint(go, definition);
            go.SetActive(true);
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
            point.iconSprite = null;
            point.visualRoot = null;
            point.hintVfx = null;
            point.hideHintAfterInteract = definition.hideHintAfterInteract;
            point.showIcon = definition.showIcon;
            point.iconScale = definition.iconScale;
            point.hintLocalOffset = new Vector3(0f, 0.42f, 0f);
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

        public static InteractionSpawnDefinition[] CreateFallbackDefinitions()
        {
            return new[]
            {
                Def("裂纹贝壳", -24f, -15.5f, "GET_SHELL", "anchor_shell", "获得：裂纹贝壳。它会作为回溯锚点记录在道具栏。"),
                Def("候船亭时刻表", -16f, -8.5f, "DOCK_LOOK_AROUND", "dock_timetable", "线索：候船亭时刻表停在 16:20。"),
                Def("潮湿脚印", -5f, -9.5f, "HARBOR_WET_FOOTPRINTS", "wet_footprints", "线索：潮湿脚印从码头通向照相馆。"),
                Def("海堤旧灯柱", -22f, -2.5f, "BREAKWATER_LAMP", "breakwater_lamp", "线索：航的照片背景里出现过这盏旧灯。"),
                Def("潮位尺", -12f, -12.2f, "TIDE_GAUGE", "tide_gauge", "线索：潮位尺读数停在满潮线。"),
                Def("旧仓库门缝", -20f, 3.0f, "WAREHOUSE_DOOR", "warehouse_mark", "线索：旧仓库门缝里有未干的显影液痕迹。"),
                Def("照相馆门口", 7f, 2.2f, "NPC_RURI", "", "地点：七濑家的旧照相馆。"),
                Def("航的照片", 5.4f, 0.8f, "S00_03_WATARU_PHOTO", "wataru_photo", "证据：航的照片。日期是昨天，照片里却站着三年前失踪的人。"),
                Def("旧相机", 8.9f, 0.8f, "CAMERA_TUTORIAL", "old_camera", "获得道具：旧相机。可拍摄回声残留。"),
                Def("暗房底片", 10.7f, 0.2f, "S00_04_DARKROOM_NEGATIVE", "photo_negative", "证据：异常底片。编号、日期和照片内容互相矛盾。"),
                Def("暗房便条", 11.5f, 2.3f, "S00_05_DARKROOM_NOTE", "darkroom_note", "便条：潮钟响起前，别让相机对准海面。"),
                Def("显影药水槽", 9.8f, -1.2f, "DEVELOPER_TRAY", "developer_tray", "线索：显影液表面浮着像钟摆一样的白线。"),
                Def("照片晾架", 4.4f, 2.6f, "PHOTO_DRYING_RACK", "drying_photos", "线索：三张海堤照片显影顺序和拍摄时间相反。"),
                Def("诊所门前记录板", -16f, 3.2f, "CLINIC_NOTICE", "clinic_notice", "线索：诊所记录板上的时间被涂改。"),
                Def("诊所药柜", -12.2f, 1.8f, "CLINIC_MEDICINE_CABINET", "medicine_cabinet", "线索：药柜少了一卷绷带，登记时间也是 16:20。"),
                Def("巡逻告示", 19.8f, 14.4f, "KUGA_PATROL_NOTICE", "patrol_notice", "线索：灯塔封锁线每天 17:00 前会换岗。"),
                Def("神社参道入口", 12f, 12.4f, "SHRINE_APPROACH_LOCKED", "shrine_gate", "线索：神社参道被临时封锁，挂着潮祭前夜的绳结。"),
                Def("手水舍水盘", 15.2f, 10.8f, "SHRINE_WATER_BASIN", "water_basin", "线索：水盘倒映出灯塔，而不是现在的天空。"),
                Def("灯塔封锁线", 26f, 15.2f, "LIGHTHOUSE_BLOCKADE", "lighthouse_blockade", "目标：寻找通往灯塔的钥匙或绕行路线。"),
                Def("手动回溯测试点", -3f, 12.3f, "REWIND_TEST", "", "测试回溯：潮钟归零，时间回到码头。")
            };
        }

        private static InteractionSpawnDefinition Def(string displayName, float x, float y, string dialogueNodeId, string evidenceId, string notebookEntry)
        {
            return new InteractionSpawnDefinition
            {
                displayName = displayName,
                position = new Vector3(x, y, 0f),
                dialogueNodeId = dialogueNodeId,
                evidenceId = evidenceId,
                notebookEntry = notebookEntry,
                hideHintAfterInteract = true,
                showIcon = true,
                iconScale = 0.22f,
                colliderRadius = 0.6f
            };
        }
    }
}
