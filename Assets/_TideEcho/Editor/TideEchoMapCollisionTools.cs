#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace TideEcho.EditorTools
{
    using TideEcho;

    /// <summary>
    /// 地图碰撞迁移（M1）。
    ///
    /// 旧做法：一层 Collision_Air_Walls（CompositeCollider2D = Outlines，是"空心"的边线），
    ///        再加 12 个手写坐标的 NoWalk 方块。角色一旦被放进碰撞区域内部（演出移动、传送、回溯），
    ///        边线挡不住，就能在水面上自由走动；手写方块也和画面对不上。
    ///
    /// 新做法：碰撞直接来自画好的 Tile：
    ///        Collision_Water     —— 水面格子
    ///        Collision_Obstacles —— 建筑、树林、封锁线等
    ///        两层都用 CompositeCollider2D = Polygons（实心），并挂 WorldBlocker。
    ///        以后改地图：用 Tile Palette 在这两层上画/擦即可，碰撞自动跟着变，不需要再改代码坐标。
    /// </summary>
    public static class TideEchoMapCollisionTools
    {
        public const string GridName = "Tilemap_ChapterOne_Harbor";
        public const string LegacyCollisionLayer = "Collision_Air_Walls";
        public const string LegacyBlockersRoot = "World_Navigation_Blockers";
        public const string WaterLayer = "Collision_Water";
        public const string ObstacleLayer = "Collision_Obstacles";

        [MenuItem("Tide Echo/Map/Split Collision Layers (Water + Obstacles)")]
        public static void SplitCollisionLayersInOpenScene()
        {
            var grid = GameObject.Find(GridName);
            if (grid == null)
            {
                EditorUtility.DisplayDialog("Tide Echo", "当前场景里找不到 " + GridName + "。请先打开 Demo_TideEcho.unity。", "OK");
                return;
            }

            var result = SplitCollisionLayers(grid.transform);
            int guards = AddWalkableGuardToPlayers();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("Tide Echo",
                "碰撞层已拆分：\n" +
                "水面格子：" + result.water + "\n" +
                "障碍格子：" + result.obstacles + "\n" +
                "已删除旧的 " + LegacyCollisionLayer + " 和 " + LegacyBlockersRoot + "\n" +
                "已为 " + guards + " 个玩家物体添加 WalkableGuard\n\n" +
                "请在 Scene 视图检查后保存场景（Cmd+S）。",
                "OK");
        }

        public struct SplitResult
        {
            public int water;
            public int obstacles;
        }

        /// <summary>把旧的单层碰撞按格子类型拆成水面层和障碍层，并删除旧层与手写 NoWalk 方块。</summary>
        public static SplitResult SplitCollisionLayers(Transform grid)
        {
            var result = new SplitResult();
            var legacy = FindTilemap(grid, LegacyCollisionLayer);
            var ground = FindTilemap(grid, "Ground");
            var details = FindTilemap(grid, "Details");

            var water = GetOrCreateCollisionLayer(grid, WaterLayer, WorldBlocker.Kind.Water);
            var obstacles = GetOrCreateCollisionLayer(grid, ObstacleLayer, WorldBlocker.Kind.Obstacle);

            if (legacy != null)
            {
                Undo.RegisterCompleteObjectUndo(water, "Split collision layers");
                Undo.RegisterCompleteObjectUndo(obstacles, "Split collision layers");
                water.ClearAllTiles();
                obstacles.ClearAllTiles();

                legacy.CompressBounds();
                foreach (var cell in legacy.cellBounds.allPositionsWithin)
                {
                    var tile = legacy.GetTile(cell);
                    if (tile == null) continue;

                    EnsureGridCollider(tile);
                    bool isWater = IsWaterTile(ground != null ? ground.GetTile(cell) : null)
                                   || IsWaterTile(details != null ? details.GetTile(cell) : null);

                    if (isWater)
                    {
                        water.SetTile(cell, tile);
                        result.water++;
                    }
                    else
                    {
                        obstacles.SetTile(cell, tile);
                        result.obstacles++;
                    }
                }

                water.CompressBounds();
                obstacles.CompressBounds();
                Undo.DestroyObjectImmediate(legacy.gameObject);
            }
            else
            {
                Debug.LogWarning("[Tide Echo][Map] 没有找到 " + LegacyCollisionLayer + "，可能已经迁移过。只检查碰撞层设置。");
            }

            var blockers = GameObject.Find(LegacyBlockersRoot);
            if (blockers != null) Undo.DestroyObjectImmediate(blockers);

            MarkBoundaryWalls();
            return result;
        }

        private static Tilemap FindTilemap(Transform grid, string name)
        {
            var t = grid.Find(name);
            return t != null ? t.GetComponent<Tilemap>() : null;
        }

        private static bool IsWaterTile(TileBase tile)
        {
            return tile != null && tile.name.ToLowerInvariant().Contains("water");
        }

        private static void EnsureGridCollider(TileBase tileBase)
        {
            if (tileBase is Tile tile && tile.colliderType != Tile.ColliderType.Grid)
            {
                tile.colliderType = Tile.ColliderType.Grid;
                EditorUtility.SetDirty(tile);
            }
        }

        private static Tilemap GetOrCreateCollisionLayer(Transform grid, string name, WorldBlocker.Kind kind)
        {
            var existing = grid.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create collision layer");
                go.transform.SetParent(grid, false);
            }

            var tilemap = GetOrAdd<Tilemap>(go);
            var renderer = GetOrAdd<TilemapRenderer>(go);
            renderer.enabled = false;
            renderer.sortingOrder = -5;

            var body = GetOrAdd<Rigidbody2D>(go);
            body.bodyType = RigidbodyType2D.Static;

            var tileCollider = GetOrAdd<TilemapCollider2D>(go);
            tileCollider.usedByComposite = true;

            var composite = GetOrAdd<CompositeCollider2D>(go);
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.generationType = CompositeCollider2D.GenerationType.Synchronous;

            var blocker = GetOrAdd<WorldBlocker>(go);
            blocker.kind = kind;

            return tilemap;
        }

        private static void MarkBoundaryWalls()
        {
            var walls = GameObject.Find("World_Boundary_Air_Walls");
            if (walls == null) return;
            var blocker = GetOrAdd<WorldBlocker>(walls);
            blocker.kind = WorldBlocker.Kind.Boundary;
        }

        private static int AddWalkableGuardToPlayers()
        {
            int count = 0;
            foreach (var player in Object.FindObjectsOfType<PlayerController2D>(true))
            {
                if (player.GetComponent<WalkableGuard>() != null) continue;
                Undo.AddComponent<WalkableGuard>(player.gameObject);
                count++;
            }
            return count;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }
    }
}
#endif
