using UnityEngine;

namespace TideEcho
{
    /// <summary>区域出口：玩家走进触发框后，切换到目标区域的目标出生点。</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class AreaExit : MonoBehaviour
    {
        public string targetAreaId;
        public string targetSpawnId;

        private void Reset()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var body = other.attachedRigidbody;
            if (body == null || body.GetComponent<PlayerController2D>() == null) return;
            if (AreaManager.Instance != null) AreaManager.Instance.Travel(targetAreaId, targetSpawnId);
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider2D>();
            if (box == null) return;
            Gizmos.color = new Color(0.1f, 0.6f, 1f, 0.35f);
            Gizmos.DrawCube(transform.TransformPoint(box.offset), box.size);
        }
    }
}
