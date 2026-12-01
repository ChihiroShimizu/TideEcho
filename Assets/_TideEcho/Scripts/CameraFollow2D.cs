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

            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desired, t);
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
        }

        public void SetBounds(Bounds bounds)
        {
            boundsCenter = bounds.center;
            boundsSize = bounds.size;
        }
    }
}
