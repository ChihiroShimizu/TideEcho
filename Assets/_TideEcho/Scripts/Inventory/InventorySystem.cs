using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TideEcho
{
    [System.Serializable]
    public class ItemDefinition
    {
        public string id;
        public string name;
        public string type;
        public string toolType;
        public string description;
    }

    [System.Serializable]
    public class ItemDatabase
    {
        public ItemDefinition[] items;
    }

    public class InventorySystem : MonoBehaviour
    {
        public TextAsset itemDatabaseJson;

        [SerializeField] private List<string> itemIds = new List<string>();
        private readonly Dictionary<string, ItemDefinition> _definitions = new Dictionary<string, ItemDefinition>();

        public IReadOnlyList<string> ItemIds => itemIds;

        private void Awake()
        {
            LoadDefinitions();
        }

        public void LoadDefinitions()
        {
            _definitions.Clear();
            if (itemDatabaseJson != null)
            {
                var db = JsonUtility.FromJson<ItemDatabase>(itemDatabaseJson.text);
                if (db?.items != null)
                {
                    foreach (var item in db.items)
                    {
                        if (item != null && !string.IsNullOrEmpty(item.id))
                            _definitions[item.id] = item;
                    }
                }
            }

            EnsureFallbackDefinitions();
        }

        public bool HasItem(string id)
        {
            return itemIds.Contains(id);
        }

        public ItemDefinition GetDefinition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_definitions.Count == 0) LoadDefinitions();

            if (_definitions.TryGetValue(id, out var definition)) return definition;
            return new ItemDefinition
            {
                id = id,
                name = id,
                type = "Unknown",
                description = "尚未登记说明。"
            };
        }

        public IReadOnlyList<ItemDefinition> GetOwnedDefinitions()
        {
            return itemIds.Select(GetDefinition).Where(i => i != null).ToArray();
        }

        public IReadOnlyList<ItemDefinition> GetOwnedTools()
        {
            return GetOwnedDefinitions().Where(i => string.Equals(i.type, "Tool", System.StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        public IReadOnlyList<ItemDefinition> GetOwnedInventoryItems()
        {
            return GetOwnedDefinitions()
                .Where(i => i != null
                    && !string.Equals(i.type, "Tool", System.StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(i.type, "Clue", System.StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        public IReadOnlyList<ItemDefinition> GetOwnedClueDefinitions()
        {
            return GetOwnedDefinitions()
                .Where(i => i != null && string.Equals(i.type, "Clue", System.StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        public bool AddItem(string id)
        {
            if (string.IsNullOrEmpty(id) || itemIds.Contains(id)) return false;
            itemIds.Add(id);

            if (TideEchoGame.Instance != null)
            {
                if (id == "anchor_shell") TideEchoGame.Instance.State.hasShellAnchor = true;
                if (id == "old_camera") TideEchoGame.Instance.State.hasOldCameraAnchor = true;
                if (id == "lighthouse_key") TideEchoGame.Instance.State.hasLighthouseKeyAnchor = true;
                TideEchoGame.Instance.HUD?.ShowToast("获得：" + GetDefinition(id).name);
                TideEchoGame.Instance.HUD?.Refresh(TideEchoGame.Instance.State, this, TideEchoGame.Instance.Notebook);
            }

            var panel = FindObjectOfType<InventoryPanelController>();
            if (panel != null && InventoryPanelController.IsOpen) panel.Refresh();

            return true;
        }

        private void EnsureFallbackDefinitions()
        {
            AddFallback("anchor_shell", "裂纹贝壳", "Anchor", "", "小时候璃送给澄人的护身符。裂痕像一条潮线。");
            AddFallback("old_camera", "旧相机", "Tool", "Camera", "能够拍下回声残留的老式胶片相机。");
            AddFallback("flashlight", "手电筒", "Tool", "Flashlight", "夜间探路与照出隐藏线索的照明道具。");
            AddFallback("crowbar", "撬棍", "Tool", "Melee", "近战挥击和破坏障碍用。");
            AddFallback("lighthouse_key", "灯塔钥匙", "Anchor", "", "祖父留下的旧钥匙。");
            AddFallback("wataru_photo", "航的照片", "Evidence", "", "璃交给澄人的照片。照片日期显示为昨天，但画面里的人是三年前失踪的七濑航。");
            AddFallback("photo_negative", "异常底片", "Evidence", "", "暗房里留下的底片。冲洗编号和照片日期对不上，像被回溯覆盖过。");
            AddFallback("darkroom_note", "暗房便条", "Evidence", "", "写着“潮钟响起前，别让相机对准海面”的便条。");
            AddFallback("dock_timetable", "候船亭时刻表", "Clue", "", "停在 16:20 的候船亭时刻表，秒针还在微微抖动。");
            AddFallback("wet_footprints", "潮湿脚印", "Clue", "", "从码头通往照相馆的湿脚印，鞋底花纹像航的旧帆布鞋。");
            AddFallback("breakwater_lamp", "海堤旧灯柱", "Clue", "", "航的照片背景中出现过的旧灯柱，灯罩里夹着蓝色胶片碎片。");
            AddFallback("clinic_notice", "诊所记录板", "Clue", "", "三年前潮祭夜的急诊记录被涂改，时间指向 17:10。");
            AddFallback("patrol_notice", "巡逻告示", "Clue", "", "灯塔封锁线换岗时间写着 17:00，潮钟响后禁止通行。");
            AddFallback("shrine_gate", "神社参道封锁", "Clue", "", "参道被封，潮祭前夜的绳结挂反了。");
            AddFallback("lighthouse_blockade", "灯塔封锁线", "Clue", "", "通往灯塔的铁门被临时封锁，需要钥匙或换岗时机。");
            AddFallback("tide_gauge", "潮位尺", "Clue", "", "潮位尺读数停在满潮线，但码头实际已经退潮。");
            AddFallback("warehouse_mark", "旧仓库门缝", "Clue", "", "旧仓库门缝里有未干的显影液痕迹。");
            AddFallback("developer_tray", "显影药水槽", "Clue", "", "显影液表面浮着像钟摆一样的白线。");
            AddFallback("drying_photos", "照片晾架", "Clue", "", "三张海堤照片显影顺序和拍摄时间相反。");
            AddFallback("medicine_cabinet", "诊所药柜", "Clue", "", "药柜少了一卷绷带，登记时间也是 16:20。");
            AddFallback("water_basin", "手水舍水盘", "Clue", "", "水盘倒映出灯塔，而不是现在的天空。");
        }

        private void AddFallback(string id, string name, string type, string toolType, string description)
        {
            if (_definitions.ContainsKey(id)) return;
            _definitions[id] = new ItemDefinition
            {
                id = id,
                name = name,
                type = type,
                toolType = toolType,
                description = description
            };
        }
    }
}
