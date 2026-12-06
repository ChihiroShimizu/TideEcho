using UnityEngine;

namespace TideEcho
{
    public class PlayerToolController : MonoBehaviour
    {
        public static PlayerToolController Instance { get; private set; }

        public ToolType equippedTool = ToolType.None;

        private void Awake()
        {
            if (Instance == null || Instance == this) Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.InventoryChanged += ValidateEquipped;
        }

        private void OnDisable()
        {
            GameEvents.InventoryChanged -= ValidateEquipped;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>持有的道具里已经没有当前装备时（回溯、读档）静默收起。</summary>
        public void ValidateEquipped()
        {
            if (equippedTool == ToolType.None || HasTool(equippedTool)) return;
            equippedTool = ToolType.None;
            RefreshHud();
        }

        public ToolType[] quickSlots = new[]
        {
            ToolType.Melee,
            ToolType.Flashlight,
            ToolType.Camera,
            ToolType.Relic
        };

        public void SelectSlot(int index)
        {
            if (index < 0 || index >= quickSlots.Length) return;
            TryEquip(quickSlots[index]);
        }

        public bool TryEquip(ToolType tool)
        {
            if (tool == ToolType.None)
            {
                Unequip();
                return true;
            }

            if (!HasTool(tool))
            {
                GameEvents.Toast("尚未获得：" + GetToolDisplayName(tool));
                RefreshHud();
                return false;
            }

            equippedTool = tool;
            GameEvents.Toast("装备：" + GetToolDisplayName(equippedTool));
            RefreshHud();
            return true;
        }

        public void Unequip()
        {
            equippedTool = ToolType.None;
            GameEvents.Toast("收起道具");
            RefreshHud();
        }

        public bool HasEquippedTool()
        {
            return equippedTool != ToolType.None && HasTool(equippedTool);
        }

        public bool HasTool(ToolType tool)
        {
            if (tool == ToolType.None) return true;
            var inventory = TideEchoGame.Instance != null ? TideEchoGame.Instance.Inventory : null;
            return inventory != null && inventory.HasItem(GetRequiredItemId(tool));
        }

        public string GetHoldActionName()
        {
            if (!HasEquippedTool()) return "neutral";

            switch (equippedTool)
            {
                case ToolType.Melee: return "neutral";
                case ToolType.Flashlight: return "flashlight";
                case ToolType.Camera: return "camera_aim";
                case ToolType.Relic: return "relic_cast";
                case ToolType.Ranged: return "neutral";
                case ToolType.Medical: return "interact";
                default: return "neutral";
            }
        }

        public string GetUseActionName()
        {
            if (!HasEquippedTool()) return "interact";

            switch (equippedTool)
            {
                case ToolType.Melee: return "melee_attack";
                case ToolType.Flashlight: return "flashlight";
                case ToolType.Camera: return "camera_shot_flash";
                case ToolType.Relic: return "relic_cast";
                case ToolType.Ranged: return "shoot";
                case ToolType.Medical: return "heal_aid";
                default: return "interact";
            }
        }

        public static string GetRequiredItemId(ToolType tool)
        {
            switch (tool)
            {
                case ToolType.Melee: return "crowbar";
                case ToolType.Flashlight: return "flashlight";
                case ToolType.Camera: return "old_camera";
                case ToolType.Relic: return "anchor_shell";
                case ToolType.Ranged: return "ranged_tool";
                case ToolType.Medical: return "medical_kit";
                default: return "";
            }
        }

        public static string GetToolDisplayName(ToolType tool)
        {
            switch (tool)
            {
                case ToolType.Melee: return "近战道具";
                case ToolType.Flashlight: return "手电筒";
                case ToolType.Camera: return "旧相机";
                case ToolType.Ranged: return "远程道具";
                case ToolType.Relic: return "裂纹贝壳";
                case ToolType.Medical: return "医疗包";
                default: return "空手";
            }
        }

        private static void RefreshHud()
        {
            GameEvents.RaiseEquipmentChanged();
        }
    }
}
