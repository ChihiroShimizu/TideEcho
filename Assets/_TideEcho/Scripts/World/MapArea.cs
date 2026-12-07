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

        [Tooltip("夜色遮罩强度倍数：本身画成夜景的地图、室内调低；洞穴等漆黑处可以大于 1。")]
        [Range(0f, 1.5f)] public float nightDarkness = 1f;

        [Header("光照（暗度 = baseDarkness − daylight × 室外光照）")]
        [Tooltip("完全没有室外光时有多暗。室外 = 1；礁洞 = 1；有红色安全灯的暗房低一点。")]
        [Range(0f, 1f)] public float baseDarkness = 1f;
        [Tooltip("室外的光能透进来多少。室外 = 1；礁洞只有洞口透光；暗房有一扇小窗。")]
        [Range(0f, 1f)] public float daylight = 1f;
        [Tooltip("室内：不下雨、不起雾（但亮度仍随天气变化）。")]
        public bool indoor;

        /// <summary>当前暗度 0–1（还没乘 nightDarkness）。</summary>
        public float CurrentDarkness() => Mathf.Clamp01(baseDarkness - daylight * Weather.OutsideLight());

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
