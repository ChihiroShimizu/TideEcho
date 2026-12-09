#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace TideEcho.EditorTools
{
    using TideEcho;

    /// <summary>
    /// 用美术底图搭建可游玩区域。
    ///
    /// 数据来源：Assets/_TideEcho/Data/areas.json（由 Tools/MapAuthoring 生成，也可以手改）
    ///   - mapSprite：美术地图
    ///   - walkMask：可行走遮罩（白 = 可走，黑 = 不可走），和地图同尺寸
    ///   - pixelsPerUnit：地图缩放，按"门的高度 ≈ 角色身高"设定，保证不同地图里角色大小一致
    ///   - spawns / exits / npcs / interactions：像素坐标（左上角为原点）
    ///
    /// 生成结果（场景内，可以直接手改）：
    ///   World
    ///     Area_harbor
    ///       Background          美术底图
    ///       Collision/Collision_Blocked   遮罩里黑色格子的碰撞（实心 Polygons + WorldBlocker）
    ///       Spawn_*             出生点
    ///       Exit_*              出口触发框
    ///     Area_shop ...
    /// 之后要微调碰撞：在 Tile Palette 里对 Collision_Blocked 画/擦格子即可。
    /// </summary>
    public static class TideEchoAreaBuilder
    {
        private const string ConfigPath = "Assets/_TideEcho/Data/areas.json";
        private const string ColliderTilePath = "Assets/_TideEcho/Art/Tiles/Generated/chapter1_region_collider_v3.asset";
        private const string NpcDatabasePath = "Assets/_TideEcho/Resources/NPC/ChapterOneNpcs.asset";
        private const string InteractionDatabasePath = "Assets/_TideEcho/Resources/Interaction/ChapterOneInteractables.asset";
        private const string WorldRootName = "World";

        private static readonly string[] LegacyRoots =
        {
            "Tilemap_ChapterOne_Harbor", "World_Boundary_Air_Walls", "World_Navigation_Blockers", "Map_Background_Harbor"
        };

        // ---------------- areas.json 结构 ----------------

        [Serializable] private class AreaFile { public AreaConfig[] areas; }

        [Serializable]
        private class AreaConfig
        {
            public string id;
            public string displayName;
            public string mapSprite;
            public string walkMask;
            public float pixelsPerUnit = 40f;
            public int cellPixels = 8;
            public float[] origin;
            public float cameraSize = 5f;
            [Tooltip("室内：不下雨不起雾。")]
            public bool indoor;
            public LightingConfig lighting;
            public WaterConfig water;
            public LightConfig[] lights;
            public SpawnConfig[] spawns;
            public ExitConfig[] exits;
            public NpcConfig[] npcs;
            public InteractionConfig[] interactions;
        }

        [Serializable] private class SpawnConfig { public string id; public float[] px; }
        [Serializable] private class ExitConfig { public string id; public float[] rect; public string targetArea; public string targetSpawn; public DialogueStage.DialogueCondition[] openWhen; public string closedNode; }
        // spawnId：同一角色有多个日程位置时用来区分（对应 NpcSpawnDefinition.spawnId）；留空 = characterId。
        [Serializable] private class NpcConfig { public string characterId; public string spawnId; public float[] px; }
        [Serializable] private class InteractionConfig { public string dialogueNodeId; public float[] px; }
        // 亮度（Lumen2D）：区域能吃到多少天光 + 最低亮度；灯的位置 / 半径用地图像素。
        // 水面（Water2D）：遮罩和地图对齐，白 = 水；preset = sea_day / sea_night / cave_pool / pond。
        [Serializable] private class WaterConfig { public string mask; public string preset = "sea_day"; }
        [Serializable] private class LightingConfig { public float skyExposure = 1f; public float floor = 0.03f; public string tint = ""; }
        [Serializable]
        private class LightConfig
        {
            public float[] px;
            public float r = 100f;          // 半径（像素）
            public string color = "#ffcf8a";
            public float i = 1f;            // 强度
            public string mode = "night";   // night / always / sky
            public string shape = "point";  // point / cone
            public float angle = 60f;
            public float dir = 270f;
            public float flicker;
        }

        private static void BuildWater(GameObject background, SpriteRenderer renderer, AreaConfig a, StringBuilder report)
        {
            if (a.water == null || string.IsNullOrEmpty(a.water.mask)) return;
            Water2D.EditorTools.WaterMaskBaker.ConfigureMaskImport(a.water.mask);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(a.water.mask);
            if (mask == null)
            {
                report.AppendLine("✗ " + a.id + "：找不到水面遮罩 " + a.water.mask);
                return;
            }
            var water = background.AddComponent<Water2D.WaterSurface2D>();
            water.target = renderer;
            water.waterMask = mask;
            water.ApplyPreset(Water2D.WaterStyle.TryParsePreset(a.water.preset, out var preset) ? preset : Water2D.WaterStyle.Preset.SeaDay);
        }

        private static void BuildLighting(GameObject root, MapArea area, AreaConfig a, int width, int height, float ppu)
        {
            var lc = a.lighting ?? new LightingConfig();
            var zone = root.AddComponent<Lumen2D.LumenZone>();
            zone.skyExposure = Mathf.Clamp01(lc.skyExposure);
            float f = Mathf.Max(0f, lc.floor);
            zone.ambientFloor = new Color(f * 0.85f, f, f * 1.5f, 1f);
            zone.tint = !string.IsNullOrEmpty(lc.tint) && ColorUtility.TryParseHtmlString(lc.tint, out var t) ? t : Color.white;
            area.lightingZone = zone;

            if (a.lights == null || a.lights.Length == 0) return;
            var parent = new GameObject("Lights");
            parent.transform.SetParent(root.transform, false);
            int n = 0;
            foreach (var l in a.lights)
            {
                if (l == null || l.px == null || l.px.Length < 2) continue;
                var go = new GameObject("Light_" + (n++));
                go.transform.SetParent(parent.transform, false);
                go.transform.localPosition = PxToLocal(l.px[0], l.px[1], width, height, ppu);
                var light = go.AddComponent<Lumen2D.LumenLight>();
                light.radius = l.r / ppu;
                light.intensity = l.i;
                light.color = ColorUtility.TryParseHtmlString(l.color, out var c) ? c : new Color(1f, 0.85f, 0.6f);
                light.mode = l.mode == "always" ? Lumen2D.LumenLightMode.Always : l.mode == "sky" ? Lumen2D.LumenLightMode.SkyDriven : Lumen2D.LumenLightMode.NightOnly;
                light.shape = l.shape == "cone" ? Lumen2D.LumenLightShape.Cone : Lumen2D.LumenLightShape.Point;
                light.coneAngle = l.angle;
                light.direction = l.dir;
                light.flicker = l.flicker;
            }
        }

        // ---------------- 菜单 ----------------

        [MenuItem("Tide Echo/Map/Build Areas From Painted Maps")]
        public static void BuildAreasMenu()
        {
            BuildAreas(true);
        }

        public static bool BuildAreas(bool showDialog)
        {
            var config = LoadConfig();
            if (config == null || config.areas == null || config.areas.Length == 0)
            {
                Fail("读取 " + ConfigPath + " 失败，或里面没有区域。", showDialog);
                return false;
            }

            var report = new StringBuilder();

            foreach (var name in LegacyRoots)
            {
                var legacy = GameObject.Find(name);
                if (legacy != null)
                {
                    Undo.DestroyObjectImmediate(legacy);
                    report.AppendLine("已删除旧地图物体：" + name);
                }
            }

            var oldWorld = GameObject.Find(WorldRootName);
            if (oldWorld != null) Undo.DestroyObjectImmediate(oldWorld);

            var world = new GameObject(WorldRootName);
            Undo.RegisterCreatedObjectUndo(world, "Build areas");
            var manager = world.AddComponent<AreaManager>();

            var colliderTile = LoadOrCreateColliderTile();
            var built = new List<MapArea>();
            foreach (var areaConfig in config.areas)
            {
                var area = BuildArea(world.transform, areaConfig, colliderTile, report);
                if (area != null) built.Add(area);
            }

            manager.areas = built.ToArray();
            manager.startAreaId = config.areas[0].id;
            manager.startSpawnId = HasSpawn(config.areas[0], "dock") ? "dock" : FirstSpawnId(config.areas[0]);

            var player = UnityEngine.Object.FindObjectOfType<PlayerController2D>(true);
            manager.player = player != null ? player.transform : null;
            if (player != null && player.GetComponent<WalkableGuard>() == null)
                Undo.AddComponent<WalkableGuard>(player.gameObject);

            var cam = Camera.main;
            manager.cameraFollow = cam != null ? cam.GetComponent<CameraFollow2D>() : null;
            manager.fader = EnsureFader();

            var startArea = built.Find(a => a.areaId == manager.startAreaId);
            if (startArea != null && player != null)
            {
                var spawn = startArea.FindSpawn(manager.startSpawnId);
                if (spawn != null)
                {
                    Undo.RecordObject(player.transform, "Move player to start spawn");
                    player.transform.position = spawn.transform.position;
                }
            }

            var loop = UnityEngine.Object.FindObjectOfType<TimeLoopManager>(true);
            if (loop != null)
            {
                Undo.RecordObject(loop, "Set rewind spawn");
                loop.rewindAreaId = manager.startAreaId;
                loop.rewindSpawnId = manager.startSpawnId;
                if (player != null) loop.dockSpawnPosition = player.transform.position;
            }

            if (manager.cameraFollow != null && startArea != null)
            {
                Undo.RecordObject(manager.cameraFollow, "Set camera bounds");
                manager.cameraFollow.SetBounds(startArea.GetCameraBounds());
                if (player != null) manager.cameraFollow.target = player.transform;
                Undo.RecordObject(cam, "Set camera size");
                if (startArea.cameraSize > 0f) cam.orthographicSize = startArea.cameraSize;
                Undo.RecordObject(cam.transform, "Move camera");
                if (player != null)
                    cam.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, cam.transform.position.z);
            }

            UpdateSpawnDatabases(config, report);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[Tide Echo][Area] 区域搭建完成：\n" + report);
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Tide Echo",
                    // macOS 的原生对话框遇到很长的中文文本会崩溃（NSInvalidArgumentException），详细报告只打到 Console。
                    "已用美术地图搭建 " + built.Count + " 个区域。详细报告见 Console。\n请检查后保存场景（Cmd+S）。", "OK");
            }
            return true;
        }

        // ---------------- 单个区域 ----------------

        private static MapArea BuildArea(Transform parent, AreaConfig a, TileBase colliderTile, StringBuilder report)
        {
            var sprite = ConfigureMapSprite(a.mapSprite, a.pixelsPerUnit);
            if (sprite == null)
            {
                report.AppendLine("✗ " + a.id + "：找不到地图 " + a.mapSprite);
                return null;
            }

            var mask = LoadMask(a.walkMask);
            if (mask == null)
            {
                report.AppendLine("✗ " + a.id + "：找不到可行走遮罩 " + a.walkMask);
                return null;
            }

            int width = mask.width;
            int height = mask.height;
            float ppu = Mathf.Max(1f, a.pixelsPerUnit);
            int cellPx = Mathf.Max(1, a.cellPixels);
            float cellSize = cellPx / ppu;
            Vector2 origin = a.origin != null && a.origin.Length >= 2 ? new Vector2(a.origin[0], a.origin[1]) : Vector2.zero;

            var root = new GameObject("Area_" + a.id);
            root.transform.SetParent(parent, false);
            root.transform.position = origin;

            var area = root.AddComponent<MapArea>();
            area.areaId = a.id;
            area.displayName = a.displayName;
            area.cameraSize = a.cameraSize;
            area.indoor = a.indoor;
            BuildLighting(root, area, a, width, height, ppu);

            var background = new GameObject("Background");
            background.transform.SetParent(root.transform, false);
            var renderer = background.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = -100;
            area.background = renderer;
            BuildWater(background, renderer, a, report);

            // 碰撞：遮罩里不可行走的格子 + 地图外一圈
            var gridGo = new GameObject("Collision");
            gridGo.transform.SetParent(root.transform, false);
            gridGo.transform.localPosition = new Vector3(-width / (2f * ppu), -height / (2f * ppu), 0f);
            var grid = gridGo.AddComponent<Grid>();
            grid.cellSize = new Vector3(cellSize, cellSize, 0f);

            var blockedGo = new GameObject("Collision_Blocked");
            blockedGo.transform.SetParent(gridGo.transform, false);
            var tilemap = blockedGo.AddComponent<Tilemap>();
            var tilemapRenderer = blockedGo.AddComponent<TilemapRenderer>();
            tilemapRenderer.enabled = false;
            var body = blockedGo.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var tilemapCollider = blockedGo.AddComponent<TilemapCollider2D>();
            tilemapCollider.usedByComposite = true;
            var composite = blockedGo.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;
            blockedGo.AddComponent<WorldBlocker>().kind = WorldBlocker.Kind.Obstacle;

            int cols = Mathf.CeilToInt(width / (float)cellPx);
            int rows = Mathf.CeilToInt(height / (float)cellPx);
            var cells = new List<Vector3Int>();
            for (int i = -1; i <= cols; i++)
            {
                for (int j = -1; j <= rows; j++)
                {
                    bool blocked;
                    if (i < 0 || j < 0 || i >= cols || j >= rows)
                    {
                        blocked = true;
                    }
                    else
                    {
                        int px = Mathf.Min(i * cellPx + cellPx / 2, width - 1);
                        int py = Mathf.Min(j * cellPx + cellPx / 2, height - 1);
                        blocked = !IsWalkable(mask, px, py);
                    }

                    if (blocked) cells.Add(new Vector3Int(i, rows - 1 - j, 0));
                }
            }

            var tiles = new TileBase[cells.Count];
            for (int k = 0; k < tiles.Length; k++) tiles[k] = colliderTile;
            tilemap.SetTiles(cells.ToArray(), tiles);
            tilemap.CompressBounds();
            // 立即生成碰撞形状并写进场景（否则重新打开场景后可能是空的）
            tilemapCollider.enabled = false;
            tilemapCollider.enabled = true;
            tilemapCollider.ProcessTilemapChanges();
            composite.GenerateGeometry();

            // 出生点
            if (a.spawns != null)
            {
                foreach (var s in a.spawns)
                {
                    if (s == null || s.px == null || s.px.Length < 2) continue;
                    var go = new GameObject("Spawn_" + s.id);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = PxToLocal(s.px[0], s.px[1], width, height, ppu);
                    go.AddComponent<AreaSpawnPoint>().spawnId = s.id;
                }
            }

            // 出口
            if (a.exits != null)
            {
                foreach (var e in a.exits)
                {
                    if (e == null || e.rect == null || e.rect.Length < 4) continue;
                    var go = new GameObject("Exit_" + e.id);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = PxToLocal((e.rect[0] + e.rect[2]) * 0.5f, (e.rect[1] + e.rect[3]) * 0.5f, width, height, ppu);
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(Mathf.Abs(e.rect[2] - e.rect[0]) / ppu, Mathf.Abs(e.rect[3] - e.rect[1]) / ppu);
                    var exit = go.AddComponent<AreaExit>();
                    exit.targetAreaId = e.targetArea;
                    exit.targetSpawnId = e.targetSpawn;
                    exit.openWhen = e.openWhen != null && e.openWhen.Length > 0 ? e.openWhen : null;
                    exit.closedNodeId = e.closedNode ?? "";
                }
            }

            UnityEngine.Object.DestroyImmediate(mask);
            report.AppendLine("✓ " + a.id + "（" + a.displayName + "）：" + width + "×" + height + " px，PPU " + ppu +
                              "，不可走格子 " + cells.Count + "，出生点 " + (a.spawns?.Length ?? 0) + "，出口 " + (a.exits?.Length ?? 0));
            return area;
        }

        // ---------------- NPC / 调查点位置 ----------------

        private static void UpdateSpawnDatabases(AreaFile config, StringBuilder report)
        {
            var npcPositions = new Dictionary<string, Vector3>();
            var pointPositions = new Dictionary<string, Vector3>();

            foreach (var a in config.areas)
            {
                if (a == null) continue;
                var size = GetMaskSize(a.walkMask);
                if (size.x <= 0) continue;
                float ppu = Mathf.Max(1f, a.pixelsPerUnit);
                Vector3 origin = a.origin != null && a.origin.Length >= 2 ? new Vector3(a.origin[0], a.origin[1], 0f) : Vector3.zero;

                if (a.npcs != null)
                    foreach (var n in a.npcs)
                        if (n != null && n.px != null && n.px.Length >= 2)
                            npcPositions[string.IsNullOrEmpty(n.spawnId) ? n.characterId : n.spawnId] = origin + PxToLocal(n.px[0], n.px[1], size.x, size.y, ppu);

                if (a.interactions != null)
                    foreach (var p in a.interactions)
                        if (p != null && p.px != null && p.px.Length >= 2)
                            pointPositions[p.dialogueNodeId] = origin + PxToLocal(p.px[0], p.px[1], size.x, size.y, ppu);
            }

            var npcDb = AssetDatabase.LoadAssetAtPath<NpcSpawnDatabase>(NpcDatabasePath);
            if (npcDb != null && npcDb.npcs != null)
            {
                Undo.RecordObject(npcDb, "Move NPCs to painted areas");
                foreach (var def in npcDb.npcs)
                {
                    if (def == null) continue;
                    if (npcPositions.TryGetValue(def.Key, out var pos)) def.position = pos;
                    else report.AppendLine("⚠ NPC 没有在 areas.json 里指定位置：" + def.Key);
                }
                EditorUtility.SetDirty(npcDb);
            }

            var pointDb = AssetDatabase.LoadAssetAtPath<InteractionSpawnDatabase>(InteractionDatabasePath);
            if (pointDb != null && pointDb.points != null)
            {
                Undo.RecordObject(pointDb, "Move interactables to painted areas");
                foreach (var def in pointDb.points)
                {
                    if (def == null) continue;
                    if (pointPositions.TryGetValue(def.dialogueNodeId, out var pos)) def.position = pos;
                    else report.AppendLine("⚠ 调查点没有在 areas.json 里指定位置：" + def.displayName + "（" + def.dialogueNodeId + "）");
                }
                EditorUtility.SetDirty(pointDb);
            }
        }

        // ---------------- 工具函数 ----------------

        private static Vector3 PxToLocal(float px, float py, int width, int height, float ppu)
        {
            return new Vector3((px - width * 0.5f) / ppu, (height * 0.5f - py) / ppu, 0f);
        }

        private static bool IsWalkable(Texture2D mask, int px, int py)
        {
            // 遮罩是 RGB 图片：白色可走。Texture 的 y 轴从下往上。
            return mask.GetPixel(px, mask.height - 1 - py).r > 0.5f;
        }

        private static AreaFile LoadConfig()
        {
            if (!File.Exists(ConfigPath)) return null;
            return JsonUtility.FromJson<AreaFile>(File.ReadAllText(ConfigPath));
        }

        private static Texture2D LoadMask(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                return null;
            }
            return texture;
        }

        private static Vector2Int GetMaskSize(string path)
        {
            var mask = LoadMask(path);
            if (mask == null) return Vector2Int.zero;
            var size = new Vector2Int(mask.width, mask.height);
            UnityEngine.Object.DestroyImmediate(mask);
            return size;
        }

        private static Sprite ConfigureMapSprite(string path, float ppu)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu)) { importer.spritePixelsPerUnit = ppu; changed = true; }
            if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ) { importer.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Center)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                importer.SetTextureSettings(settings);
                changed = true;
            }

            if (changed) importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static TileBase LoadOrCreateColliderTile()
        {
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(ColliderTilePath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                Directory.CreateDirectory(Path.GetDirectoryName(ColliderTilePath));
                AssetDatabase.CreateAsset(tile, ColliderTilePath);
            }

            if (tile.colliderType != Tile.ColliderType.Grid)
            {
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
            }
            return tile;
        }

        private static CanvasGroup EnsureFader()
        {
            var canvas = UnityEngine.Object.FindObjectOfType<Canvas>(true);
            if (canvas == null) return null;

            var existing = canvas.transform.Find("AreaFader");
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject("AreaFader", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
                Undo.RegisterCreatedObjectUndo(go, "Create area fader");
                go.transform.SetParent(canvas.transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var image = go.GetComponent<Image>();
                image.color = Color.black;
                image.raycastTarget = false;
            }

            go.transform.SetAsLastSibling();
            var group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        private static bool HasSpawn(AreaConfig a, string id)
        {
            if (a.spawns == null) return false;
            foreach (var s in a.spawns) if (s != null && s.id == id) return true;
            return false;
        }

        private static string FirstSpawnId(AreaConfig a)
        {
            return a.spawns != null && a.spawns.Length > 0 && a.spawns[0] != null ? a.spawns[0].id : "";
        }

        private static void Fail(string message, bool showDialog)
        {
            Debug.LogError("[Tide Echo][Area] " + message);
            if (showDialog) EditorUtility.DisplayDialog("Tide Echo", message, "OK");
        }
    }
}
#endif
