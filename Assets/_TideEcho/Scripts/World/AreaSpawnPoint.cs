using UnityEngine;

namespace TideEcho
{
    /// <summary>区域内的出生点（进入区域、回溯时玩家出现的位置）。</summary>
    public class AreaSpawnPoint : MonoBehaviour
    {
        public string spawnId = "default";

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 0.5f);
        }
    }
}
