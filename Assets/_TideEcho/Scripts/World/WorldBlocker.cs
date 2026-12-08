using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 标记"不可行走"的世界碰撞（水面、建筑、树林、封锁线）。
    /// WalkableGuard 用它判断角色是否被放进了不可行走区域。
    /// </summary>
    [DisallowMultipleComponent]
    public class WorldBlocker : MonoBehaviour
    {
        public enum Kind
        {
            Water,
            Obstacle,
            Boundary
        }

        public Kind kind = Kind.Obstacle;

        private void Start() => RebuildGeometry();

        /// <summary>
        /// 瓦片碰撞（TilemapCollider2D + CompositeCollider2D）读场景后有时不会自己生成形状，
        /// 人就能直接走进海里。启动时强制重建一次，保证碰撞一定存在。
        /// </summary>
        public void RebuildGeometry()
        {
            var tile = GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
            if (tile == null) return;
            tile.enabled = false;
            tile.enabled = true;
            tile.ProcessTilemapChanges();
            var composite = GetComponent<CompositeCollider2D>();
            if (composite != null) composite.GenerateGeometry();
            if (composite != null && composite.pathCount == 0 && tile.usedByComposite)
                Debug.LogWarning("[Tide Echo] 碰撞重建后仍为空：" + name + "（" + transform.root.name + "）");
        }
    }
}
