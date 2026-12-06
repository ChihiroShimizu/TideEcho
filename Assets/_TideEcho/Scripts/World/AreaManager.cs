using System.Collections;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 管理场景里的所有 MapArea：区域切换（淡出 → 传送 → 切换镜头范围 → 淡入）、回溯时回到起点。
    /// </summary>
    public class AreaManager : MonoBehaviour
    {
        public static AreaManager Instance { get; private set; }
        public static bool IsTransitioning { get; private set; }

        public MapArea[] areas;
        public string startAreaId = "harbor";
        public string startSpawnId = "dock";

        [Header("References")]
        public Transform player;
        public CameraFollow2D cameraFollow;
        public CanvasGroup fader;

        [Header("Transition")]
        public float fadeSeconds = 0.25f;
        [Tooltip("到达新区域后，在这段时间内忽略出口，避免刚到就被送回去。")]
        public float arrivalCooldown = 0.5f;

        public MapArea CurrentArea { get; private set; }

        /// <summary>剧情 travel 效果已排队、还没执行（存档点要等传送完成后再拍快照）。</summary>
        public bool HasPendingTravel => !string.IsNullOrEmpty(_pendingAreaId);

        private float _ignoreExitsUntil;
        private string _pendingAreaId;
        private string _pendingSpawnId;

        private void Awake()
        {
            Instance = this;
            if (areas == null || areas.Length == 0) areas = GetComponentsInChildren<MapArea>(true);
            if (fader != null)
            {
                fader.alpha = 0f;
                fader.blocksRaycasts = false;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsTransitioning = false;
        }

        private void Start()
        {
            MapArea area = player != null ? FindAreaContaining(player.position) : null;
            if (area == null) area = GetArea(startAreaId);
            if (area != null) ApplyArea(area, true);
        }

        public MapArea GetArea(string areaId)
        {
            if (areas == null) return null;
            foreach (var area in areas)
            {
                if (area != null && area.areaId == areaId) return area;
            }
            return null;
        }

        public MapArea FindAreaContaining(Vector2 worldPoint)
        {
            if (areas == null) return null;
            foreach (var area in areas)
            {
                if (area != null && area.Contains(worldPoint)) return area;
            }
            return null;
        }

        /// <summary>
        /// 剧情请求的移动（对话效果 travel）：对话进行中先记下，对话结束、没有其他切换时再执行。
        /// </summary>
        public void RequestTravel(string areaId, string spawnId)
        {
            _pendingAreaId = areaId;
            _pendingSpawnId = spawnId;
        }

        /// <summary>回溯时丢弃剧情排队的移动（回溯自己会放置玩家）。</summary>
        public void CancelPendingTravel()
        {
            _pendingAreaId = null;
            _pendingSpawnId = null;
        }

        /// <summary>排队中的剧情移动的目的地（回溯点拍快照时用，记录“将要到达”的位置）。</summary>
        public bool TryGetPendingDestination(out string areaId, out Vector2 position)
        {
            areaId = _pendingAreaId;
            position = Vector2.zero;
            var area = string.IsNullOrEmpty(_pendingAreaId) ? null : GetArea(_pendingAreaId);
            if (area == null) return false;
            var spawn = area.FindSpawn(_pendingSpawnId);
            position = spawn != null ? (Vector2)spawn.transform.position : (Vector2)area.GetCameraBounds().center;
            return true;
        }

        private void Update()
        {
            if (string.IsNullOrEmpty(_pendingAreaId)) return;
            if (DialogueManager.IsDialogueActive || IsTransitioning) return;
            string area = _pendingAreaId, spawn = _pendingSpawnId;
            _pendingAreaId = null;
            _pendingSpawnId = null;
            _ignoreExitsUntil = 0f;
            Travel(area, spawn);
        }

        /// <summary>走进出口时调用：带淡入淡出的区域切换。</summary>
        public void Travel(string areaId, string spawnId)
        {
            if (IsTransitioning || Time.time < _ignoreExitsUntil) return;
            if (DialogueManager.IsDialogueActive) return;
            if (GetArea(areaId) == null)
            {
                Debug.LogWarning("[Tide Echo][Area] 找不到区域：" + areaId);
                return;
            }
            StartCoroutine(TravelRoutine(areaId, spawnId));
        }

        private IEnumerator TravelRoutine(string areaId, string spawnId)
        {
            IsTransitioning = true;
            yield return Fade(1f);
            PlaceAt(areaId, spawnId);
            yield return null;
            yield return Fade(0f);
            IsTransitioning = false;
        }

        /// <summary>立即把玩家放到指定区域的出生点（回溯、读档、剧情传送用）。</summary>
        public bool PlaceAt(string areaId, string spawnId)
        {
            var area = GetArea(areaId);
            if (area == null)
            {
                Debug.LogWarning("[Tide Echo][Area] 找不到区域：" + areaId);
                return false;
            }

            var spawn = area.FindSpawn(spawnId);
            Vector3 position = spawn != null ? spawn.transform.position : area.GetCameraBounds().center;

            if (player != null)
            {
                var guard = player.GetComponent<WalkableGuard>();
                if (guard != null) guard.Teleport(position);
                else player.position = new Vector3(position.x, position.y, player.position.z);
            }

            ApplyArea(area, true);
            _ignoreExitsUntil = Time.time + arrivalCooldown;
            return true;
        }

        /// <summary>读档用：把玩家放到指定区域内的某个位置，并切换镜头范围。</summary>
        public bool PlaceAtPosition(string areaId, Vector2 position)
        {
            var area = !string.IsNullOrEmpty(areaId) ? GetArea(areaId) : FindAreaContaining(position);
            if (area == null) area = FindAreaContaining(position);
            if (area == null) return false;

            if (player != null)
            {
                var guard = player.GetComponent<WalkableGuard>();
                if (guard != null) guard.Teleport(position);
                else player.position = new Vector3(position.x, position.y, player.position.z);
            }

            ApplyArea(area, true);
            _ignoreExitsUntil = Time.time + arrivalCooldown;
            return true;
        }

        private void ApplyArea(MapArea area, bool snapCamera)
        {
            CurrentArea = area;

            if (cameraFollow != null)
            {
                var cam = cameraFollow.GetComponent<Camera>();
                if (cam != null && area.cameraSize > 0f) cam.orthographicSize = area.cameraSize;
                cameraFollow.SetBounds(area.GetCameraBounds());
                if (snapCamera) cameraFollow.SnapToTarget();
            }

            var game = TideEchoGame.Instance;
            if (game != null)
            {
                game.State.SetLocation(area.displayName);
            }
        }

        private IEnumerator Fade(float target)
        {
            if (fader == null) yield break;

            fader.blocksRaycasts = true;
            float start = fader.alpha;
            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, fadeSeconds);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                fader.alpha = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }

            fader.alpha = target;
            fader.blocksRaycasts = target > 0.01f;
        }
    }
}
