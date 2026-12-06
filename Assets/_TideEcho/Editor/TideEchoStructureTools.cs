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
        private const string ProcessedVfx = Root + "/Art/VFX/Processed/";

        [MenuItem("Tide Echo/Setup/Apply Structure Upgrade (Prefabs + HUD)")]
        public static void ApplyAll()
        {
            var log = new System.Text.StringBuilder("[Tide Echo] 结构化升级：\n");
            log.AppendLine(BuildInteractionVisuals());
            log.AppendLine(UpgradeInventoryCellTemplate());
            log.AppendLine(AddHudObjectiveText());
            log.AppendLine(ConfigureProcessedVfxImport());
            log.AppendLine(SetupPlayerTools());
            log.AppendLine(SetupWorldEffects());
            log.AppendLine(SetupScreenEffectsUi());
            log.AppendLine(SetupPrologueSystems());
            SaveOpenScene();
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

        // ------------------------------------------------------------------
        // 特效贴图导入设置（Processed 目录：离线处理过、带透明通道的特效图）
        // ------------------------------------------------------------------
        [MenuItem("Tide Echo/Setup/Configure Processed VFX Import")]
        public static string ConfigureProcessedVfxImport()
        {
            int n = 0;
            n += ConfigureSprite("light_cone.png", 100f) ? 1 : 0;
            n += ConfigureSprite("white_4.png", 4f) ? 1 : 0;
            n += ConfigureSprite("vfx_flash_burst_alpha.png", 128f) ? 1 : 0;
            n += ConfigureSprite("vfx_time_rift_alpha.png", 128f) ? 1 : 0;
            n += ConfigureSprite("vfx_rewind_clock_alpha.png", 128f) ? 1 : 0;
            return "特效贴图导入：更新 " + n + " 张";
        }

        private static bool ConfigureSprite(string file, float ppu)
        {
            string path = ProcessedVfx + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            bool changed = importer.textureType != TextureImporterType.Sprite
                || importer.spriteImportMode != SpriteImportMode.Single
                || !Mathf.Approximately(importer.spritePixelsPerUnit, ppu)
                || !importer.alphaIsTransparency || importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (!changed) return false;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return true;
        }

        private static Sprite LoadVfx(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(ProcessedVfx + file);

        private const string ShoreArt = Root + "/Art/UI/rewind_shore/";
        private const string SumitoIdleUp = Root + "/Art/CharacterFullBody/sumito_kaibara/idle/up";

        private static Sprite LoadShore(string file) => AssetDatabase.LoadAssetAtPath<Sprite>(ShoreArt + file);

        private static Sprite[] LoadIdleUpFrames()
        {
            var list = new System.Collections.Generic.List<Sprite>();
            if (!Directory.Exists(SumitoIdleUp)) return list.ToArray();
            var files = Directory.GetFiles(SumitoIdleUp, "*.png");
            System.Array.Sort(files);
            foreach (var f in files)
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(f.Replace('\\', '/'));
                if (s != null) list.Add(s);
            }
            return list.ToArray();
        }

        private static void AnchorBottomStrip(RectTransform rect, float height, float pivotY)
        {
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, pivotY);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
        }

        private static bool ConfigureSpriteAt(string path, float ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return true;
        }

        // ------------------------------------------------------------------
        // 玩家：脚底碰撞 + 装备使用 + 手电光锥
        // ------------------------------------------------------------------
        [MenuItem("Tide Echo/Setup/Setup Player Tools")]
        public static string SetupPlayerTools()
        {
            var player = Object.FindObjectOfType<PlayerController2D>(true);
            if (player == null) return "玩家：场景里没有 PlayerController2D";

            // 俯视角只在脚下碰撞：头和身体可以和箱子、墙在画面上重叠，脚不能踩进去。
            var capsule = player.GetComponent<CapsuleCollider2D>();
            if (capsule != null)
            {
                Undo.RecordObject(capsule, "Feet collider");
                capsule.direction = CapsuleDirection2D.Horizontal;
                capsule.size = new Vector2(0.5f, 0.26f);
                capsule.offset = new Vector2(0f, -0.34f);
            }

            var toolUse = player.GetComponent<ToolUseSystem>();
            if (toolUse == null) toolUse = Undo.AddComponent<ToolUseSystem>(player.gameObject);

            var cone = player.transform.Find("FlashlightCone");
            if (cone == null)
            {
                var go = new GameObject("FlashlightCone");
                Undo.RegisterCreatedObjectUndo(go, "Flashlight cone");
                go.transform.SetParent(player.transform, false);
                cone = go.transform;
            }
            cone.localPosition = new Vector3(0f, -0.15f, 0f);
            var sprite = LoadVfx("light_cone.png");

            var glow = cone.GetComponent<SpriteRenderer>();
            if (glow == null) glow = cone.gameObject.AddComponent<SpriteRenderer>();
            glow.sprite = sprite;
            glow.color = new Color(1f, 0.95f, 0.8f, 0.16f);
            glow.sortingOrder = 55;

            var mask = cone.GetComponent<SpriteMask>();
            if (mask == null) mask = cone.gameObject.AddComponent<SpriteMask>();
            mask.sprite = sprite;
            mask.alphaCutoff = 0.08f;
            cone.gameObject.SetActive(false);

            toolUse.flashlightCone = cone;
            EditorUtility.SetDirty(player.gameObject);
            return "玩家：脚底碰撞 0.5×0.26、ToolUseSystem、手电光锥";
        }

        // ------------------------------------------------------------------
        // 世界特效：夜色遮罩（主相机子物体） + 一次性特效对象池
        // ------------------------------------------------------------------
        [MenuItem("Tide Echo/Setup/Setup World Effects")]
        public static string SetupWorldEffects()
        {
            var cam = Camera.main;
            if (cam == null) return "世界特效：没有主相机";

            var night = cam.transform.Find("NightOverlay");
            if (night == null)
            {
                var go = new GameObject("NightOverlay");
                Undo.RegisterCreatedObjectUndo(go, "Night overlay");
                go.transform.SetParent(cam.transform, false);
                night = go.transform;
            }
            night.localPosition = new Vector3(0f, 0f, 1f);
            var nightRenderer = night.GetComponent<SpriteRenderer>();
            if (nightRenderer == null) nightRenderer = night.gameObject.AddComponent<SpriteRenderer>();
            nightRenderer.sprite = LoadVfx("white_4.png");
            nightRenderer.sortingOrder = 500;
            nightRenderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            nightRenderer.color = new Color(0f, 0f, 0f, 0f);
            if (night.GetComponent<NightLighting>() == null) night.gameObject.AddComponent<NightLighting>();

            var pool = Object.FindObjectOfType<VfxPool>(true);
            if (pool == null)
            {
                var go = new GameObject("VfxPool");
                Undo.RegisterCreatedObjectUndo(go, "Vfx pool");
                pool = go.AddComponent<VfxPool>();
            }
            var template = pool.transform.Find("OneShotSprite");
            if (template == null)
            {
                var go = new GameObject("OneShotSprite");
                go.transform.SetParent(pool.transform, false);
                template = go.transform;
            }
            var templateRenderer = template.GetComponent<SpriteRenderer>();
            if (templateRenderer == null) templateRenderer = template.gameObject.AddComponent<SpriteRenderer>();
            var oneShot = template.GetComponent<OneShotSprite>();
            if (oneShot == null) oneShot = template.gameObject.AddComponent<OneShotSprite>();
            oneShot.spriteRenderer = templateRenderer;
            template.gameObject.SetActive(false);

            pool.template = oneShot;
            pool.flashBurst = LoadVfx("vfx_flash_burst_alpha.png");
            pool.timeRift = LoadVfx("vfx_time_rift_alpha.png");
            pool.rewindClock = LoadVfx("vfx_rewind_clock_alpha.png");
            EditorUtility.SetDirty(pool);
            return "世界特效：夜色遮罩、特效对象池";
        }

        // ------------------------------------------------------------------
        // 屏幕特效 UI：全屏闪光 + 回溯演出（独立 Canvas，平时隐藏）
        // ------------------------------------------------------------------
        [MenuItem("Tide Echo/Setup/Setup Screen Effects UI")]
        public static string SetupScreenEffectsUi()
        {
            var hud = Object.FindObjectOfType<HUDController>(true);
            var canvas = hud != null && hud.loopText != null ? hud.loopText.canvas.rootCanvas : Object.FindObjectOfType<Canvas>();
            if (canvas == null) return "屏幕特效：没有 Canvas";
            Font font = hud != null && hud.loopText != null ? hud.loopText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 全屏闪光
            if (Object.FindObjectOfType<ScreenFlash>(true) == null)
            {
                var flash = CreateUi("ScreenFlash", canvas.transform);
                Stretch(flash);
                var img = flash.gameObject.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = false;
                flash.gameObject.AddComponent<ScreenFlash>();
                flash.SetAsLastSibling();
            }

            // 回溯演出
            var view = Object.FindObjectOfType<RewindTransitionView>(true);
            if (view == null)
            {
                var host = CreateUi("RewindTransition", canvas.transform);
                Stretch(host);
                var sub = host.gameObject.AddComponent<Canvas>();
                sub.overrideSorting = true;
                sub.sortingOrder = 200;
                host.gameObject.AddComponent<GraphicRaycaster>();
                view = host.gameObject.AddComponent<RewindTransitionView>();

                var content = CreateUi("Content", host);
                Stretch(content);
                view.root = content.gameObject;
                view.group = content.gameObject.AddComponent<CanvasGroup>();
                view.group.blocksRaycasts = true;

                view.tint = AddImage("Tint", content, null, Vector2.zero, true);
                view.rift = AddImage("Rift", content, LoadVfx("vfx_time_rift_alpha.png"), new Vector2(1500, 860), false);
                view.clock = AddImage("Clock", content, LoadVfx("vfx_rewind_clock_alpha.png"), new Vector2(380, 380), false);
                view.clock.rectTransform.anchoredPosition = new Vector2(0, 70);
                view.timeText = AddText("TimeText", content, font, 64, new Vector2(0, -180), new Vector2(1400, 90));
                view.captionText = AddText("Caption", content, font, 30, new Vector2(0, -260), new Vector2(1400, 60));
                view.flash = AddImage("Flash", content, null, Vector2.zero, true);
                content.gameObject.SetActive(false);
                host.SetAsLastSibling();
            }

            // 回溯海岸（在回溯演出下面一层：白光退去后露出来）
            if (Object.FindObjectOfType<TideShoreView>(true) == null)
            {
                foreach (var file in new[] { "shore_sand.png", "shore_sea.png", "shore_foam.png", "shore_wet.png" })
                    ConfigureSpriteAt(ShoreArt + file, 100f);

                var host = CreateUi("TideShore", canvas.transform);
                Stretch(host);
                var sub = host.gameObject.AddComponent<Canvas>();
                sub.overrideSorting = true;
                sub.sortingOrder = 190;
                var shore = host.gameObject.AddComponent<TideShoreView>();

                var content = CreateUi("Content", host);
                Stretch(content);
                shore.root = content.gameObject;
                shore.group = content.gameObject.AddComponent<CanvasGroup>();
                shore.group.blocksRaycasts = true;

                var sand = AddImage("Sand", content, LoadShore("shore_sand.png"), Vector2.zero, true);
                sand.preserveAspect = false;
                sand.color = Color.white;

                var sea = AddImage("Sea", content, LoadShore("shore_sea.png"), Vector2.zero, false);
                sea.preserveAspect = false;
                sea.color = Color.white;
                var seaRect = sea.rectTransform;
                seaRect.anchorMin = new Vector2(0f, 1f);
                seaRect.anchorMax = new Vector2(1f, 1f);
                seaRect.pivot = new Vector2(0.5f, 1f);
                seaRect.anchoredPosition = Vector2.zero;
                seaRect.sizeDelta = new Vector2(0f, 260f);
                shore.sea = seaRect;

                var wet = AddImage("WetSand", seaRect, LoadShore("shore_wet.png"), Vector2.zero, false);
                wet.preserveAspect = false;
                wet.color = new Color(1f, 1f, 1f, 0.8f);
                AnchorBottomStrip(wet.rectTransform, 170f, 1f);

                var foam = AddImage("Foam", seaRect, LoadShore("shore_foam.png"), Vector2.zero, false);
                foam.preserveAspect = false;
                foam.color = Color.white;
                AnchorBottomStrip(foam.rectTransform, 110f, 0.38f); // 泡沫图里海线在离底部 38% 处
                shore.foam = foam;

                var idle = LoadIdleUpFrames();
                var sumito = AddImage("Sumito", content, idle.Length > 0 ? idle[0] : null, new Vector2(300f, 300f), false);
                sumito.color = Color.white;
                var sr = sumito.rectTransform;
                sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0f);
                sr.pivot = new Vector2(0.5f, 0.03f);
                sr.anchoredPosition = new Vector2(0f, shore.feetY);
                shore.sumito = sumito;
                shore.idleFrames = idle;

                shore.darken = AddImage("Darken", content, null, Vector2.zero, true);
                shore.darken.color = new Color(0.01f, 0.03f, 0.08f, 0f);

                shore.tideText = AddText("TideText", content, font, 30, Vector2.zero, new Vector2(420f, 60f));
                var tr = shore.tideText.rectTransform;
                tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
                tr.anchoredPosition = new Vector2(48f, -40f);
                shore.tideText.alignment = TextAnchor.MiddleLeft;

                shore.captionText = AddText("Caption", content, font, 36, new Vector2(0f, 40f), new Vector2(1500f, 160f));
                var shadow = shore.captionText.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
                shadow.effectDistance = new Vector2(2f, -2f);

                content.gameObject.SetActive(false);
                host.SetSiblingIndex(view != null ? view.transform.GetSiblingIndex() : host.GetSiblingIndex());
            }

            EditorUtility.SetDirty(canvas.gameObject);
            return "屏幕特效：全屏闪光、回溯演出、回溯海岸";
        }

        // ------------------------------------------------------------------
        // 序章用到的系统：潜行导演、CG / 闪回画面、手电电量 HUD
        // ------------------------------------------------------------------
        [MenuItem("Tide Echo/Setup/Setup Prologue Systems")]
        public static string SetupPrologueSystems()
        {
            var notes = new System.Collections.Generic.List<string>();

            if (Object.FindObjectOfType<StealthDirector>(true) == null)
            {
                var go = new GameObject("StealthDirector");
                Undo.RegisterCreatedObjectUndo(go, "Stealth director");
                go.AddComponent<StealthDirector>();
                notes.Add("潜行导演");
            }

            var hud = Object.FindObjectOfType<HUDController>(true);
            Font font = hud != null && hud.loopText != null ? hud.loopText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // CG：放在对话框同一个 Canvas 里、对话框之前（被对话框盖住）。
            var cg = Object.FindObjectOfType<CgView>(true);
            var dialogue = Object.FindObjectOfType<ReusableDialogueView>(true);
            if (cg == null && dialogue != null)
            {
                var parent = dialogue.transform.parent != null ? dialogue.transform.parent : dialogue.transform;
                var rect = CreateUi("CgView", parent);
                Stretch(rect);
                cg = rect.gameObject.AddComponent<CgView>();
                cg.group = rect.gameObject.AddComponent<CanvasGroup>();
                cg.group.blocksRaycasts = false;
                cg.image = AddImage("Image", rect, null, Vector2.zero, true);
                cg.image.preserveAspect = false;
                cg.image.color = Color.white;
                cg.image.gameObject.SetActive(false);
                rect.SetSiblingIndex(dialogue.transform.parent != null ? dialogue.transform.GetSiblingIndex() : 0);
                notes.Add("CG 画面");
            }
            if (cg != null)
            {
                var list = new System.Collections.Generic.List<Sprite>();
                foreach (var f in Directory.GetFiles(Root + "/Art/CG", "*.png"))
                {
                    ConfigureSpriteAt(f.Replace('\\', '/'), 100f);
                    var s = AssetDatabase.LoadAssetAtPath<Sprite>(f.Replace('\\', '/'));
                    if (s != null) list.Add(s);
                }
                cg.library = list.ToArray();
                EditorUtility.SetDirty(cg);
            }

            // 手电电量：HUD 左上信息栏下面。
            if (Object.FindObjectOfType<FlashlightBatteryView>(true) == null && hud != null && hud.loopText != null)
            {
                var canvas = hud.loopText.canvas.rootCanvas;
                var host = CreateUi("FlashlightBattery", canvas.transform);
                host.anchorMin = host.anchorMax = host.pivot = new Vector2(0f, 1f);
                host.anchoredPosition = new Vector2(24f, -300f);
                host.sizeDelta = new Vector2(120f, 58f);
                var view = host.gameObject.AddComponent<FlashlightBatteryView>();
                var content = CreateUi("Content", host);
                Stretch(content);
                view.root = content.gameObject;
                string battery = Root + "/Art/UI/battery_power_ui/battery_power_ui_01.png";
                ConfigureSpriteAt(battery, 100f);
                view.frame = AddImage("Frame", content, AssetDatabase.LoadAssetAtPath<Sprite>(battery), Vector2.zero, true);
                view.frame.preserveAspect = false;
                view.frame.color = Color.white;
                var empty = AddImage("Empty", content, null, Vector2.zero, true);
                empty.color = new Color(0.02f, 0.04f, 0.08f, 0.82f);
                view.emptyMask = empty.rectTransform;
                content.gameObject.SetActive(false);
                notes.Add("手电电量 HUD");
            }

            if (hud != null) EditorUtility.SetDirty(hud.gameObject);
            return "序章系统：" + (notes.Count > 0 ? string.Join("、", notes) : "已存在");
        }

        private static RectTransform CreateUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Image AddImage(string name, Transform parent, Sprite sprite, Vector2 size, bool stretch)
        {
            var rect = CreateUi(name, parent);
            if (stretch) Stretch(rect);
            else
            {
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = size;
            }
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = sprite != null;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }

        private static Text AddText(string name, Transform parent, Font font, int size, Vector2 pos, Vector2 box)
        {
            var rect = CreateUi(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = box;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.95f, 1f, 0f);
            text.raycastTarget = false;
            return text;
        }

        private static void SaveOpenScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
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
