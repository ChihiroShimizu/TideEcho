using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 一个可游玩的区域（例如码头、照相馆外）。由一张美术底图 + 碰撞层 + 出生点 + 出口组成。
    /// 同一场景里可以有多个区域，玩家通过 AreaExit 在区域之间移动。
    /// </summary>
    public class MapArea : MonoBehaviour
    {
        public string areaId;
        public string displayName;

        [Tooltip("进入该区域时的镜头大小（Orthographic Size）。近景地图用小一点的值。")]
        public float cameraSize = 5f;

        public SpriteRenderer background;

        [Tooltip("没有背景图时使用的镜头范围（世界坐标）。")]
        public Bounds fallbackBounds = new Bounds(Vector3.zero, new Vector3(20f, 12f, 0f));

        public Bounds GetCameraBounds()
        {
            if (background != null && background.sprite != null) return background.bounds;
            var b = fallbackBounds;
            b.center += transform.position;
            return b;
        }

        public bool Contains(Vector2 worldPoint)
        {
            var b = GetCameraBounds();
            return worldPoint.x >= b.min.x && worldPoint.x <= b.max.x && worldPoint.y >= b.min.y && worldPoint.y <= b.max.y;
        }

        public AreaSpawnPoint FindSpawn(string spawnId)
        {
            foreach (var spawn in GetComponentsInChildren<AreaSpawnPoint>(true))
            {
                if (spawn != null && spawn.spawnId == spawnId) return spawn;
            }
            return null;
        }
    }
}
