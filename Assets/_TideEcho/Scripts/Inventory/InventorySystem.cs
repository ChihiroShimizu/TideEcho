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
        [Tooltip("Resources/Icons 下的图标名（不含扩展名）。锚定后优先用 <icon>_anchored。")]
        public string icon;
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

        [Tooltip("每个周目开始时自动持有的道具（例如手电筒）。锚定的锚点物会另外加入。")]
        public List<string> loopStartItemIds = new List<string>();

        /// <summary>澄人随身带着的东西：每次回到 8/12 16:20 时它们本来就在身上，不在地图上拾取。</summary>
        public static readonly string[] CarriedItemIds = { "anchor_shell" };
        private readonly Dictionary<string, ItemDefinition> _definitions = new Dictionary<string, ItemDefinition>();

        public IReadOnlyList<string> ItemIds => itemIds;

        private void Awake()
        {
            LoadDefinitions();
            // 新游戏从开局道具开始；itemIds 只用于运行时（序列化只是为了在 Inspector 里查看）。
            itemIds.Clear();
            foreach (var id in loopStartItemIds)
                if (!string.IsNullOrEmpty(id) && !itemIds.Contains(id)) itemIds.Add(id);
            AddCarriedItems();
        }

        private void AddCarriedItems()
        {
            foreach (var id in CarriedItemIds)
                if (!itemIds.Contains(id)) itemIds.Add(id);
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

            GameEvents.Toast("获得：" + GetDefinition(id).name);
            GameEvents.RaiseInventoryChanged();
            return true;
        }

        public bool RemoveItem(string id)
        {
            if (!itemIds.Remove(id)) return false;
            GameEvents.RaiseInventoryChanged();
            return true;
        }

        public bool IsAnchored(string id)
        {
            return TideEchoGame.Instance != null && TideEchoGame.Instance.State.IsAnchored(id);
        }

        /// <summary>
        /// 锚定锚点物：物品的所有者亲口承认对应事实时调用（对话效果 op = "anchor"）。
        /// 锚定后，该物品在之后每个周目开始时都会出现在澄人的行李箱里。
        /// </summary>
        public bool Anchor(string id)
        {
            var game = TideEchoGame.Instance;
            if (game == null || string.IsNullOrEmpty(id)) return false;

            if (!StoryKeys.IsAnchorItem(id))
            {
                Debug.LogWarning("[Tide Echo] 不是锚点物，无法锚定：" + id);
                return false;
            }

            if (!itemIds.Contains(id)) itemIds.Add(id);

            var anchored = game.State.persistent.anchoredItemIds;
            if (anchored.Contains(id)) return false;
            anchored.Add(id);

            GameEvents.Toast("锚定：" + GetDefinition(id).name + "（" + anchored.Count + "/" + StoryKeys.AnchorTotal + "）");
            GameEvents.RaiseInventoryChanged();
            GameEvents.RaiseStateChanged();
            return true;
        }

        /// <summary>回溯时调用：普通道具、证据、线索清空，只保留开局道具、随身物品和已锚定的锚点物。</summary>
        public void ResetForNewLoop()
        {
            itemIds.Clear();
            foreach (var id in loopStartItemIds)
            {
                if (!string.IsNullOrEmpty(id) && !itemIds.Contains(id)) itemIds.Add(id);
            }
            AddCarriedItems();

            var game = TideEchoGame.Instance;
            if (game != null)
            {
                foreach (var id in game.State.persistent.anchoredItemIds)
                {
                    if (!itemIds.Contains(id)) itemIds.Add(id);
                }
            }

            RefreshPanel();
        }

        public List<string> Snapshot()
        {
            return new List<string>(itemIds);
        }

        public void Restore(IEnumerable<string> saved)
        {
            itemIds.Clear();
            if (saved != null)
            {
                foreach (var id in saved)
                {
                    if (!string.IsNullOrEmpty(id) && !itemIds.Contains(id)) itemIds.Add(id);
                }
            }
            AddCarriedItems();
            RefreshPanel();
        }

        // 背包只负责数据：变化通过 GameEvents.InventoryChanged 通知界面、装备、世界里的拾取点。
        private void RefreshPanel()
        {
            GameEvents.RaiseInventoryChanged();
        }

        private void EnsureFallbackDefinitions()
        {
            AddFallback("anchor_shell", "裂纹贝壳", "Anchor", "", "小时候璃送给澄人的护身符。裂痕像一条潮线。");
            AddFallback("old_camera", "旧相机", "Tool", "Camera", "能够拍下回声残留的老式胶片相机。");
            AddFallback("flashlight", "手电筒", "Tool", "Flashlight", "夜间探路与照出隐藏线索的照明道具。");
            AddFallback("crowbar", "撬棍", "Tool", "Melee", "近战挥击和破坏障碍用。");
            AddFallback("lighthouse_key", "灯塔钥匙", "Anchor", "", "祖父留下的旧钥匙。");
            AddFallback("clinic_recorder", "诊所录音笔", "Anchor", "", "白石佐和子 1996 年工作时用的录音笔，现由凪保管。能收到 1996 年的频段。");
            AddFallback("police_badge", "旧警徽", "Anchor", "", "莲司当年没能用上的警徽。能感应灯塔下的旧门禁。");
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
