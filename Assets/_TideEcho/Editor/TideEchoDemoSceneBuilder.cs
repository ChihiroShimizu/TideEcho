#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace TideEcho.EditorTools
{
    using TideEcho;

    public static class TideEchoDemoSceneBuilder
    {
        private const string Root = "Assets/_TideEcho";
        private const string DialoguePrefabPath = Root + "/Prefabs/UI/ReusableDialogueView.prefab";
        private const string InventoryPrefabPath = Root + "/Prefabs/UI/InventoryPanelController.prefab";
        private const string ItemsPath = Root + "/Data/items.json";
        private const string NpcSpawnDatabasePath = Root + "/Resources/NPC/ChapterOneNpcs.asset";
        private const string TileAssetRoot = Root + "/Art/Tiles/Generated";
        private const string InventoryUiArtRoot = Root + "/Art/UI/inventory_ui";
        private static Bounds _chapterOneMapBounds = new Bounds(Vector3.zero, new Vector3(72f, 46f, 1f));

        [MenuItem("Tide Echo/1. Configure Imported Art As Sprites")]
        public static void ConfigureImportedArtAsSprites()
        {
            string[] pngGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Art", Root + "/Resources" });
            int changed = 0;

            foreach (string guid in pngGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = path.Contains("/Maps/") ? 100f : 128f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                changed++;
            }

            Debug.Log($"[Tide Echo] Configured {changed} textures as Sprites.");
        }

        [MenuItem("Tide Echo/2. Build Demo Scene")]
        public static void BuildDemoScene()
        {
            BuildDemoSceneInternal(true);
        }

        public static void BuildDemoSceneBatch()
        {
            BuildDemoSceneInternal(false);
        }

        public static void BuildDemoSceneInternal(bool showDialog)
        {
            ConfigureImportedArtAsSprites();
            CreateDialogueUiPrefab();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "Demo_TideEcho";

            CreateCamera();
            var managers = CreateManagers();
            var player = CreatePlayer(managers);
            CreateMap();
            CreateInteractables();
            CreateNpcSpawnManager();
            CreateCanvas(managers);
            ConnectReferences(managers, player);

            string scenePath = Root + "/Scenes/Demo_TideEcho.unity";
            Directory.CreateDirectory(Path.GetDirectoryName(scenePath));
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Tide Echo] Demo scene generated at: " + scenePath);
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Tide Echo", "Demo scene generated:\n" + scenePath + "\n\nOpen it and press Play.", "OK");
            }
        }

        private static GameObject CreateManagers()
        {
            var go = new GameObject("TideEchoGame");
            go.AddComponent<TideEchoGame>();
            var inventory = go.AddComponent<InventorySystem>();
            inventory.itemDatabaseJson = AssetDatabase.LoadAssetAtPath<TextAsset>(ItemsPath);
            go.AddComponent<RewindNotebook>();
            go.AddComponent<TimeLoopManager>();
            var dialogue = go.AddComponent<DialogueManager>();
            go.AddComponent<HUDController>();
            go.AddComponent<SaveSystem>();

            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/demo_dialogue.json");
            dialogue.dialogueJson = json;
            return go;
        }

        private static void CreateCamera()
        {
            var cameraGo = new GameObject("Main Camera");
            var cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.05f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.74f, 0.88f, 0.97f);
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0, 0, -10);
            cameraGo.AddComponent<CameraFollow2D>();
        }

        [MenuItem("Tide Echo/3. Refresh Harbor Walkable Colliders")]
        public static void RefreshHarborWalkableColliders()
        {
            RefreshHarborWalkableCollidersInternal(true);
        }

        public static void RefreshHarborWalkableCollidersBatch()
        {
            string scenePath = Root + "/Scenes/Demo_TideEcho.unity";
            if (File.Exists(scenePath))
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }

            RefreshHarborWalkableCollidersInternal(false);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void RefreshHarborWalkableCollidersInternal(bool showDialog)
        {
            foreach (var name in new[] { "Tilemap_ChapterOne_Harbor", "World_Boundary_Air_Walls", "World_Navigation_Blockers", "Map_Background_Harbor" })
            {
                var old = GameObject.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
            }

            CreateMap();
            var player = UnityEngine.Object.FindObjectOfType<PlayerController2D>();
            var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            if (cameraFollow != null && player != null)
            {
                cameraFollow.target = player.transform;
                cameraFollow.SetBounds(_chapterOneMapBounds);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Tide Echo", "Chapter one Tilemap and collision bounds refreshed.\n\nSave the scene after checking the walls in Scene view.", "OK");
            }
        }

        [MenuItem("Tide Echo/4. Refresh Scene Characters And Interactables")]
        public static void RefreshSceneCharactersAndInteractables()
        {
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>())
            {
                if (go.name.StartsWith("NPC_") || go.name.StartsWith("Interactable_"))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            CreateInteractables();
            CreateNpcSpawnManager();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Tide Echo", "Scene characters and interactables refreshed.\n\nSave the scene after checking their positions.", "OK");
        }

        [MenuItem("Tide Echo/4b. Refresh Single Frame Character Renderers")]
        public static void RefreshCharacterCompositeOffsets()
        {
            foreach (var animator in UnityEngine.Object.FindObjectsOfType<CompositeCharacterAnimator>(true))
            {
                string characterId = InferCharacterId(animator.gameObject);
                if (!string.IsNullOrEmpty(characterId))
                {
                    BuildCharacterFrameSets(animator, characterId);
                }

                if (animator.mainRenderer == null) animator.mainRenderer = animator.lowerRenderer;
                if (animator.mainRenderer != null)
                {
                    animator.mainRenderer.transform.localPosition = Vector3.zero;
                    animator.mainRenderer.enabled = true;
                }

                if (animator.upperRenderer != null && animator.upperRenderer != animator.mainRenderer)
                {
                    animator.upperRenderer.sprite = null;
                    animator.upperRenderer.enabled = false;
                }

                if (animator.propRenderer != null && animator.propRenderer != animator.mainRenderer)
                {
                    animator.propRenderer.sprite = null;
                    animator.propRenderer.enabled = false;
                }

                EditorUtility.SetDirty(animator);
                if (animator.mainRenderer != null) EditorUtility.SetDirty(animator.mainRenderer.transform);
                if (animator.upperRenderer != null) EditorUtility.SetDirty(animator.upperRenderer);
                if (animator.propRenderer != null) EditorUtility.SetDirty(animator.propRenderer);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Tide Echo", "Single frame full-body character renderers refreshed.\n\nSave the scene after checking player and NPC sprites.", "OK");
        }

        private static string InferCharacterId(GameObject go)
        {
            if (go == null) return "";
            string name = go.name;
            if (name.Contains("Sumito") || name.Contains("澄人")) return "sumito_kaibara";
            if (name.Contains("七濑璃")) return "ruri_nanase";
            if (name.Contains("回声璃")) return "echo_ruri";
            if (name.Contains("七濑航")) return "wataru_nanase";
            if (name.Contains("久我")) return "renji_kuga";
            if (name.Contains("白石")) return "nagi_shiraishi";
            if (name.Contains("御堂")) return "masago_mido";

            if (name.Contains("sumito_kaibara")) return "sumito_kaibara";
            if (name.Contains("ruri_nanase")) return "ruri_nanase";
            if (name.Contains("echo_ruri")) return "echo_ruri";
            if (name.Contains("wataru_nanase")) return "wataru_nanase";
            if (name.Contains("renji_kuga")) return "renji_kuga";
            if (name.Contains("nagi_shiraishi")) return "nagi_shiraishi";
            if (name.Contains("masago_mido")) return "masago_mido";

            return "";
        }

        [MenuItem("Tide Echo/5. Refresh Dialogue UI")]
        public static void RefreshDialogueUi()
        {
            var canvas = GameObject.Find("Canvas");
            var managers = GameObject.Find("TideEchoGame");
            if (canvas == null || managers == null)
            {
                EditorUtility.DisplayDialog("Tide Echo", "Canvas or TideEchoGame was not found. Rebuild the demo scene first.", "OK");
                return;
            }

            foreach (var oldRoot in FindSceneObjectsNamed("DialogueRoot"))
            {
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            var oldViews = canvas.GetComponentsInChildren<ReusableDialogueView>(true);
            foreach (var view in oldViews)
            {
                if (view.gameObject == canvas)
                {
                    UnityEngine.Object.DestroyImmediate(view);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(view.gameObject);
                }
            }

            CreateDialogueUi(canvas.transform, canvas, managers);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Tide Echo", "Dialogue UI refreshed.\n\nSave the scene after checking dialogue layout.", "OK");
        }

        [MenuItem("Tide Echo/UI/Create Dialogue UI Prefab")]
        public static void CreateDialogueUiPrefab()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DialoguePrefabPath));

            var prefabRoot = new GameObject("ReusableDialogueView");
            var rect = prefabRoot.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            BuildDialogueUi(prefabRoot, prefabRoot.transform, null);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, DialoguePrefabPath);
            UnityEngine.Object.DestroyImmediate(prefabRoot);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Tide Echo] Dialogue UI prefab generated at: " + DialoguePrefabPath);
        }

        [MenuItem("Tide Echo/UI/Create Inventory UI Prefab")]
        public static void CreateInventoryUiPrefab()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(InventoryPrefabPath));
            EnsureInventoryUiArtAssets();

            var tempCanvas = new GameObject("InventoryPrefabBuildCanvas");
            var canvasRect = tempCanvas.AddComponent<RectTransform>();
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = Vector2.zero;
            canvasRect.offsetMax = Vector2.zero;

            var controller = InventoryPanelController.BuildRuntimeUi(tempCanvas.transform);
            controller.gameObject.name = "InventoryPanelController";
            ApplyInventoryUiArt(controller.gameObject);
            AssignInventoryPrefabIcons(controller);
            PrefabUtility.SaveAsPrefabAsset(controller.gameObject, InventoryPrefabPath);
            UnityEngine.Object.DestroyImmediate(tempCanvas);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Tide Echo] Inventory UI prefab generated at: " + InventoryPrefabPath);
        }

        private static void AssignInventoryPrefabIcons(InventoryPanelController controller)
        {
            if (controller == null) return;

            controller.defaultItemIcon = LoadInteractionIcon("", "道具");
            controller.defaultToolIcon = LoadInteractionIcon("old_camera", "相机");
            controller.defaultClueIcon = LoadInteractionIcon("", "线索");
            controller.iconBindings = new[]
            {
                IconBinding("anchor_shell", "裂纹贝壳"),
                IconBinding("old_camera", "旧相机"),
                IconBinding("wataru_photo", "航的照片"),
                IconBinding("photo_negative", "暗房底片"),
                IconBinding("darkroom_note", "暗房便条"),
                IconBinding("dock_timetable", "候船亭时刻表"),
                IconBinding("wet_footprints", "潮湿脚印"),
                IconBinding("breakwater_lamp", "海堤旧灯柱"),
                IconBinding("clinic_notice", "诊所记录板"),
                IconBinding("patrol_notice", "巡逻告示"),
                IconBinding("shrine_gate", "神社参道入口"),
                IconBinding("lighthouse_blockade", "灯塔封锁线"),
                IconBinding("tide_gauge", "潮位尺"),
                IconBinding("warehouse_mark", "旧仓库门缝"),
                IconBinding("developer_tray", "显影药水槽"),
                IconBinding("drying_photos", "照片晾架"),
                IconBinding("medicine_cabinet", "诊所药柜"),
                IconBinding("water_basin", "手水舍水盘"),
            };
        }

        private static void EnsureInventoryUiArtAssets()
        {
            Directory.CreateDirectory(InventoryUiArtRoot);
            CreateInventoryUiSprite("inventory_panel_frame", 256, 256, 28, UiArtStyle.Panel);
            CreateInventoryUiSprite("inventory_inner_panel", 192, 192, 22, UiArtStyle.InnerPanel);
            CreateInventoryUiSprite("inventory_header_plate", 256, 72, 18, UiArtStyle.Header);
            CreateInventoryUiSprite("inventory_tab_button", 192, 64, 16, UiArtStyle.Tab);
            CreateInventoryUiSprite("inventory_item_slot", 128, 128, 18, UiArtStyle.Slot);
            CreateInventoryUiSprite("inventory_action_button", 160, 64, 16, UiArtStyle.ActionButton);
            CreateInventoryUiSprite("inventory_scroll_track", 32, 160, 10, UiArtStyle.ScrollTrack);
            CreateInventoryUiSprite("inventory_scroll_handle", 32, 96, 10, UiArtStyle.ScrollHandle);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private enum UiArtStyle
        {
            Panel,
            InnerPanel,
            Header,
            Tab,
            Slot,
            ActionButton,
            ScrollTrack,
            ScrollHandle
        }

        private static void CreateInventoryUiSprite(string name, int width, int height, int border, UiArtStyle style)
        {
            string texturePath = InventoryUiArtRoot + "/" + name + ".png";
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    texture.SetPixel(x, y, SampleInventoryUiPixel(style, x, y, width, height));
                }
            }

            texture.Apply();
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spriteBorder = new Vector4(border, border, border, border);
                importer.SaveAndReimport();
            }
        }

        private static Color SampleInventoryUiPixel(UiArtStyle style, int x, int y, int width, int height)
        {
            float u = width <= 1 ? 0f : x / (float)(width - 1);
            float v = height <= 1 ? 0f : y / (float)(height - 1);
            float edge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y));
            float edgeBand = Mathf.Clamp01(edge / Mathf.Max(8f, Mathf.Min(width, height) * 0.08f));
            float noise = (((x * 19 + y * 31 + x * y * 5) & 31) - 15) / 255f;

            Color deep = new Color(0.62f, 0.80f, 0.82f, 0.92f);
            Color glass = new Color(0.82f, 0.94f, 0.92f, 0.90f);
            Color cyan = new Color(0.36f, 0.78f, 0.86f, 0.92f);
            Color seafoam = new Color(0.90f, 0.99f, 0.94f, 0.96f);
            Color brass = new Color(0.77f, 0.60f, 0.34f, 0.92f);
            Color ink = new Color(0.055f, 0.160f, 0.185f, 0.95f);

            Color fill = Color.Lerp(deep, glass, 0.35f + 0.25f * v);
            Color border = Color.Lerp(cyan, brass, 0.28f);

            switch (style)
            {
                case UiArtStyle.Panel:
                    fill = Color.Lerp(new Color(0.70f, 0.88f, 0.89f, 0.92f), new Color(0.90f, 0.98f, 0.94f, 0.94f), 0.35f + 0.30f * v);
                    border = Color.Lerp(cyan, brass, 0.24f);
                    break;
                case UiArtStyle.InnerPanel:
                    fill = Color.Lerp(new Color(0.78f, 0.91f, 0.90f, 0.88f), new Color(0.93f, 0.99f, 0.96f, 0.88f), 0.35f + 0.20f * v);
                    border = new Color(0.38f, 0.72f, 0.78f, 0.66f);
                    break;
                case UiArtStyle.Header:
                    fill = Color.Lerp(new Color(0.82f, 0.94f, 0.92f, 0.96f), new Color(0.96f, 1.00f, 0.96f, 0.96f), u);
                    border = Color.Lerp(brass, cyan, 0.45f);
                    break;
                case UiArtStyle.Tab:
                    fill = Color.Lerp(new Color(0.70f, 0.86f, 0.87f, 0.96f), new Color(0.93f, 0.99f, 0.94f, 0.96f), 0.30f + 0.35f * v);
                    border = new Color(0.38f, 0.74f, 0.78f, 0.82f);
                    break;
                case UiArtStyle.Slot:
                    fill = Color.Lerp(new Color(0.78f, 0.91f, 0.88f, 0.94f), new Color(0.98f, 1.00f, 0.95f, 0.94f), 0.45f + 0.20f * v);
                    border = Color.Lerp(cyan, brass, 0.32f);
                    break;
                case UiArtStyle.ActionButton:
                    fill = Color.Lerp(new Color(0.78f, 0.88f, 0.68f, 0.96f), new Color(0.96f, 1.00f, 0.82f, 0.96f), 0.25f + 0.45f * v);
                    border = brass;
                    break;
                case UiArtStyle.ScrollTrack:
                    fill = new Color(0.68f, 0.84f, 0.84f, 0.78f);
                    border = new Color(0.30f, 0.68f, 0.74f, 0.58f);
                    break;
                case UiArtStyle.ScrollHandle:
                    fill = Color.Lerp(new Color(0.70f, 0.90f, 0.88f, 0.96f), seafoam, 0.40f + 0.20f * v);
                    border = new Color(0.82f, 0.68f, 0.42f, 0.92f);
                    break;
            }

            fill += new Color(noise, noise, noise, 0f);

            bool outerLine = edge < 2f;
            bool innerGlow = edge >= 3f && edge < 7f;
            bool waveLine = style != UiArtStyle.ActionButton && style != UiArtStyle.ScrollTrack && Mathf.Abs(Mathf.Sin((u * 7.0f + v * 2.4f) * Mathf.PI)) < 0.030f && v < 0.30f;
            bool cornerAccent = (u < 0.13f || u > 0.87f) && (v < 0.13f || v > 0.87f) && edge < 12f;

            Color c = fill;
            if (waveLine) c = Color.Lerp(c, cyan, 0.16f);
            if (innerGlow) c = Color.Lerp(c, border, 0.38f * (1f - edgeBand));
            if (cornerAccent) c = Color.Lerp(c, brass, 0.55f);
            if (style == UiArtStyle.Panel && v < 0.18f && edge > 14f) c = Color.Lerp(c, ink, 0.07f);
            if (outerLine) c = border;

            c.a *= Mathf.Clamp01(0.60f + edgeBand * 0.45f);
            if (style == UiArtStyle.ScrollHandle || style == UiArtStyle.ActionButton) c.a = Mathf.Max(c.a, 0.92f);
            return c;
        }

        private static void ApplyInventoryUiArt(GameObject controllerRoot)
        {
            if (controllerRoot == null) return;
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel"), "inventory_panel_frame");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Header"), "inventory_header_plate");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Tabs"), "inventory_inner_panel");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/ListPanel"), "inventory_inner_panel");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/DetailPanel"), "inventory_inner_panel");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Tabs/ItemsTab"), "inventory_tab_button");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Tabs/ToolsTab"), "inventory_tab_button");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Tabs/CluesTab"), "inventory_tab_button");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/Header/CloseButton"), "inventory_tab_button");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/DetailPanel/EquipButton"), "inventory_action_button");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/ListPanel/Viewport/ListRoot/InventoryRowPrefab"), "inventory_item_slot");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/ListPanel/VerticalScrollbar"), "inventory_scroll_track");
            ApplySlicedSprite(controllerRoot.transform.Find("InventoryPanel/ListPanel/VerticalScrollbar/SlidingArea/Handle"), "inventory_scroll_handle");
        }

        private static void ApplySlicedSprite(Transform target, string spriteName)
        {
            if (target == null) return;
            var image = target.GetComponent<Image>();
            if (image == null) return;

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(InventoryUiArtRoot + "/" + spriteName + ".png");
            if (sprite == null) return;

            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
        }

        private static InventoryPanelController.ItemIconBinding IconBinding(string id, string displayName)
        {
            return new InventoryPanelController.ItemIconBinding
            {
                itemId = id,
                icon = LoadInteractionIcon(id, displayName)
            };
        }

        [MenuItem("Tide Echo/UI/Create Prefab And Apply Inventory UI")]
        public static void CreateInventoryUiPrefabAndApplyToDemoScene()
        {
            CreateInventoryUiPrefab();

            string scenePath = Root + "/Scenes/Demo_TideEcho.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning("[Tide Echo] Demo scene was not found, prefab was created only: " + InventoryPrefabPath);
                return;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            ApplyInventoryUiToOpenScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Tide Echo] Inventory UI prefab applied to demo scene.");
        }

        public static void CreateInventoryUiPrefabAndApplyBatch()
        {
            CreateInventoryUiPrefabAndApplyToDemoScene();
        }

        private static void ApplyInventoryUiToOpenScene()
        {
            var canvas = GameObject.Find("Canvas");
            if (canvas == null)
            {
                Debug.LogWarning("[Tide Echo] Canvas was not found. Inventory UI was not applied.");
                return;
            }

            foreach (var controller in UnityEngine.Object.FindObjectsOfType<InventoryPanelController>(true))
            {
                UnityEngine.Object.DestroyImmediate(controller.gameObject);
            }

            foreach (var oldRoot in FindSceneObjectsNamed("InventoryPanel"))
            {
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            CreateReusableInventoryUi(canvas.transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        [MenuItem("Tide Echo/UI/Create Prefab And Apply Dialogue UI")]
        public static void CreateDialogueUiPrefabAndApplyToDemoScene()
        {
            CreateDialogueUiPrefab();

            string scenePath = Root + "/Scenes/Demo_TideEcho.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning("[Tide Echo] Demo scene was not found, prefab was created only: " + DialoguePrefabPath);
                return;
            }

            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            ApplyDialogueUiToOpenScene();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Tide Echo] Dialogue UI prefab applied to demo scene.");
        }

        private static void ApplyDialogueUiToOpenScene()
        {
            var canvas = GameObject.Find("Canvas");
            var managers = GameObject.Find("TideEchoGame");
            if (canvas == null || managers == null)
            {
                Debug.LogWarning("[Tide Echo] Canvas or TideEchoGame was not found. Dialogue UI was not applied.");
                return;
            }

            foreach (var oldRoot in FindSceneObjectsNamed("DialogueRoot"))
            {
                UnityEngine.Object.DestroyImmediate(oldRoot);
            }

            var oldViews = canvas.GetComponentsInChildren<ReusableDialogueView>(true);
            foreach (var view in oldViews)
            {
                if (view.gameObject == canvas)
                {
                    UnityEngine.Object.DestroyImmediate(view);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(view.gameObject);
                }
            }

            CreateDialogueUi(canvas.transform, canvas, managers);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        private static IEnumerable<GameObject> FindSceneObjectsNamed(string name)
        {
            var activeScene = SceneManager.GetActiveScene();
            return Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(go => go != null && go.name == name && go.scene == activeScene)
                .ToArray();
        }

        private static void CreateMap()
        {
            var tiles = EnsureChapterOneTiles();
            var grid = new GameObject("Tilemap_ChapterOne_Harbor");
            var gridComponent = grid.AddComponent<Grid>();
            gridComponent.cellSize = Vector3.one;

            var ground = CreateTilemapLayer(grid.transform, "Ground", -30, true);
            var roads = CreateTilemapLayer(grid.transform, "Roads", -25, true);
            var structures = CreateTilemapLayer(grid.transform, "Structures", -18, true);
            var detail = CreateTilemapLayer(grid.transform, "Details", -12, true);
            var collision = CreateTilemapLayer(grid.transform, "Collision_Air_Walls", -5, false);
            collision.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var collider = collision.gameObject.AddComponent<TilemapCollider2D>();
            collider.usedByComposite = true;
            collision.gameObject.AddComponent<CompositeCollider2D>();

            const int width = 72;
            const int height = 46;
            int minX = -36;
            int minY = -23;
            int maxX = minX + width - 1;
            int maxY = minY + height - 1;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    bool land = IsChapterOneLand(x, y);
                    bool beach = land && IsChapterOneBeach(x, y);
                    bool park = land && IsChapterOnePark(x, y);
                    ground.SetTile(new Vector3Int(x, y, 0), !land ? tiles.water : park ? tiles.grass : beach ? tiles.sand : tiles.stone);
                    if (!land) collision.SetTile(new Vector3Int(x, y, 0), tiles.collider);
                }
            }

            PaintCoastline(detail, collision, tiles, minX, minY, maxX, maxY);

            PaintRoad(roads, tiles.path, -24, -13, 25, -13, 2);
            PaintRoad(roads, tiles.path, -22, -3, 29, -3, 2);
            PaintRoad(roads, tiles.path, -10, 11, 27, 11, 2);
            PaintRoad(roads, tiles.path, -5, -14, -5, 12, 2);
            PaintRoad(roads, tiles.path, 8, -13, 8, 5, 2);
            PaintRoad(roads, tiles.path, 19, -4, 19, 17, 2);
            PaintRect(roads, tiles.path, -7, -6, 12, 4);
            PaintRect(roads, tiles.path, 15, 8, 24, 14);

            PaintRect(roads, tiles.wood, -32, -18, -8, -14);
            PaintRect(roads, tiles.wood, -18, -15, -14, -5);
            PaintRect(roads, tiles.wood, 23, -17, 30, -14);
            PaintRect(detail, tiles.seawall, -31, -13, -8, -13);
            PaintRect(detail, tiles.seawall, -13, -15, -13, -5);
            PaintRect(detail, tiles.seawall, 23, -13, 30, -13);

            PaintDistrict(structures, collision, tiles, -25, 3, -12, 11, tiles.wall, "Warehouse");
            PaintDistrict(structures, collision, tiles, 1, 4, 12, 11, tiles.roofBlue, "PhotoShop");
            PaintDistrict(structures, collision, tiles, 13, 4, 26, 12, tiles.roofRed, "ClinicBlock");
            PaintDistrict(structures, collision, tiles, 24, -8, 34, -1, tiles.wall, "HarborOffice");
            PaintRect(structures, tiles.wall, -3, 7, -1, 12);
            PaintRect(collision, tiles.collider, -3, 7, -1, 12);

            PaintRect(detail, tiles.grass, -35, 18, 35, 22);
            PaintRect(collision, tiles.collider, -35, 21, 35, 22);
            PaintRect(detail, tiles.grass, 31, -21, 35, 19);
            PaintRect(collision, tiles.collider, 34, -21, 35, 19);
            PaintRect(detail, tiles.water, -35, -22, 35, -20);
            PaintRect(collision, tiles.collider, -35, -22, 35, -20);
            PaintRect(collision, tiles.collider, -36, -23, -36, 22);
            PaintRect(collision, tiles.collider, 35, -23, 35, 22);

            PaintTreeBand(detail, collision, tiles, -33, 16, 32, 19);
            PaintTreeBand(detail, collision, tiles, 29, -6, 33, 15);
            PaintTreeBand(detail, collision, tiles, -33, -9, -28, 12);

            PaintRect(detail, tiles.sign, -15, -14, -13, -14);
            PaintRect(detail, tiles.sign, 7, 3, 9, 3);
            PaintRect(detail, tiles.sign, 19, 15, 21, 15);
            PaintRect(detail, tiles.lamp, -22, -14, -21, -14);
            PaintRect(detail, tiles.lamp, -9, -8, -8, -8);
            PaintRect(detail, tiles.lamp, 6, -8, 7, -8);
            PaintRect(detail, tiles.lamp, 18, 1, 19, 1);
            PaintRect(detail, tiles.lamp, 20, 14, 21, 14);
            PaintRect(detail, tiles.warning, 24, 16, 28, 18);
            PaintRect(collision, tiles.collider, 24, 16, 28, 18);

            _chapterOneMapBounds = new Bounds(Vector3.zero, new Vector3(width, height, 1f));
            CreateBoundaryWalls(_chapterOneMapBounds);
            // M1：碰撞改为由 Tile 决定（水面层 + 障碍层，实心 Polygons）。不再生成手写坐标的 NoWalk 方块。
            TideEchoMapCollisionTools.SplitCollisionLayers(grid.transform);
        }

        private sealed class ChapterOneTiles
        {
            public TileBase water;
            public TileBase sand;
            public TileBase stone;
            public TileBase path;
            public TileBase wood;
            public TileBase grass;
            public TileBase seawall;
            public TileBase roofBlue;
            public TileBase roofRed;
            public TileBase wall;
            public TileBase floor;
            public TileBase tree;
            public TileBase sign;
            public TileBase lamp;
            public TileBase warning;
            public TileBase collider;
        }

        private static Tilemap CreateTilemapLayer(Transform parent, string name, int sortingOrder, bool visible)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tilemap = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = visible;
            return tilemap;
        }

        private static ChapterOneTiles EnsureChapterOneTiles()
        {
            Directory.CreateDirectory(TileAssetRoot);
            return new ChapterOneTiles
            {
                water = EnsureTile("chapter1_region_water_v3", TileVisualStyle.Water, new Color(0.16f, 0.48f, 0.61f), new Color(0.26f, 0.66f, 0.75f)),
                sand = EnsureTile("chapter1_region_sand_v3", TileVisualStyle.Sand, new Color(0.66f, 0.59f, 0.42f), new Color(0.80f, 0.73f, 0.54f)),
                stone = EnsureTile("chapter1_region_stone_v3", TileVisualStyle.Stone, new Color(0.36f, 0.42f, 0.40f), new Color(0.49f, 0.55f, 0.52f)),
                path = EnsureTile("chapter1_region_path_v3", TileVisualStyle.Path, new Color(0.49f, 0.47f, 0.38f), new Color(0.62f, 0.59f, 0.47f)),
                wood = EnsureTile("chapter1_region_wood_v3", TileVisualStyle.Wood, new Color(0.40f, 0.25f, 0.16f), new Color(0.57f, 0.37f, 0.23f)),
                grass = EnsureTile("chapter1_region_grass_v3", TileVisualStyle.Grass, new Color(0.20f, 0.43f, 0.29f), new Color(0.31f, 0.57f, 0.39f)),
                seawall = EnsureTile("chapter1_region_seawall_v3", TileVisualStyle.Seawall, new Color(0.30f, 0.35f, 0.35f), new Color(0.51f, 0.57f, 0.56f)),
                roofBlue = EnsureTile("chapter1_region_roof_blue_v3", TileVisualStyle.Roof, new Color(0.10f, 0.27f, 0.39f), new Color(0.18f, 0.42f, 0.58f)),
                roofRed = EnsureTile("chapter1_region_roof_red_v3", TileVisualStyle.Roof, new Color(0.42f, 0.17f, 0.14f), new Color(0.64f, 0.29f, 0.22f)),
                wall = EnsureTile("chapter1_region_wall_v3", TileVisualStyle.Wall, new Color(0.48f, 0.43f, 0.36f), new Color(0.64f, 0.58f, 0.49f)),
                floor = EnsureTile("chapter1_region_floor_v3", TileVisualStyle.Floor, new Color(0.53f, 0.47f, 0.38f), new Color(0.66f, 0.59f, 0.48f)),
                tree = EnsureTile("chapter1_region_tree_v3", TileVisualStyle.Tree, new Color(0.13f, 0.32f, 0.21f), new Color(0.27f, 0.55f, 0.33f)),
                sign = EnsureTile("chapter1_region_sign_v3", TileVisualStyle.Prop, new Color(0.65f, 0.52f, 0.30f), new Color(0.86f, 0.72f, 0.38f)),
                lamp = EnsureTile("chapter1_region_lamp_v3", TileVisualStyle.Prop, new Color(0.66f, 0.64f, 0.50f), new Color(1.00f, 0.93f, 0.62f)),
                warning = EnsureTile("chapter1_region_warning_v3", TileVisualStyle.Prop, new Color(0.52f, 0.36f, 0.16f), new Color(0.96f, 0.72f, 0.26f)),
                collider = EnsureTile("chapter1_region_collider_v3", TileVisualStyle.Transparent, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f)),
            };
        }

        private enum TileVisualStyle
        {
            Water,
            Sand,
            Stone,
            Path,
            Wood,
            Grass,
            Seawall,
            Roof,
            Wall,
            Floor,
            Tree,
            Prop,
            Transparent
        }

        private static TileBase EnsureTile(string name, TileVisualStyle style, Color baseColor, Color accentColor)
        {
            string texturePath = TileAssetRoot + "/" + name + ".png";
            string tilePath = TileAssetRoot + "/" + name + ".asset";
            if (!File.Exists(texturePath))
            {
                var texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        texture.SetPixel(x, y, SampleTilePixel(style, x, y, baseColor, accentColor));
                    }
                }
                texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(texturePath);
                var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 32f;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
            }

            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
                tile.colliderType = Tile.ColliderType.Grid;
                AssetDatabase.CreateAsset(tile, tilePath);
            }
            return tile;
        }

        private static Color SampleTilePixel(TileVisualStyle style, int x, int y, Color baseColor, Color accentColor)
        {
            if (style == TileVisualStyle.Transparent) return new Color(0f, 0f, 0f, 0f);

            float noise = (((x * 17 + y * 29 + x * y * 3) & 15) - 7) / 255f;
            Color c = baseColor + new Color(noise, noise, noise, 0f);

            switch (style)
            {
                case TileVisualStyle.Water:
                    if ((y + x / 4) % 13 == 0) c = Color.Lerp(c, accentColor, 0.45f);
                    break;
                case TileVisualStyle.Sand:
                    if ((x * 3 + y * 5) % 19 == 0) c = Color.Lerp(c, accentColor, 0.30f);
                    break;
                case TileVisualStyle.Stone:
                case TileVisualStyle.Path:
                case TileVisualStyle.Floor:
                    if (x % 16 == 0 || y % 16 == 0) c = Color.Lerp(c, accentColor, 0.18f);
                    if ((x + y) % 17 == 0) c = Color.Lerp(c, accentColor, 0.12f);
                    break;
                case TileVisualStyle.Wood:
                    if (y % 8 == 0) c = Color.Lerp(c, accentColor, 0.28f);
                    if ((x + y * 2) % 23 == 0) c = Color.Lerp(c, accentColor, 0.18f);
                    break;
                case TileVisualStyle.Grass:
                case TileVisualStyle.Tree:
                    if ((x * 5 + y * 7) % 11 == 0) c = Color.Lerp(c, accentColor, 0.35f);
                    break;
                case TileVisualStyle.Seawall:
                case TileVisualStyle.Wall:
                    if (x % 16 == 0 || y % 12 == 0) c = Color.Lerp(c, accentColor, 0.25f);
                    break;
                case TileVisualStyle.Roof:
                    if (y % 6 == 0) c = Color.Lerp(c, accentColor, 0.35f);
                    break;
                case TileVisualStyle.Prop:
                    if (x > 7 && x < 24 && y > 7 && y < 24) c = accentColor;
                    break;
            }

            c.a = 1f;
            return c;
        }

        private static void PaintRect(Tilemap tilemap, TileBase tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    tilemap.SetTile(new Vector3Int(x, y, 0), tile);
        }

        private static bool IsChapterOneLand(int x, int y)
        {
            if (x >= -27 && x <= 31 && y >= -17 && y <= 18) return true;
            if (x >= -18 && x <= 34 && y >= -10 && y <= 15) return true;
            if (x >= -8 && x <= 27 && y >= -20 && y <= -14) return true;
            if (x >= -34 && x <= -8 && y >= -18 && y <= -13) return true;
            if (x >= -18 && x <= -13 && y >= -18 && y <= -5) return true;
            if (x >= 23 && x <= 30 && y >= -20 && y <= -14) return true;
            return false;
        }

        private static bool IsChapterOneBeach(int x, int y)
        {
            if (y <= -12) return true;
            if (x <= -20) return true;
            if (x >= 27 && y <= -2) return true;
            return false;
        }

        private static bool IsChapterOnePark(int x, int y)
        {
            if (y >= 15) return true;
            if (x >= 29 && y >= -1) return true;
            if (x <= -29 && y >= 5) return true;
            return false;
        }

        private static void PaintRoad(Tilemap tilemap, TileBase tile, int x0, int y0, int x1, int y1, int halfWidth)
        {
            int dx = System.Math.Sign(x1 - x0);
            int dy = System.Math.Sign(y1 - y0);
            int x = x0;
            int y = y0;

            while (true)
            {
                PaintRect(tilemap, tile, x - halfWidth, y - halfWidth, x + halfWidth, y + halfWidth);
                if (x == x1 && y == y1) break;
                if (x != x1) x += dx;
                if (y != y1) y += dy;
            }
        }

        private static void PaintCoastline(Tilemap detail, Tilemap collision, ChapterOneTiles tiles, int minX, int minY, int maxX, int maxY)
        {
            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (!IsChapterOneLand(x, y)) continue;

                    bool touchesWater =
                        !IsChapterOneLand(x + 1, y) ||
                        !IsChapterOneLand(x - 1, y) ||
                        !IsChapterOneLand(x, y + 1) ||
                        !IsChapterOneLand(x, y - 1);

                    if (touchesWater)
                    {
                        detail.SetTile(new Vector3Int(x, y, 0), tiles.seawall);
                    }
                }
            }
        }

        private static void PaintTrees(Tilemap detail, Tilemap collision, ChapterOneTiles tiles, IEnumerable<Vector2Int> positions)
        {
            foreach (var p in positions)
            {
                PaintRect(detail, tiles.tree, p.x, p.y, p.x + 1, p.y + 1);
                PaintRect(collision, tiles.collider, p.x, p.y, p.x + 1, p.y + 1);
            }
        }

        private static void PaintTreeBand(Tilemap detail, Tilemap collision, ChapterOneTiles tiles, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x += 2)
            {
                for (int y = y0; y <= y1; y += 2)
                {
                    PaintRect(detail, tiles.tree, x, y, x + 1, y + 1);
                    PaintRect(collision, tiles.collider, x, y, x + 1, y + 1);
                }
            }
        }

        private static void PaintDistrict(Tilemap structures, Tilemap collision, ChapterOneTiles tiles, int x0, int y0, int x1, int y1, TileBase roof, string label)
        {
            PaintRect(structures, tiles.floor, x0, y0, x1, y1);
            PaintRect(structures, tiles.wall, x0, y0, x1, y0);
            PaintRect(structures, tiles.wall, x0, y0, x0, y1);
            PaintRect(structures, tiles.wall, x1, y0, x1, y1);
            PaintRect(structures, roof, x0, y1 - 2, x1, y1);
            PaintRect(collision, tiles.collider, x0, y0, x1, y1);

            int doorX = Mathf.RoundToInt((x0 + x1) * 0.5f);
            for (int x = doorX - 1; x <= doorX + 1; x++)
            {
                structures.SetTile(new Vector3Int(x, y0, 0), tiles.floor);
                collision.SetTile(new Vector3Int(x, y0, 0), null);
                collision.SetTile(new Vector3Int(x, y0 - 1, 0), null);
            }

            if (!string.IsNullOrEmpty(label))
            {
                for (int x = x0 + 2; x <= x1 - 2; x += 3)
                {
                    structures.SetTile(new Vector3Int(x, y1 - 1, 0), roof);
                }
            }
        }

        private static void PaintBuilding(Tilemap detail, Tilemap collision, ChapterOneTiles tiles, int x0, int y0, int x1, int y1, TileBase roof)
        {
            PaintRect(detail, tiles.wall, x0, y0, x1, y0);
            PaintRect(detail, tiles.wall, x0, y0, x0, y1);
            PaintRect(detail, tiles.wall, x1, y0, x1, y1);
            PaintRect(detail, roof, x0, y1 - 1, x1, y1);
            PaintRect(collision, tiles.collider, x0, y0, x1, y1);

            int doorX = Mathf.RoundToInt((x0 + x1) * 0.5f);
            detail.SetTile(new Vector3Int(doorX, y0, 0), null);
            collision.SetTile(new Vector3Int(doorX, y0, 0), null);
        }

        private static void CreateBoundaryWallsFromSprite(GameObject map, SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null)
            {
                CreateBoundaryWalls(new Bounds(Vector3.zero, new Vector3(14f, 10f, 1f)));
                return;
            }

            Bounds bounds = sr.bounds;
            CreateBoundaryWalls(bounds);
        }

        private static void CreateBoundaryWalls(Bounds bounds)
        {
            var parent = new GameObject("World_Boundary_Air_Walls");

            float thickness = 1.0f;
            float extraPadding = 0.15f;
            float left = bounds.min.x - extraPadding;
            float right = bounds.max.x + extraPadding;
            float bottom = bounds.min.y - extraPadding;
            float top = bounds.max.y + extraPadding;
            float width = right - left;
            float height = top - bottom;

            CreateWall(parent.transform, "Wall_Top", new Vector2(bounds.center.x, top + thickness * 0.5f), new Vector2(width + thickness * 2f, thickness));
            CreateWall(parent.transform, "Wall_Bottom", new Vector2(bounds.center.x, bottom - thickness * 0.5f), new Vector2(width + thickness * 2f, thickness));
            CreateWall(parent.transform, "Wall_Left", new Vector2(left - thickness * 0.5f, bounds.center.y), new Vector2(thickness, height + thickness * 2f));
            CreateWall(parent.transform, "Wall_Right", new Vector2(right + thickness * 0.5f, bounds.center.y), new Vector2(thickness, height + thickness * 2f));
        }

        private static void CreateWall(Transform parent, string name, Vector2 center, Vector2 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.position = new Vector3(center.x, center.y, 0f);
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = size;

            // A transparent renderer is not needed; keep walls invisible.
            // If you need to debug, add a SpriteRenderer or use Gizmos.
        }

        private static void CreateHarborNavigationBlockers(Bounds mapBounds)
        {
            var parent = new GameObject("World_Navigation_Blockers");

            // World-space rectangles for non-walkable sea, rooftops, tree lines, and closed map exits.
            CreateWall(parent.transform, "NoWalk_Left_Open_Sea", new Vector2(-32f, -0.5f), new Vector2(8f, 45f));
            CreateWall(parent.transform, "NoWalk_Left_Lower_Water", new Vector2(-20f, -20.5f), new Vector2(30f, 5f));
            CreateWall(parent.transform, "NoWalk_Bottom_Open_Water", new Vector2(0f, -21.5f), new Vector2(mapBounds.size.x - 2f, 3f));
            CreateWall(parent.transform, "NoWalk_Right_Edge_Water", new Vector2(35f, -1f), new Vector2(2f, 42f));
            CreateWall(parent.transform, "NoWalk_Top_Trees_And_Walls", new Vector2(0f, 21.5f), new Vector2(mapBounds.size.x - 2f, 3f));
            CreateWall(parent.transform, "NoWalk_Left_Tree_Line", new Vector2(-31f, 2f), new Vector2(6f, 22f));
            CreateWall(parent.transform, "NoWalk_Right_Tree_Line", new Vector2(32f, 4.5f), new Vector2(5f, 21f));
            CreateWall(parent.transform, "NoWalk_HarborOffice_Block", new Vector2(29f, -4.5f), new Vector2(10f, 7f));
            CreateWall(parent.transform, "NoWalk_Warehouse_Back", new Vector2(-18.5f, 9.2f), new Vector2(13f, 4.5f));
            CreateWall(parent.transform, "NoWalk_PhotoShop_Roof", new Vector2(6.5f, 7f), new Vector2(11f, 6f));
            CreateWall(parent.transform, "NoWalk_Clinic_Roof", new Vector2(19.5f, 6.8f), new Vector2(13f, 5.5f));
            CreateWall(parent.transform, "NoWalk_Lighthouse_Blockade", new Vector2(26f, 17f), new Vector2(5f, 2f));
        }

        private static void CreateMapBlocker(Transform parent, Bounds mapBounds, string name, float leftPx, float topPx, float rightPx, float bottomPx)
        {
            const float mapPixelWidth = 1672f;
            const float mapPixelHeight = 941f;

            float xMin = Mathf.Lerp(mapBounds.min.x, mapBounds.max.x, leftPx / mapPixelWidth);
            float xMax = Mathf.Lerp(mapBounds.min.x, mapBounds.max.x, rightPx / mapPixelWidth);
            float yMax = Mathf.Lerp(mapBounds.max.y, mapBounds.min.y, topPx / mapPixelHeight);
            float yMin = Mathf.Lerp(mapBounds.max.y, mapBounds.min.y, bottomPx / mapPixelHeight);

            CreateWall(parent, name, new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f), new Vector2(xMax - xMin, yMax - yMin));
        }

        private static GameObject CreatePlayer(GameObject managers)
        {
            var root = new GameObject("Player_Sumito");
            root.transform.position = new Vector3(-24f, -13.5f, 0f);

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = root.AddComponent<CapsuleCollider2D>();
            col.size = new Vector2(0.55f, 0.85f);
            col.offset = new Vector2(0, -0.1f);

            var sprite = new GameObject("Sprite");
            sprite.transform.SetParent(root.transform, false);
            var spriteRenderer = sprite.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = 20;

            var animator = root.AddComponent<CompositeCharacterAnimator>();
            animator.mainRenderer = spriteRenderer;
            animator.lowerRenderer = spriteRenderer;
            BuildCharacterFrameSets(animator, "sumito_kaibara");

            var tool = root.AddComponent<PlayerToolController>();
            tool.equippedTool = ToolType.None;
            root.AddComponent<WalkableGuard>().bodyCollider = col;
            var controller = root.AddComponent<PlayerController2D>();
            controller.characterAnimator = animator;
            controller.toolController = tool;
            controller.interactableMask = LayerMask.GetMask("Default");
            var cinematicActor = root.AddComponent<ReusableCinematicActor>();
            cinematicActor.actorId = "player";
            var bridge = root.AddComponent<TideEchoCinematicActorBridge>();
            bridge.animator = animator;

            managers.GetComponent<TimeLoopManager>().player = root.transform;
            managers.GetComponent<TimeLoopManager>().dockSpawnPosition = root.transform.position;

            return root;
        }

        private static void BuildCharacterFrameSets(CompositeCharacterAnimator animator, string characterId)
        {
            animator.actionSets = BuildFrameSets(Root + "/Art/CharacterFullBody/" + characterId);
            if (animator.actionSets == null || animator.actionSets.Length == 0)
                animator.actionSets = BuildFrameSets(Root + "/Art/Characters/" + characterId + "/full");
            if (animator.actionSets == null || animator.actionSets.Length == 0)
                animator.actionSets = BuildFrameSets(Root + "/Art/Characters/" + characterId + "/body");
            if (animator.actionSets == null || animator.actionSets.Length == 0)
                animator.actionSets = BuildFrameSets(Root + "/Art/Characters/" + characterId + "/lower");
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
                string action = Path.GetFileName(actionDir);
                var actionSet = new ActionSpriteSet { action = NormalizeActionName(action) };
                var directions = new List<DirectionalSpriteFrames>();

                foreach (string directionDir in Directory.GetDirectories(actionDir))
                {
                    string dName = Path.GetFileName(directionDir).ToLowerInvariant();
                    if (!TryParseDirection(dName, out Direction4 dir)) continue;

                    var sprites = Directory.GetFiles(directionDir, "*.png")
                        .OrderBy(p => p)
                        .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(ToAssetPath(p)))
                        .Where(s => s != null)
                        .ToArray();

                    if (sprites.Length > 0)
                    {
                        directions.Add(new DirectionalSpriteFrames { direction = dir, frames = sprites });
                    }
                }

                actionSet.directions = directions.ToArray();
                result.Add(actionSet);
            }

            return result.ToArray();
        }

        private static string PickDefaultAction(ActionSpriteSet[] sets, params string[] preferred)
        {
            if (sets == null || sets.Length == 0) return "";

            foreach (string action in preferred)
            {
                var match = sets.FirstOrDefault(s => s != null && string.Equals(s.action, action, System.StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.action;
            }

            return sets[0] != null ? sets[0].action : "";
        }

        private static string NormalizeActionName(string action)
        {
            // The generated art may use simple action folder names.
            // PlayerToolController uses these names. If some are absent, CompositeCharacterAnimator falls back to neutral.
            return action.ToLowerInvariant();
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

        private static void CreateInteractables()
        {
            CreatePoint("裂纹贝壳", new Vector3(-24f, -15.5f, 0), "GET_SHELL", "anchor_shell",
                "获得锚点：裂纹贝壳。它会在回溯后保留微弱触感。");

            CreatePoint("候船亭时刻表", new Vector3(-16f, -8.5f, 0), "DOCK_LOOK_AROUND", "dock_timetable",
                "候船亭时刻表停在 16:20，和底片日期相同。");

            CreatePoint("潮湿脚印", new Vector3(-5f, -9.5f, 0), "HARBOR_WET_FOOTPRINTS", "wet_footprints",
                "线索：退潮后仍然潮湿的脚印，从码头通向照相馆。");

            CreatePoint("海堤旧灯柱", new Vector3(-22f, -2.5f, 0), "BREAKWATER_LAMP", "breakwater_lamp",
                "线索：航的照片背景里出现过这盏旧灯。");

            CreatePoint("潮位尺", new Vector3(-12f, -12.2f, 0), "TIDE_GAUGE", "tide_gauge",
                "线索：潮位尺读数和实际海面高度对不上。");

            CreatePoint("旧仓库门缝", new Vector3(-20f, 3.0f, 0), "WAREHOUSE_DOOR", "warehouse_mark",
                "线索：旧仓库门缝里有未干的显影液痕迹。");

            CreatePoint("照相馆门口", new Vector3(7f, 2.2f, 0), "S00_02_PHOTO_SHOP", "",
                "关键句：下一次，先去照相馆暗房。");

            CreatePoint("航的照片", new Vector3(5.4f, 0.8f, 0), "S00_03_WATARU_PHOTO", "wataru_photo",
                "证据：航的照片。日期是昨天，照片里却站着三年前失踪的人。");

            CreatePoint("旧相机", new Vector3(8.9f, 0.8f, 0), "CAMERA_TUTORIAL", "old_camera",
                "获得道具：旧相机。按 3 手动装备后可拍摄回声残留。");

            CreatePoint("暗房底片", new Vector3(10.7f, 0.2f, 0), "S00_04_DARKROOM_NEGATIVE", "photo_negative",
                "证据：异常底片。编号、日期和照片内容互相矛盾。");

            CreatePoint("暗房便条", new Vector3(11.5f, 2.3f, 0), "S00_05_DARKROOM_NOTE", "darkroom_note",
                "便条：潮钟响起前，别让相机对准海面。");

            CreatePoint("显影药水槽", new Vector3(9.8f, -1.2f, 0), "DEVELOPER_TRAY", "developer_tray",
                "线索：显影液表面浮着像钟摆一样的白线。");

            CreatePoint("照片晾架", new Vector3(4.4f, 2.6f, 0), "PHOTO_DRYING_RACK", "drying_photos",
                "线索：晾架上有三张尚未显影完全的海堤照片。");

            CreatePoint("诊所门前记录板", new Vector3(-16f, 3.2f, 0), "CLINIC_NOTICE", "clinic_notice",
                "线索：诊所记录板上有航三年前失踪当晚的急诊涂改痕迹。");

            CreatePoint("诊所药柜", new Vector3(-12.2f, 1.8f, 0), "CLINIC_MEDICINE_CABINET", "medicine_cabinet",
                "线索：药柜少了一卷绷带，登记时间也是 16:20。");

            CreatePoint("巡逻告示", new Vector3(19.8f, 14.4f, 0), "KUGA_PATROL_NOTICE", "patrol_notice",
                "线索：灯塔封锁线每天 17:00 前会换岗。");

            CreatePoint("神社参道入口", new Vector3(12f, 12.4f, 0), "SHRINE_APPROACH_LOCKED", "shrine_gate",
                "线索：神社参道被临时封锁，挂着潮祭前夜的绳结。");

            CreatePoint("手水舍水盘", new Vector3(15.2f, 10.8f, 0), "SHRINE_WATER_BASIN", "water_basin",
                "线索：水盘倒映出灯塔，而不是现在的天空。");

            CreatePoint("灯塔封锁线", new Vector3(26f, 15.2f, 0), "LIGHTHOUSE_BLOCKADE", "lighthouse_blockade",
                "目标：寻找通往灯塔的钥匙或绕行路线。");

            CreatePoint("手动回溯测试点", new Vector3(-3f, 12.3f, 0), "REWIND_TEST", "",
                "测试回溯：潮钟归零，时间回到码头。");
        }

        private static void CreatePoint(string name, Vector3 position, string nodeId, string evidenceId, string note)
        {
            var go = new GameObject("Interactable_" + name);
            go.transform.position = position;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.6f;

            var point = go.AddComponent<InvestigationPoint>();
            point.displayName = name;
            point.dialogueNodeId = nodeId;
            point.evidenceId = evidenceId;
            point.notebookEntry = note;
            point.iconSprite = LoadInteractionIcon(evidenceId, name);
            point.showIcon = true;
            point.iconScale = 0.22f;
            point.hintLocalOffset = new Vector3(0f, 0.42f, 0f);
        }

        private static Sprite LoadInteractionIcon(string evidenceId, string displayName)
        {
            string path = "";
            if (evidenceId == "anchor_shell" || displayName.Contains("贝壳"))
                path = Root + "/Art/Props/game_item_icon_set/game_item_icon_set_09_square.png";
            else if (evidenceId == "old_camera" || displayName.Contains("相机"))
                path = Root + "/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_06_square.png";
            else if (evidenceId == "wataru_photo" || displayName.Contains("照片"))
                path = Root + "/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_17_square.png";
            else if (evidenceId == "photo_negative" || displayName.Contains("底片"))
                path = Root + "/Art/Props/game_item_icon_set/game_item_icon_set_10_square.png";
            else if (evidenceId == "darkroom_note" || displayName.Contains("便条"))
                path = Root + "/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_18_square.png";
            else if (displayName.Contains("回溯"))
                path = Root + "/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_12_square.png";
            else
                return null;

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static GameObject CreateInteractionHint(Transform parent, Vector3 localPosition, int sortingOrder)
        {
            var hint = new GameObject("InteractionAuraVfx");
            hint.transform.SetParent(parent, false);
            hint.transform.localPosition = Vector3.zero;
            hint.transform.localScale = Vector3.one * 0.42f;

            var renderer = hint.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.color = new Color(0.55f, 0.94f, 1f, 0.28f);

            var vfx = hint.AddComponent<InteractionHintVfx>();
            vfx.useLegacyFrames = false;
            vfx.sortingOrderBase = sortingOrder;
            vfx.bobAmplitude = 0.018f;
            vfx.pulseAlphaMin = 0.16f;
            vfx.pulseAlphaMax = 0.36f;

            return hint;
        }

        private static Sprite[] LoadVfxFrames(string folderPath, string nameMustContain)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return new Sprite[0];

            return Directory.GetFiles(folderPath, "*.png")
                .Where(p => string.IsNullOrEmpty(nameMustContain) || Path.GetFileNameWithoutExtension(p).Contains(nameMustContain))
                .OrderBy(p => p)
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(ToAssetPath(p)))
                .Where(s => s != null)
                .ToArray();
        }


        private static void CreateAllCharacterNpcs()
        {
            CreateNpc("七濑璃", "ruri_nanase", new Vector3(6.6f, 2.8f, 0), "S00_02_PHOTO_SHOP");
            CreateNpc("久我莲司", "renji_kuga", new Vector3(18.4f, 13.3f, 0), "RENJI_PATROL");
            CreateNpc("白石凪", "nagi_shiraishi", new Vector3(-15.2f, 2.0f, 0), "NAGI_CLINIC");
            CreateNpc("御堂真砂", "masago_mido", new Vector3(10.7f, 11.2f, 0), "MASAGO_SHRINE");
            CreateNpc("七濑航的回声", "wataru_nanase", new Vector3(-22.4f, -1.2f, 0), "WATARU_ECHO");
        }

        private static void CreateNpcSpawnManager()
        {
            var existing = GameObject.Find("NpcSpawnManager");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            var go = new GameObject("NpcSpawnManager");
            var manager = go.AddComponent<NpcSpawnManager>();
            manager.database = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcSpawnDatabasePath);
            manager.spawnOnStart = true;
            manager.removeSceneAuthoredNpcs = true;
        }

        private static void CreateNpc(string displayName, string characterId, Vector3 position, string dialogueNode)
        {
            var go = new GameObject("NPC_" + displayName);
            go.transform.position = position;
            go.transform.localScale = Vector3.one;

            var sprite = new GameObject("Sprite");
            sprite.transform.SetParent(go.transform, false);
            var spriteRenderer = sprite.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = 18;

            var animator = go.AddComponent<CompositeCharacterAnimator>();
            animator.mainRenderer = spriteRenderer;
            animator.lowerRenderer = spriteRenderer;
            BuildCharacterFrameSets(animator, characterId);
            var cinematicActor = go.AddComponent<ReusableCinematicActor>();
            cinematicActor.actorId = characterId;
            var bridge = go.AddComponent<TideEchoCinematicActorBridge>();
            bridge.animator = animator;

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.75f;

            var point = go.AddComponent<InvestigationPoint>();
            point.displayName = displayName;
            point.dialogueNodeId = dialogueNode;
            point.evidenceId = "";
            point.notebookEntry = "与 " + displayName + " 对话。";
            point.showIcon = false;
            point.hintLocalOffset = new Vector3(0f, 1.05f, 0f);
            point.hideHintAfterInteract = false;
        }

        private static void CreateCanvas(GameObject managers)
        {
            var eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();

            var hudPanel = CreatePanel(canvasGo.transform, "HUD", new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -20), new Vector2(520, 180));
            var loopText = CreateText(hudPanel.transform, "LoopText", "Loop: 0", new Vector2(0, 1), new Vector2(10, -10), new Vector2(500, 26));
            var tideText = CreateText(hudPanel.transform, "TideText", "潮痕: 0", new Vector2(0, 1), new Vector2(10, -40), new Vector2(500, 26));
            var trustText = CreateText(hudPanel.transform, "TrustText", "璃信任: 0", new Vector2(0, 1), new Vector2(10, -70), new Vector2(500, 26));
            var anchorText = CreateText(hudPanel.transform, "AnchorText", "锚点: 0/5", new Vector2(0, 1), new Vector2(10, -100), new Vector2(500, 26));
            var toolText = CreateText(hudPanel.transform, "ToolText", "装备: 空手", new Vector2(0, 1), new Vector2(10, -130), new Vector2(500, 26));

            var bottomPanel = CreatePanel(canvasGo.transform, "BottomInfo", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 75), new Vector2(1100, 120));
            var locText = CreateText(bottomPanel.transform, "LocationText", "8月12日 16:20 | 星见岛码头", new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(1050, 32));
            var noteText = CreateText(bottomPanel.transform, "NotebookText", "回溯笔记: 暂无记录", new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(1050, 32));

            var toastText = CreateText(canvasGo.transform, "ToastText", "", new Vector2(0.5f, 0.82f), new Vector2(0, 0), new Vector2(900, 42));
            toastText.alignment = TextAnchor.MiddleCenter;
            toastText.gameObject.SetActive(false);

            var dialogueView = CreateDialogueUi(canvasGo.transform, canvasGo, managers);
            CreateReusableInventoryUi(canvasGo.transform);

            var hud = managers.GetComponent<HUDController>();
            hud.loopText = loopText;
            hud.tideText = tideText;
            hud.trustText = trustText;
            hud.anchorText = anchorText;
            hud.locationText = locText;
            hud.toolText = toolText;
            hud.notebookText = noteText;
            hud.toastText = toastText;

            managers.GetComponent<DialogueManager>().view = dialogueView;
        }

        private static InventoryPanelController CreateReusableInventoryUi(Transform canvasTransform)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InventoryPrefabPath);
            if (prefab != null)
            {
                var instance = PrefabUtility.InstantiatePrefab(prefab, canvasTransform) as GameObject;
                if (instance != null)
                {
                    instance.name = "InventoryPanelController";
                    var rect = instance.GetComponent<RectTransform>();
                    if (rect != null)
                    {
                        rect.anchorMin = Vector2.zero;
                        rect.anchorMax = Vector2.one;
                        rect.pivot = new Vector2(0.5f, 0.5f);
                        rect.offsetMin = Vector2.zero;
                        rect.offsetMax = Vector2.zero;
                    }

                    var controller = instance.GetComponent<InventoryPanelController>();
                    if (controller != null) return controller;
                }
            }

            return InventoryPanelController.BuildRuntimeUi(canvasTransform);
        }

        private static InventoryPanelController CreateInventoryUi(Transform canvasTransform)
        {
            var root = CreatePanel(canvasTransform, "InventoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 720));
            var rootImage = root.GetComponent<Image>();
            rootImage.color = new Color(0.012f, 0.031f, 0.047f, 0.97f);
            AddShadow(rootImage, new Color(0f, 0.01f, 0.02f, 0.62f), new Vector2(0, -12));
            AddOutline(rootImage, new Color(0.30f, 0.73f, 0.86f, 0.42f), new Vector2(2, 2));

            var header = CreatePanel(root.transform, "Header", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(1180, 78));
            header.GetComponent<Image>().color = new Color(0.028f, 0.096f, 0.115f, 0.98f);

            var title = CreateText(header.transform, "Title", "道具", new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(260, 42));
            title.fontSize = 30;
            title.fontStyle = FontStyle.Bold;

            var equipped = CreateText(header.transform, "Equipped", "当前装备: 空手", new Vector2(1, 0.5f), new Vector2(-250, 0), new Vector2(210, 32));
            equipped.fontSize = 20;
            equipped.alignment = TextAnchor.MiddleRight;
            equipped.color = new Color(0.82f, 0.94f, 0.92f, 1f);

            var close = CreateButton(header.transform, "CloseButton", "关闭", new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(120, 42));
            StyleDialogueButton(close, new Color(0.065f, 0.17f, 0.19f, 0.98f), new Color(0.18f, 0.39f, 0.42f, 1f));

            var tabs = CreatePanel(root.transform, "Tabs", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -104), new Vector2(260, 170));
            tabs.GetComponent<Image>().color = new Color(0.026f, 0.064f, 0.082f, 0.93f);
            AddOutline(tabs.GetComponent<Image>(), new Color(0.47f, 0.74f, 0.78f, 0.22f), new Vector2(1, 1));

            var itemsTab = CreateButton(tabs.transform, "ItemsTab", "道具", new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(220, 42));
            var toolsTab = CreateButton(tabs.transform, "ToolsTab", "装备", new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(220, 42));
            var cluesTab = CreateButton(tabs.transform, "CluesTab", "线索", new Vector2(0.5f, 1), new Vector2(0, -114), new Vector2(220, 42));

            var listPanel = CreatePanel(root.transform, "ListPanel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -292), new Vector2(360, 390));
            listPanel.GetComponent<Image>().color = new Color(0.026f, 0.064f, 0.082f, 0.93f);
            AddOutline(listPanel.GetComponent<Image>(), new Color(0.47f, 0.74f, 0.78f, 0.22f), new Vector2(1, 1));

            var listRoot = new GameObject("ListRoot");
            listRoot.transform.SetParent(listPanel.transform, false);
            var listRect = listRoot.AddComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0, 1);
            listRect.anchorMax = new Vector2(1, 1);
            listRect.pivot = new Vector2(0.5f, 1);
            listRect.offsetMin = new Vector2(18, 16);
            listRect.offsetMax = new Vector2(-18, -18);
            var listLayout = listRoot.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 8;
            listLayout.childControlHeight = true;
            listLayout.childControlWidth = true;
            listLayout.childForceExpandHeight = false;
            listLayout.childForceExpandWidth = true;

            var rowPrefab = CreateButton(listRoot.transform, "InventoryRowPrefab", "条目", new Vector2(0.5f, 1), Vector2.zero, new Vector2(320, 46));
            var rowLayout = rowPrefab.gameObject.AddComponent<LayoutElement>();
            rowLayout.preferredHeight = 46;
            StyleDialogueButton(rowPrefab, new Color(0.052f, 0.15f, 0.18f, 0.96f), new Color(0.18f, 0.39f, 0.42f, 1f));
            rowPrefab.gameObject.SetActive(false);

            var detailPanel = CreatePanel(root.transform, "DetailPanel", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -104), new Vector2(740, 578));
            detailPanel.GetComponent<Image>().color = new Color(0.026f, 0.072f, 0.094f, 0.90f);
            AddOutline(detailPanel.GetComponent<Image>(), new Color(0.47f, 0.74f, 0.78f, 0.24f), new Vector2(1, 1));

            var detailTitle = CreateText(detailPanel.transform, "DetailTitle", "暂无内容", new Vector2(0, 1), new Vector2(28, -28), new Vector2(680, 44));
            detailTitle.fontSize = 30;
            detailTitle.fontStyle = FontStyle.Bold;

            var detailBody = CreateText(detailPanel.transform, "DetailBody", "", new Vector2(0, 1), new Vector2(28, -92), new Vector2(680, 360));
            detailBody.fontSize = 24;
            detailBody.lineSpacing = 1.12f;
            detailBody.alignment = TextAnchor.UpperLeft;
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailBody.verticalOverflow = VerticalWrapMode.Truncate;
            detailBody.color = new Color(0.86f, 0.96f, 0.94f, 1f);

            var equip = CreateButton(detailPanel.transform, "EquipButton", "装备", new Vector2(1, 0), new Vector2(-28, 28), new Vector2(150, 50));
            StyleDialogueButton(equip, new Color(0.70f, 0.84f, 0.76f, 0.98f), new Color(0.82f, 0.94f, 0.85f, 1f));
            var equipText = equip.GetComponentInChildren<Text>();
            if (equipText != null)
            {
                equipText.fontStyle = FontStyle.Bold;
                equipText.color = new Color(0.018f, 0.052f, 0.064f, 1f);
            }

            var hint = CreateText(root.transform, "InputHint", "I / Tab 打开或关闭    Esc 关闭    1-4 快捷装备    Q / 鼠标左键使用", new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(900, 28));
            hint.alignment = TextAnchor.MiddleCenter;
            hint.fontSize = 19;
            hint.color = new Color(0.70f, 0.86f, 0.84f, 0.86f);

            var controllerHost = new GameObject("InventoryPanelController");
            controllerHost.transform.SetParent(canvasTransform, false);
            var controller = controllerHost.AddComponent<InventoryPanelController>();
            controller.root = root;
            controller.listRoot = listRoot.transform;
            controller.rowButtonPrefab = rowPrefab;
            controller.titleText = title;
            controller.detailTitleText = detailTitle;
            controller.detailBodyText = detailBody;
            controller.equippedText = equipped;
            controller.itemsTabButton = itemsTab;
            controller.toolsTabButton = toolsTab;
            controller.cluesTabButton = cluesTab;
            controller.equipButton = equip;
            controller.closeButton = close;
            root.SetActive(false);
            return controller;
        }

        private static ReusableDialogueView CreateDialogueUi(Transform canvasTransform, GameObject canvasGo, GameObject managers)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DialoguePrefabPath);
            if (prefab != null)
            {
                var instance = PrefabUtility.InstantiatePrefab(prefab, canvasTransform) as GameObject;
                if (instance != null)
                {
                    instance.name = "ReusableDialogueView";
                    var rect = instance.GetComponent<RectTransform>();
                    if (rect != null)
                    {
                        rect.anchorMin = Vector2.zero;
                        rect.anchorMax = Vector2.one;
                        rect.pivot = new Vector2(0.5f, 0.5f);
                        rect.offsetMin = Vector2.zero;
                        rect.offsetMax = Vector2.zero;
                    }

                    var view = instance.GetComponent<ReusableDialogueView>();
                    if (view != null)
                    {
                        var manager = managers.GetComponent<DialogueManager>();
                        manager.view = view;
                        manager.cinematicDirector = instance.GetComponent<ReusableCinematicDirector>();
                        return view;
                    }
                }
            }

            var dialogueView = BuildDialogueUi(canvasGo, canvasTransform, managers);
            var dialogueManager = managers.GetComponent<DialogueManager>();
            dialogueManager.view = dialogueView;
            dialogueManager.cinematicDirector = canvasGo.GetComponent<ReusableCinematicDirector>();
            return dialogueView;
        }

        private static ReusableDialogueView BuildDialogueUi(GameObject viewHost, Transform rootParent, GameObject managers)
        {
            var dialogueRoot = CreatePanel(rootParent, "DialogueRoot", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1680, 326));
            var rootImage = dialogueRoot.GetComponent<Image>();
            rootImage.color = new Color(0.012f, 0.031f, 0.047f, 0.94f);
            AddShadow(rootImage, new Color(0f, 0.01f, 0.02f, 0.55f), new Vector2(0, -10));
            AddOutline(rootImage, new Color(0.30f, 0.73f, 0.86f, 0.42f), new Vector2(2, 2));

            var tideBand = CreatePanel(dialogueRoot.transform, "TideGlowBand", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -6), new Vector2(1680, 6));
            tideBand.GetComponent<Image>().color = new Color(0.42f, 0.86f, 0.94f, 0.88f);

            var lowerBand = CreatePanel(dialogueRoot.transform, "DeepWaterBand", new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(1680, 54));
            lowerBand.GetComponent<Image>().color = new Color(0.01f, 0.08f, 0.11f, 0.70f);

            var portraitFrame = CreatePanel(dialogueRoot.transform, "PortraitFrame", new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(266, 276));
            var portraitFrameImage = portraitFrame.GetComponent<Image>();
            portraitFrameImage.color = new Color(0.038f, 0.105f, 0.132f, 0.98f);
            AddOutline(portraitFrameImage, new Color(0.72f, 0.86f, 0.80f, 0.55f), new Vector2(2, 2));

            var portraitInner = CreatePanel(portraitFrame.transform, "PortraitInnerGlow", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(238, 248));
            portraitInner.GetComponent<Image>().color = new Color(0.08f, 0.17f, 0.20f, 0.72f);

            var portrait = CreatePortraitImage(portraitFrame.transform);

            var speakerPlate = CreatePanel(dialogueRoot.transform, "SpeakerPlate", new Vector2(0, 1), new Vector2(0, 1), new Vector2(322, -28), new Vector2(386, 50));
            var speakerPlateImage = speakerPlate.GetComponent<Image>();
            speakerPlateImage.color = new Color(0.73f, 0.86f, 0.80f, 0.98f);
            AddShadow(speakerPlateImage, new Color(0f, 0.02f, 0.03f, 0.35f), new Vector2(0, -3));

            var speaker = CreateText(speakerPlate.transform, "Speaker", "Speaker", new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(318, 34));
            speaker.fontSize = 25;
            speaker.fontStyle = FontStyle.Bold;
            speaker.color = new Color(0.018f, 0.052f, 0.064f, 1f);

            var textPanel = CreatePanel(dialogueRoot.transform, "DialogueTextPanel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(322, -90), new Vector2(930, 150));
            var textPanelImage = textPanel.GetComponent<Image>();
            textPanelImage.color = new Color(0.026f, 0.072f, 0.094f, 0.86f);
            AddOutline(textPanelImage, new Color(0.47f, 0.74f, 0.78f, 0.20f), new Vector2(1, 1));

            var body = CreateText(textPanel.transform, "Body", "Dialogue", new Vector2(0, 1), new Vector2(26, -18), new Vector2(878, 112));
            body.fontSize = 29;
            body.lineSpacing = 1.10f;
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Truncate;
            body.color = new Color(0.94f, 0.98f, 0.96f, 1f);

            var choicePanel = CreatePanel(dialogueRoot.transform, "ChoicePanel", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -28), new Vector2(386, 226));
            var choicePanelImage = choicePanel.GetComponent<Image>();
            choicePanelImage.color = new Color(0.026f, 0.064f, 0.082f, 0.93f);
            AddOutline(choicePanelImage, new Color(0.47f, 0.74f, 0.78f, 0.24f), new Vector2(1, 1));

            var choiceRoot = new GameObject("ChoiceRoot");
            choiceRoot.transform.SetParent(choicePanel.transform, false);
            var choiceRect = choiceRoot.AddComponent<RectTransform>();
            choiceRect.anchorMin = new Vector2(0, 0);
            choiceRect.anchorMax = new Vector2(1, 1);
            choiceRect.pivot = new Vector2(0.5f, 0.5f);
            choiceRect.offsetMin = new Vector2(16, 16);
            choiceRect.offsetMax = new Vector2(-16, -16);
            var layout = choiceRoot.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10;
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;

            var choicePrefab = CreateButton(choiceRoot.transform, "ChoiceButtonPrefab", "Choice", new Vector2(0.5f, 1), Vector2.zero, new Vector2(354, 54));
            var choiceLayout = choicePrefab.gameObject.AddComponent<LayoutElement>();
            choiceLayout.preferredHeight = 54;
            choiceLayout.minHeight = 48;
            StyleDialogueButton(choicePrefab, new Color(0.065f, 0.17f, 0.19f, 0.98f), new Color(0.18f, 0.39f, 0.42f, 1f));
            choicePrefab.gameObject.SetActive(false);

            var continueButton = CreateButton(dialogueRoot.transform, "ContinueButton", "继续", new Vector2(1, 0), new Vector2(-50, 26), new Vector2(168, 52));
            StyleDialogueButton(continueButton, new Color(0.70f, 0.84f, 0.76f, 0.98f), new Color(0.82f, 0.94f, 0.85f, 1f));
            var continueText = continueButton.GetComponentInChildren<Text>();
            if (continueText != null)
            {
                continueText.text = "继续";
                continueText.fontSize = 23;
                continueText.fontStyle = FontStyle.Bold;
                continueText.color = new Color(0.018f, 0.052f, 0.064f, 1f);
            }

            var dialogueView = viewHost.AddComponent<ReusableDialogueView>();
            dialogueView.root = dialogueRoot;
            dialogueView.speakerText = speaker;
            dialogueView.bodyText = body;
            dialogueView.portraitImage = portrait;
            dialogueView.continueButton = continueButton;
            dialogueView.choiceContainer = choicePanel;
            dialogueView.choiceRoot = choiceRoot.transform;
            dialogueView.choiceButtonPrefab = choicePrefab;
            var cinematicDirector = viewHost.GetComponent<ReusableCinematicDirector>();
            if (cinematicDirector == null) cinematicDirector = viewHost.AddComponent<ReusableCinematicDirector>();
            cinematicDirector.dialogueView = dialogueView;
            cinematicDirector.EnsureRig();
            choicePanel.SetActive(false);
            dialogueRoot.SetActive(false);

            return dialogueView;
        }

        private static void ConnectReferences(GameObject managers, GameObject player)
        {
            managers.GetComponent<TimeLoopManager>().player = player.transform;
            var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            if (cameraFollow != null)
            {
                cameraFollow.target = player.transform;
                cameraFollow.SetBounds(_chapterOneMapBounds);
            }

            var hud = managers.GetComponent<HUDController>();
            var inventory = managers.GetComponent<InventorySystem>();
            var notebook = managers.GetComponent<RewindNotebook>();
            hud.Refresh(new GameState(), inventory, notebook);
        }


        private static Image CreatePortraitImage(Transform parent)
        {
            var go = new GameObject("Portrait");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(18, -16);
            rect.sizeDelta = new Vector2(214, 238);

            var img = go.AddComponent<Image>();
            img.preserveAspect = true;
            img.color = Color.white;
            go.SetActive(false);
            return img;
        }

        private static void AddOutline(Graphic graphic, Color color, Vector2 distance)
        {
            if (graphic == null) return;
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            outline.useGraphicAlpha = true;
        }

        private static void AddShadow(Graphic graphic, Color color, Vector2 distance)
        {
            if (graphic == null) return;
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = distance;
            shadow.useGraphicAlpha = true;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = new Color(0.02f, 0.10f, 0.18f, 0.74f);
            return go;
        }

        private static Text CreateText(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = 22;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = new Color(0.05f, 0.25f, 0.45f, 0.95f);

            var button = go.AddComponent<Button>();

            var text = CreateText(go.transform, "Text", label, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 20;

            return button;
        }

        private static void StyleDialogueButton(Button button, Color normal, Color highlighted)
        {
            if (button == null) return;

            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.color = normal;
            }

            var colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.pressedColor = new Color(
                Mathf.Max(0f, highlighted.r - 0.08f),
                Mathf.Max(0f, highlighted.g - 0.08f),
                Mathf.Max(0f, highlighted.b - 0.08f),
                highlighted.a);
            colors.selectedColor = highlighted;
            colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.45f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.fontSize = 21;
                text.alignment = TextAnchor.MiddleLeft;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.color = new Color(0.94f, 0.98f, 0.94f, 1f);

                var rect = text.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0, 0);
                rect.anchorMax = new Vector2(1, 1);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.offsetMin = new Vector2(18, 4);
                rect.offsetMax = new Vector2(-18, -4);
            }
        }

        private static Sprite FindFirstSprite(string[] folders, string nameContains)
        {
            string[] guids = AssetDatabase.FindAssets("t:Sprite", folders);
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(nameContains) && !Path.GetFileNameWithoutExtension(path).ToLowerInvariant().Contains(nameContains.ToLowerInvariant()))
                    continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) return sprite;
            }

            if (!string.IsNullOrEmpty(nameContains))
                return FindFirstSprite(folders, "");

            return null;
        }

        private static string ToAssetPath(string absoluteOrRelative)
        {
            string p = absoluteOrRelative.Replace("\\", "/");
            int index = p.IndexOf("Assets/");
            return index >= 0 ? p.Substring(index) : p;
        }
    }
}
#endif
