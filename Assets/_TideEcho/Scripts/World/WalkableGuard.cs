using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 防穿越保护：每个物理帧检查角色脚下是否落在 WorldBlocker 内（例如被演出、回溯或传送直接放进水里），
    /// 如果是，就把角色送回最近一次站在可行走区域的位置。
    /// 正常移动由碰撞体阻挡；这个组件只处理"已经在里面"的情况。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DisallowMultipleComponent]
    public class WalkableGuard : MonoBehaviour
    {
        [Tooltip("用于取脚下位置的碰撞体。留空则使用本物体上的 Collider2D。")]
        public Collider2D bodyCollider;

        [Tooltip("脚下检测点相对碰撞体中心的偏移。")]
        public Vector2 feetOffset = Vector2.zero;

        private Rigidbody2D _rb;
        private Vector2 _lastSafePosition;
        private bool _hasSafePosition;
        private readonly Collider2D[] _hits = new Collider2D[8];

        public Vector2 LastSafePosition => _lastSafePosition;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
        }

        private void FixedUpdate()
        {
            if (IsFeetInsideBlocker())
            {
                if (_hasSafePosition)
                {
                    _rb.position = _lastSafePosition;
                    _rb.velocity = Vector2.zero;
                    transform.position = new Vector3(_lastSafePosition.x, _lastSafePosition.y, transform.position.z);
                }
                return;
            }

            _lastSafePosition = _rb.position;
            _hasSafePosition = true;
        }

        /// <summary>剧情/回溯传送时使用：直接把目标点记为安全点。</summary>
        public void Teleport(Vector2 position)
        {
            _rb.position = position;
            _rb.velocity = Vector2.zero;
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            _lastSafePosition = position;
            _hasSafePosition = true;
        }

        public bool IsFeetInsideBlocker()
        {
            Vector2 feet = GetFeetPoint();

            // 不在任何区域范围内（例如剧情用了旧地图的坐标）也视为不可站立。
            var areas = AreaManager.Instance;
            if (areas != null && areas.areas != null && areas.areas.Length > 0 && areas.FindAreaContaining(feet) == null)
                return true;

            int count = Physics2D.OverlapPointNonAlloc(feet, _hits);
            for (int i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (hit == null || hit.isTrigger) continue;
                if (hit.attachedRigidbody == _rb) continue;
                if (hit.GetComponentInParent<WorldBlocker>() != null) return true;
            }
            return false;
        }

        private Vector2 GetFeetPoint()
        {
            Vector2 center = bodyCollider != null ? (Vector2)bodyCollider.bounds.center : _rb.position;
            return center + feetOffset;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            var col = bodyCollider != null ? bodyCollider : GetComponent<Collider2D>();
            Vector3 center = col != null ? col.bounds.center : transform.position;
            Gizmos.DrawWireSphere(center + (Vector3)feetOffset, 0.08f);
        }
    }
}
