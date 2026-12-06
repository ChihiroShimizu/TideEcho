#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho.EditorTools
{
    /// <summary>
    /// 结构化升级：把原来运行时用脚本拼出来的东西固化到 prefab / 场景里。
    ///  - 调查点 prefab、NPC prefab：写入 InteractionVisual（图标 + 光晕 + 光圈/闪光子物体）
    ///  - 背包格子模板：挂 InventoryCellView（对象池复用时不再查找子物体）
    ///  - 场景 HUD：加入“当前目标”文本
    /// 可重复执行，已存在的部分会跳过。
    /// </summary>
    public static class TideEchoStructureTools
    {
        private const string Root = "Assets/_TideEcho";
        private const string PointPrefabPath = Root + "/Resources/Prefabs/Interaction/InvestigationPoint.prefab";
        private const string NpcPrefabFolder = Root + "/Resources/Prefabs/NPC";
        private const string InventoryPrefabPath = Root + "/Prefabs/UI/InventoryPanelController.prefab";

        [MenuItem("Tide Echo/Setup/Apply Structure Upgrade (Prefabs + HUD)")]
        public static void ApplyAll()
        {
            var log = new System.Text.StringBuilder("[Tide Echo] 结构化升级：\n");
            log.AppendLine(BuildInteractionVisuals());
            log.AppendLine(UpgradeInventoryCellTemplate());
            log.AppendLine(AddHudObjectiveText());
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        [MenuItem("Tide Echo/Prefabs/Build Interaction Visuals")]
        public static string BuildInteractionVisuals()
        {
            int changed = 0;
            if (EnsureVisuals(PointPrefabPath, true)) changed++;

            foreach (string path in Directory.GetFiles(NpcPrefabFolder, "*.prefab"))
            {
                if (EnsureVisuals(path.Replace('\\', '/'), false)) changed++;
            }
            return "交互视觉层：更新了 " + changed + " 个 prefab";
        }

        private static bool EnsureVisuals(string prefabPath, bool withIcon)
        {
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var point = contents.GetComponent<InvestigationPoint>();
                if (point == null) return false;

                var existing = contents.transform.Find(InvestigationPoint.VisualRootName);
                bool changed = false;
                if (existing == null)
                {
                    existing = InvestigationPoint.BuildVisualHierarchy(contents.transform, withIcon).transform;
                    changed = true;
                }

                var aura = existing.Find(InvestigationPoint.AuraName);
                if (point.visualRoot != existing.gameObject || (aura != null && point.hintVfx != aura.gameObject))
                {
                    point.visualRoot = existing.gameObject;
                    point.hintVfx = aura != null ? aura.gameObject : null;
                    changed = true;
                }

                if (changed) PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                return changed;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        [MenuItem("Tide Echo/Prefabs/Upgrade Inventory Cell Template")]
        public static string UpgradeInventoryCellTemplate()
        {
            var contents = PrefabUtility.LoadPrefabContents(InventoryPrefabPath);
            try
            {
                Transform template = null;
                foreach (var t in contents.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "InventoryRowPrefab") { template = t; break; }
                }
                if (template == null) return "背包格子模板：没找到 InventoryRowPrefab";

                var view = template.GetComponent<InventoryCellView>();
                if (view == null) view = template.gameObject.AddComponent<InventoryCellView>();
                view.AutoWire();

                var controller = contents.GetComponent<InventoryPanelController>();
                if (controller != null && controller.rowButtonPrefab == null)
                    controller.rowButtonPrefab = template.GetComponent<Button>();

                PrefabUtility.SaveAsPrefabAsset(contents, InventoryPrefabPath);
                return "背包格子模板：已挂 InventoryCellView";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        [MenuItem("Tide Echo/Setup/Add HUD Objective Text")]
        public static string AddHudObjectiveText()
        {
            var hud = Object.FindObjectOfType<HUDController>(true);
            if (hud == null) return "HUD：当前场景没有 HUDController";
            if (hud.objectiveText != null) return "HUD：已有目标文本";
            if (hud.loopText == null) return "HUD：loopText 未设置，无法确定 HUD 面板";

            var panel = hud.loopText.transform.parent as RectTransform;
            if (panel == null) return "HUD：找不到 HUD 面板";

            // HUD 面板加高一行，目标文本放在最下面。
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, Mathf.Max(panel.sizeDelta.y, 214f));

            var go = new GameObject("ObjectiveText", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Add HUD Objective Text");
            go.transform.SetParent(panel, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(10, -160);
            rect.sizeDelta = new Vector2(panel.sizeDelta.x - 20f, 48f);

            var text = go.AddComponent<Text>();
            text.font = hud.loopText.font;
            text.fontSize = 20;
            text.color = new Color(1f, 0.92f, 0.62f, 1f);
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.text = "目标：";

            Undo.RecordObject(hud, "Assign HUD Objective Text");
            hud.objectiveText = text;
            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);
            EditorSceneManager.SaveScene(hud.gameObject.scene);
            return "HUD：已添加目标文本并保存场景";
        }
    }
}
#endif
