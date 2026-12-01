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
    }
}
