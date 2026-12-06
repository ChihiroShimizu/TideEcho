using UnityEngine;

namespace TideEcho
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        public Transform target;
        public Vector2 boundsCenter;
        public Vector2 boundsSize = new Vector2(32f, 20f);
        public float followSharpness = 12f;

        private Camera _camera;
        // 跟随位置与震屏偏移分开存，震屏不会影响跟随的平滑。
        private Vector3 _followPosition;
        private bool _hasFollowPosition;
        private float _shakeUntil;
        private float _shakeDuration;
        private float _shakeMagnitude;

        /// <summary>震屏（不受 timeScale 影响）。多次调用取更强、更久的一次。</summary>
        public void Shake(float duration, float magnitude)
        {
            float until = Time.unscaledTime + duration;
            if (until > _shakeUntil) { _shakeUntil = until; _shakeDuration = Mathf.Max(0.01f, duration); }
            _shakeMagnitude = Mathf.Max(_shakeMagnitude * (Time.unscaledTime < _shakeUntil ? 1f : 0f), magnitude);
        }
private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (target == null) return;
            if (_camera == null) _camera = GetComponent<Camera>();

            Vector3 desired = target.position;
            desired.z = transform.position.z;
            desired.x = ClampX(desired.x);
            desired.y = ClampY(desired.y);

            if (!_hasFollowPosition) { _followPosition = transform.position; _hasFollowPosition = true; }
            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            _followPosition = Vector3.Lerp(_followPosition, desired, t);

            Vector3 offset = Vector3.zero;
            float remaining = _shakeUntil - Time.unscaledTime;
            if (remaining > 0f)
            {
                float k = remaining / _shakeDuration; // 逐渐减弱
                offset = (Vector3)(Random.insideUnitCircle * _shakeMagnitude * k);
            }
            else
            {
                _shakeMagnitude = 0f;
            }
            transform.position = _followPosition + offset;
        }

        private float ClampX(float x)
        {
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;
            float min = boundsCenter.x - boundsSize.x * 0.5f + halfWidth;
            float max = boundsCenter.x + boundsSize.x * 0.5f - halfWidth;
            return min > max ? boundsCenter.x : Mathf.Clamp(x, min, max);
        }

        private float ClampY(float y)
        {
            float halfHeight = _camera.orthographicSize;
            float min = boundsCenter.y - boundsSize.y * 0.5f + halfHeight;
            float max = boundsCenter.y + boundsSize.y * 0.5f - halfHeight;
            return min > max ? boundsCenter.y : Mathf.Clamp(y, min, max);
        }

        /// <summary>立即把镜头放到目标位置（区域切换、回溯后使用，避免镜头从远处滑过来）。</summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            if (_camera == null) _camera = GetComponent<Camera>();
            Vector3 p = target.position;
            transform.position = new Vector3(ClampX(p.x), ClampY(p.y), transform.position.z);
            _followPosition = transform.position;
            _hasFollowPosition = true;
        }

        public void SetBounds(Bounds bounds)
        {
            boundsCenter = bounds.center;
            boundsSize = bounds.size;
        }
    }
}
