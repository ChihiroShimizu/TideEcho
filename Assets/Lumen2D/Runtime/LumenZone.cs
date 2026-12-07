using UnityEngine;

namespace Lumen2D
{
    /// <summary>
    /// 一片区域的环境光：室外 skyExposure = 1；室内按窗户多少调低；洞穴深处 ≈ 0。
    /// 没有天光、也没有灯的地方只剩 ambientFloor，基本看不见。
    /// 游戏可以用 LumenManager.SetZone 指定当前区域；没指定时取包含镜头中心、priority 最高的一个。
    /// </summary>
    public class LumenZone : MonoBehaviour
    {
        [Range(0f, 1f)] public float skyExposure = 1f;
        [Tooltip("完全没光时的最低亮度（别让画面纯黑）。")]
        public Color ambientFloor = new Color(0.025f, 0.03f, 0.05f, 1f);
        [Tooltip("天光进来后的色调（室内偏暖、洞里偏冷等）。")]
        public Color tint = Color.white;
        [Tooltip("自动选区域时用的范围（世界坐标，相对本物体）。尺寸为 0 = 不参与自动选择。")]
        public Bounds bounds;
        public int priority;

        public Color Ambient(Color sky)
        {
            var c = ambientFloor + sky * tint * skyExposure;
            c.a = 1f;
            return c;
        }

        public bool ContainsPoint(Vector2 p)
        {
            if (bounds.size.sqrMagnitude <= 0f) return false;
            var b = bounds;
            b.center += transform.position;
            return p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;
        }

        private void OnEnable() => LumenManager.Register(this);
        private void OnDisable() => LumenManager.Unregister(this);
    }
}
