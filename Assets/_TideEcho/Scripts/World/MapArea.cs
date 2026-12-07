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

        [Tooltip("室内：不下雨、不起雾（亮度由 lightingZone 决定）。")]
        public bool indoor;

        [Tooltip("这片区域的亮度设置（Lumen2D）：能吃到多少天光、最低亮度。灯是子物体 Lights 下的 LumenLight。")]
        public Lumen2D.LumenZone lightingZone;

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

        /// <summary>地图像素坐标（左上角为原点，和 Tools/MapAuthoring 一致）→ 世界坐标。</summary>
        public Vector2 PixelToWorld(float px, float py)
        {
            if (background == null || background.sprite == null) return (Vector2)transform.position + new Vector2(px, -py) * 0.025f;
            var b = background.bounds;
            float ppu = background.sprite.pixelsPerUnit;
            return new Vector2(b.min.x + px / ppu, b.max.y - py / ppu);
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
