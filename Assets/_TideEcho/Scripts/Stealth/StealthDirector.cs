using System.Collections.Generic;
using UnityEngine;
using CharacterAnim2D;

namespace TideEcho
{
    /// <summary>
    /// 潜行段（S00-04 第一夜的西岸）：
    /// - 巡查（莲司）沿路线巡逻，手电光锥 = 视野；跑步、旧渔船上跑动、摸黑在礁石滩打滑都会出声。
    /// - 看见或听见 → 怀疑值上升（头顶 ? / !），满了 = 被抓：播放该路线的被抓节点，赶回入口，这条路线拉上封锁线。
    /// - 三条路线都被封锁后再被抓 → 强制剧情。走到终点 → 终点节点。
    /// 所有数值、坐标在 Resources/Story/stealth_west.json；场景里只需要一个 StealthDirector（结构工具生成）。
    /// </summary>
    public class StealthDirector : MonoBehaviour
    {
        public string configResource = "Story/stealth_west";
        [Tooltip("封锁线贴图（空 = 程序生成的黄黑条纹）。")]
        public Sprite tapeSprite;
        public Color guardBeamColor = new Color(1f, 0.82f, 0.5f, 0.55f);

        public const string BlockedFlagPrefix = "stealth_blocked_";

        public static StealthDirector Instance { get; private set; }
        public float Suspicion => _suspicion;
        public bool IsActive => _active;

        private StealthConfig _config;
        private MapArea _area;
        private readonly List<Vector2[]> _routeZones = new List<Vector2[]>();
        private Vector2[] _darkZone;
        private Vector2[] _creakZone;
        private Vector2[] _path;
        private readonly Dictionary<string, GameObject> _blockers = new Dictionary<string, GameObject>();

        private GameObject _guard;
        private CompositeCharacterAnimator _guardAnimator;
        private Transform _guardBeam;
        private TextMesh _guardMark;
        private Direction4 _guardFacing = Direction4.Down;
        private int _pathIndex;
        private float _pauseUntil;

        private bool _active;
        private bool _returnPending;
        private float _suspicion;
        private int _currentRoute = -1;
        private float _darkDistance;
        private Vector2 _lastPlayerPos;

        private void Awake()
        {
            Instance = this;
            var asset = Resources.Load<TextAsset>(configResource);
            if (asset != null) _config = JsonUtility.FromJson<StealthConfig>(asset.text);
            if (_config == null) Debug.LogWarning("[Tide Echo][Stealth] 找不到配置 Resources/" + configResource);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_config == null) return;
            var game = TideEchoGame.Instance;
            var player = PlayerController2D.Instance;
            if (game == null || player == null) return;

            bool inArea = AreaManager.Instance != null && AreaManager.Instance.CurrentArea != null
                          && AreaManager.Instance.CurrentArea.areaId == _config.areaId;
            bool shouldBeActive = inArea && game.State.HasFlag(_config.activeFlag);
            if (shouldBeActive != _active) SetActive(shouldBeActive, player);
            if (!_active) return;

            if (DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding || AreaManager.IsTransitioning) return;

            if (_returnPending)
            {
                _returnPending = false;
                AreaManager.Instance.Travel(_config.areaId, _config.startSpawn);
                ResetGuard();
                return;
            }

            Vector2 pos = player.transform.position;
            UpdateRoute(pos);
            UpdateTerrain(player, pos);
            UpdateGuard(player, pos);

            if (_config.goal != null && _config.goal.Length >= 3)
            {
                Vector2 goal = _area.PixelToWorld(_config.goal[0], _config.goal[1]);
                float r = _config.goal[2] / Mathf.Max(1f, _area.background.sprite.pixelsPerUnit);
                if ((pos - goal).sqrMagnitude <= r * r) ReachGoal();
            }
            _lastPlayerPos = pos;
        }

        // ---------------- 激活 / 复位 ----------------

        private void SetActive(bool on, PlayerController2D player)
        {
            _active = on;
            if (on)
            {
                _area = AreaManager.Instance.CurrentArea;
                BuildGeometry();
                EnsureGuard(player);
                ResetGuard();
                RefreshBlockers();
                _lastPlayerPos = player.transform.position;
            }
            else
            {
                if (_guard != null) _guard.SetActive(false);
                foreach (var b in _blockers.Values) if (b != null) b.SetActive(false);
                player.speedMultiplier = 1f;
                _returnPending = false;
            }
        }

        private void BuildGeometry()
        {
            _routeZones.Clear();
            if (_config.routes != null)
                foreach (var r in _config.routes) _routeZones.Add(ToWorld(r.zone));
            _darkZone = ToWorld(_config.darkZone);
            _creakZone = ToWorld(_config.creakZone);
            _path = ToWorld(_config.guardPath);
        }

        private Vector2[] ToWorld(float[] flat)
        {
            if (flat == null || flat.Length < 2) return null;
            var pts = new Vector2[flat.Length / 2];
            for (int i = 0; i < pts.Length; i++) pts[i] = _area.PixelToWorld(flat[i * 2], flat[i * 2 + 1]);
            return pts;
        }

        private void EnsureGuard(PlayerController2D player)
        {
            if (_guard != null)
            {
                _guard.SetActive(true);
                return;
            }
            var prefab = Resources.Load<GameObject>(_config.guardPrefab);
            if (prefab == null)
            {
                Debug.LogWarning("[Tide Echo][Stealth] 找不到巡查 prefab：" + _config.guardPrefab);
                return;
            }

            _guard = Instantiate(prefab, transform);
            _guard.name = "StealthGuard";
            // 巡查只负责走路和看人：去掉交互（调查点组件、碰撞、提示特效）。
            foreach (var c in _guard.GetComponentsInChildren<InvestigationPoint>(true)) Destroy(c);
            foreach (var c in _guard.GetComponentsInChildren<InteractionHintVfx>(true)) Destroy(c);
            foreach (var c in _guard.GetComponentsInChildren<Collider2D>(true)) c.enabled = false;
            var visual = _guard.transform.Find("InteractionVisual");
            if (visual != null) visual.gameObject.SetActive(false);
            _guardAnimator = _guard.GetComponentInChildren<CompositeCharacterAnimator>(true);

            // 手电光锥：复制玩家的（SpriteRenderer + SpriteMask，能在夜色里挖出亮区）。
            var playerCone = player.transform.Find("FlashlightCone");
            if (playerCone != null)
            {
                var beam = Instantiate(playerCone.gameObject, _guard.transform);
                beam.name = "GuardBeam";
                beam.SetActive(true);
                var sr = beam.GetComponent<SpriteRenderer>();
                if (sr != null) sr.color = guardBeamColor;
                var tool = player.GetComponent<ToolUseSystem>();
                float baseRange = tool != null ? tool.lightRange : 2.6f;
                beam.transform.localScale = playerCone.localScale * (_config.viewRange / Mathf.Max(0.1f, baseRange));
                _guardBeam = beam.transform;
            }

            var markGo = new GameObject("SuspicionMark");
            markGo.transform.SetParent(_guard.transform, false);
            markGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            _guardMark = markGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _guardMark.font = font;
            _guardMark.fontSize = 64;
            _guardMark.characterSize = 0.06f;
            _guardMark.anchor = TextAnchor.MiddleCenter;
            _guardMark.fontStyle = FontStyle.Bold;
            var mr = markGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 500;
        }

        private void ResetGuard()
        {
            _suspicion = 0f;
            _pathIndex = 0;
            _pauseUntil = 0f;
            _darkDistance = 0f;
            if (_guard != null && _path != null && _path.Length > 0) _guard.transform.position = _path[0];
            UpdateMark();
        }

        // ---------------- 地形：礁石滩 / 旧渔船 ----------------

        private float _noiseThisFrame;

        private void UpdateRoute(Vector2 pos)
        {
            for (int i = 0; i < _routeZones.Count; i++)
            {
                if (_routeZones[i] != null && Contains(_routeZones[i], pos))
                {
                    _currentRoute = i;
                    return;
                }
            }
        }

        private void UpdateTerrain(PlayerController2D player, Vector2 pos)
        {
            _noiseThisFrame = 0f;
            var tools = player.GetComponent<ToolUseSystem>();
            bool lit = tools != null && tools.FlashlightOn;
            bool moving = player.IsMoving;

            if (moving) _noiseThisFrame = player.IsRunning ? _config.hearRunning : _config.hearWalking;
            // 雨声会盖住脚步声
            if (Weather.Current == WeatherKind.Rain) _noiseThisFrame *= 0.55f;

            bool inDark = _darkZone != null && Contains(_darkZone, pos);
            player.speedMultiplier = inDark && !lit ? _config.darkSpeedMultiplier : 1f;
            if (inDark && !lit && moving)
            {
                _darkDistance += (pos - _lastPlayerPos).magnitude;
                if (_darkDistance >= _config.slipEveryUnits)
                {
                    _darkDistance = 0f;
                    _noiseThisFrame = Mathf.Max(_noiseThisFrame, _config.slipNoise);
                    GameEvents.Toast("脚下一滑！碎石哗啦作响");
                }
            }

            bool onBoat = _creakZone != null && Contains(_creakZone, pos);
            if (onBoat && player.IsRunning) _noiseThisFrame = Mathf.Max(_noiseThisFrame, _config.creakNoise);
        }

        // ---------------- 巡查 ----------------

        // 雾里看不远，但手电光在雾里反而显眼；雨幕也会挡一点视线。
        private static float WeatherViewFactor(bool lit)
        {
            switch (Weather.Current)
            {
                case WeatherKind.Fog: return lit ? 0.9f : 0.6f;
                case WeatherKind.Rain: return 0.85f;
                default: return 1f;
            }
        }

        private void UpdateGuard(PlayerController2D player, Vector2 playerPos)
        {
            if (_guard == null || _path == null || _path.Length == 0) return;
            Vector2 g = _guard.transform.position;
            float dt = Time.deltaTime;

            var tools = player.GetComponent<ToolUseSystem>();
            bool lit = tools != null && tools.FlashlightOn;
            Vector2 toPlayer = playerPos - g;
            float dist = toPlayer.magnitude;
            // 站在暗处不容易被看见，灯下 / 打着手电很显眼（能见度来自亮度系统）
            float vis = TideLighting.Visibility(playerPos);
            float range = _config.viewRange * (lit ? _config.flashlightVisibility : Mathf.Lerp(0.45f, 1.1f, Mathf.Clamp01(vis * 1.6f))) * WeatherViewFactor(lit);
            Vector2 facing = Direction4Util.ToVector(_guardFacing);
            bool inCone = dist <= range && (dist < 0.35f || Vector2.Angle(facing, toPlayer) <= _config.viewAngle * 0.5f);
            bool heard = _noiseThisFrame > 0f && dist <= _noiseThisFrame;

            if (inCone) _suspicion += dt * (1.4f + 2.2f * (1f - dist / Mathf.Max(0.1f, range)));
            else if (heard) _suspicion += _noiseThisFrame >= _config.slipNoise - 0.01f ? 0.45f : dt * 0.9f;
            else _suspicion -= dt * 0.3f;
            _suspicion = Mathf.Clamp01(_suspicion);

            if (_suspicion >= 1f)
            {
                Caught();
                return;
            }

            if (_suspicion > 0.25f && (inCone || heard))
            {
                // 起疑：停下，转向声音 / 人影。
                if (toPlayer.sqrMagnitude > 1e-4f) _guardFacing = Direction4Util.FromVector(toPlayer.normalized, _guardFacing);
                SetGuardAnim("idle");
            }
            else if (Time.time >= _pauseUntil)
            {
                Vector2 target = _path[_pathIndex];
                Vector2 step = Vector2.MoveTowards(g, target, _config.guardSpeed * dt);
                Vector2 heading = target - g;
                if (heading.sqrMagnitude > 1e-4f) _guardFacing = Direction4Util.FromVector(heading.normalized, _guardFacing);
                _guard.transform.position = new Vector3(step.x, step.y, _guard.transform.position.z);
                SetGuardAnim("walk");
                if ((target - step).sqrMagnitude < 0.0025f)
                {
                    _pathIndex = (_pathIndex + 1) % _path.Length;
                    _pauseUntil = Time.time + _config.guardPauseSeconds;
                }
            }
            else SetGuardAnim("idle");

            if (_guardBeam != null)
                _guardBeam.localRotation = Quaternion.Euler(0f, 0f, Direction4Util.ToAngle(_guardFacing));
            UpdateMark();
        }

        private void SetGuardAnim(string action)
        {
            if (_guardAnimator != null) _guardAnimator.SetAction(action, _guardFacing);
        }

        private void UpdateMark()
        {
            if (_guardMark == null) return;
            if (_suspicion > 0.7f) { _guardMark.text = "!"; _guardMark.color = new Color(1f, 0.35f, 0.3f); }
            else if (_suspicion > 0.2f) { _guardMark.text = "?"; _guardMark.color = new Color(1f, 0.9f, 0.4f); }
            else _guardMark.text = "";
        }

        // ---------------- 被抓 / 终点 ----------------

        private void Caught()
        {
            var game = TideEchoGame.Instance;
            _suspicion = 0f;
            UpdateMark();

            int open = 0;
            if (_config.routes != null)
                foreach (var r in _config.routes)
                    if (!game.State.HasFlag(BlockedFlagPrefix + r.id)) open++;

            if (open == 0)
            {
                // 三条路都被封了：强制剧情（节点里会清掉潜行旗标）。
                game.Dialogue?.StartNode(_config.forcedNodeId);
                return;
            }

            var route = _currentRoute >= 0 && _config.routes != null && _currentRoute < _config.routes.Length ? _config.routes[_currentRoute] : null;
            if (route != null) game.State.SetFlag(BlockedFlagPrefix + route.id, true);
            RefreshBlockers();
            _returnPending = true;
            string node = route != null && !string.IsNullOrEmpty(route.caughtNodeId) ? route.caughtNodeId : "S00_04_CAUGHT";
            game.Dialogue?.StartNode(node);
        }

        private void ReachGoal()
        {
            var game = TideEchoGame.Instance;
            game.State.SetFlag(_config.activeFlag, false);
            game.Dialogue?.StartNode(_config.goalNodeId);
        }

        /// <summary>被封锁的路线：在路口拉一道黄黑封锁线（带碰撞）。</summary>
        private void RefreshBlockers()
        {
            if (_config.routes == null || _area == null) return;
            var state = TideEchoGame.Instance.State;
            foreach (var r in _config.routes)
            {
                bool blocked = state.HasFlag(BlockedFlagPrefix + r.id);
                _blockers.TryGetValue(r.id, out var go);
                if (!blocked)
                {
                    if (go != null) go.SetActive(false);
                    continue;
                }
                if (go == null && r.block != null && r.block.Length >= 4)
                {
                    go = BuildBlocker(r);
                    _blockers[r.id] = go;
                }
                if (go != null) go.SetActive(_active);
            }
        }

        private GameObject BuildBlocker(StealthRoute r)
        {
            Vector2 a = _area.PixelToWorld(r.block[0], r.block[1]);
            Vector2 b = _area.PixelToWorld(r.block[2], r.block[3]);
            var go = new GameObject("Blocker_" + r.id);
            go.transform.SetParent(transform, false);
            go.transform.position = (a + b) * 0.5f;
            Vector2 size = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = tapeSprite != null ? tapeSprite : TapeSprite();
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.sortingOrder = 5;
            return go;
        }

        private static Sprite TapeSprite()
        {
            return ProceduralSprites.Get("stealth_tape", () =>
            {
                const int n = 16;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        tex.SetPixel(x, y, ((x + y) / 4) % 2 == 0 ? new Color(0.95f, 0.78f, 0.15f, 0.95f) : new Color(0.08f, 0.08f, 0.1f, 0.95f));
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            });
        }

        private static bool Contains(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
