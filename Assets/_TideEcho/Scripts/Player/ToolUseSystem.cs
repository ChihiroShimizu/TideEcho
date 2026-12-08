using System.Collections;
using UnityEngine;
using CharacterAnim2D;

namespace TideEcho
{
    /// <summary>
    /// 装备的“使用”：动画 + 特效 + 对面前的工具目标生效。
    ///   旧相机：快门动画 → 全屏白闪 + 闪光特效 → 拍下面前的“需要相机”的点（回声残影等）
    ///   撬棍：挥击动画 → 火花 + 震屏 → 撬开面前的“需要撬棍”的点
    ///   手电筒：Q 开关；光锥在夜色里挖出亮区，照到的“隐藏线索”才会显形、可以调查
    ///   裂纹贝壳：共鸣光环（记录异常）
    /// 光锥是玩家 prefab 里的子物体（FlashlightCone：SpriteRenderer + SpriteMask）。
    /// </summary>
    public class ToolUseSystem : MonoBehaviour
    {
        [Header("范围")]
        public float useRange = 1.6f;
        [Range(0f, 1f)] public float facingDot = 0.35f;
        public float lightRange = 2.6f;
        public float lightHalfAngle = 28f;

        [Header("手电筒（玩家子物体）")]
        public Transform flashlightCone;
        public Vector2 flashlightOffset = new Vector2(0f, -0.15f);

        [Header("节奏（秒）")]
        public float cameraShutterDelay = 0.14f;
        public float meleeHitDelay = 0.16f;

        [Header("手电电量（0–1）")]
        [Tooltip("打开时每秒消耗。默认约 75 秒耗尽。")]
        public float batteryDrainPerSecond = 1f / 75f;
        [Tooltip("关闭时每秒恢复（不会卡死，只是要等）。")]
        public float batteryRechargePerSecond = 1f / 60f;

        public bool FlashlightOn { get; private set; }
        public float Battery { get; private set; } = 1f;

        private void Update()
        {
            float before = Battery;
            if (FlashlightOn)
            {
                Battery = Mathf.Max(0f, Battery - batteryDrainPerSecond * Time.deltaTime);
                if (Battery <= 0f)
                {
                    SetFlashlight(false);
                    GameEvents.Toast("手电没电了……关掉一会儿会慢慢恢复");
                }
            }
            else
            {
                Battery = Mathf.Min(1f, Battery + batteryRechargePerSecond * Time.deltaTime);
            }
        }

        public void RefillBattery() => Battery = 1f;

        private PlayerController2D _player;
        private PlayerToolController _tools;
        private CompositeCharacterAnimator _animator;

        private void Awake()
        {
            _player = GetComponent<PlayerController2D>();
            _tools = GetComponent<PlayerToolController>();
            _animator = GetComponent<CompositeCharacterAnimator>();
            if (flashlightCone == null)
            {
                var t = transform.Find("FlashlightCone");
                if (t != null) flashlightCone = t;
            }
            SetFlashlight(false);
        }

        private void OnEnable()
        {
            GameEvents.EquipmentChanged += OnEquipmentChanged;
            GameEvents.InventoryChanged += OnEquipmentChanged;
        }

        private void OnDisable()
        {
            GameEvents.EquipmentChanged -= OnEquipmentChanged;
            GameEvents.InventoryChanged -= OnEquipmentChanged;
        }

        // 换下手电或手电被回溯清掉时自动关灯。
        private void OnEquipmentChanged()
        {
            if (FlashlightOn && (_tools == null || _tools.equippedTool != ToolType.Flashlight || !_tools.HasEquippedTool()))
                SetFlashlight(false);
        }

        /// <summary>按下使用键（Q / 鼠标左键）。返回动作时长，用于短暂锁定移动。</summary>
        public float Use(Direction4 facing)
        {
            if (_tools == null || !_tools.HasEquippedTool())
            {
                GameEvents.Toast("未装备可使用的道具（1-4 切换）");
                return 0f;
            }

            switch (_tools.equippedTool)
            {
                case ToolType.Camera:
                    StartCoroutine(CameraShot(facing));
                    return 0.45f;
                case ToolType.Melee:
                    StartCoroutine(MeleeSwing(facing));
                    return 0.4f;
                case ToolType.Flashlight:
                    if (!FlashlightOn && Battery < 0.05f)
                    {
                        GameEvents.Toast("电量不够，等一会儿");
                        return 0.1f;
                    }
                    SetFlashlight(!FlashlightOn);
                    _animator?.PlayActionOnce("flashlight", facing, 0.3f);
                    GameEvents.Toast(FlashlightOn ? "打开手电筒" : "关闭手电筒");
                    return 0.15f;
                case ToolType.Relic:
                    _animator?.PlayActionOnce("relic_cast", facing, 0.6f);
                    VfxPool.RelicPulse(transform);
                    TideEchoGame.Instance?.Notebook?.AddEntry("裂纹贝壳微微发光，潮声像从背后传来。");
                    return 0.5f;
                default:
                    _animator?.PlayActionOnce(_tools.GetUseActionName(), facing, 0.4f);
                    return 0.4f;
            }
        }

        private IEnumerator CameraShot(Direction4 facing)
        {
            _animator?.PlayActionOnce("camera_shot_flash", facing, 0.45f);
            yield return new WaitForSeconds(cameraShutterDelay);

            Vector3 front = FrontPoint(facing, 0.55f);
            ScreenFlash.Instance?.Flash(Color.white, 0.75f, 0.28f);
            VfxPool.CameraFlash(front);

            StartCoroutine(FlashBurst(front));
            // 闪光灯一闪：前方漆黑里藏着的东西会短暂显形。
            int revealed = RevealHidden(front, 2.4f, 2.5f);

            var target = FindTarget(ToolType.Camera, facing);
            if (target != null) target.TryUseTool(ToolType.Camera);
            else if (revealed > 0) GameEvents.Toast("闪光灯一闪，黑暗里有什么东西反了一下光——");
            else GameEvents.Toast("咔嚓——取景框里什么也没有。");
        }

        private IEnumerator MeleeSwing(Direction4 facing)
        {
            _animator?.PlayActionOnce("melee_attack", facing, 0.4f);
            yield return new WaitForSeconds(meleeHitDelay);

            var target = FindTarget(ToolType.Melee, facing);
            Vector3 hitPoint = target != null ? target.transform.position : FrontPoint(facing, 0.6f);
            VfxPool.ImpactSpark(hitPoint);
            var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
            cam?.Shake(0.14f, target != null ? 0.09f : 0.04f);

            if (target != null) target.TryUseTool(ToolType.Melee);
        }

        [Header("看不看得见")]
        [Tooltip("某点能见度（亮度系统给出，0–1）达到这个值，“要照亮才看得见”的点才显形。")]
        [Range(0f, 1f)] public float revealVisibility = 0.38f;

        [Header("手电光（Lumen2D）")]
        public float flashlightRadius = 4f;
        public float flashlightIntensity = 1.6f;
        public Color flashlightColor = new Color(1f, 0.95f, 0.82f);

        private Lumen2D.LumenLight _flashlight;

        private Lumen2D.LumenLight Flashlight
        {
            get
            {
                if (_flashlight != null) return _flashlight;
                var go = new GameObject("FlashlightLight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = flashlightOffset;
                _flashlight = go.AddComponent<Lumen2D.LumenLight>();
                _flashlight.shape = Lumen2D.LumenLightShape.Cone;
                _flashlight.mode = Lumen2D.LumenLightMode.Always;
                _flashlight.inner = 0.3f;
                _flashlight.on = FlashlightOn;
                return _flashlight;
            }
        }

        private void LateUpdate()
        {
            if (_player == null) return;

            var facing = _player.Facing;
            var fl = Flashlight;
            fl.on = FlashlightOn;
            fl.radius = flashlightRadius;
            fl.intensity = flashlightIntensity;
            fl.color = flashlightColor;
            fl.coneAngle = lightHalfAngle * 2f;
            Vector2 fv = Direction4Util.ToVector(facing);
            fl.direction = Mathf.Atan2(fv.y, fv.x) * Mathf.Rad2Deg;
            fl.transform.localPosition = flashlightOffset;

            // 需要照亮才显形的点：看这一点的能见度（天光、灯、手电、璃的手机……都算进去）。
            var points = InvestigationPoint.All;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (p == null || !p.hiddenUntilLit || !p.isActiveAndEnabled) continue;
                p.SetLit(TideLighting.Visibility(p.transform.position) >= revealVisibility);
            }
        }

        // 相机闪光：一瞬间把周围照亮。
        private IEnumerator FlashBurst(Vector3 at)
        {
            var go = new GameObject("CameraFlashLight");
            go.transform.position = at;
            var l = go.AddComponent<Lumen2D.LumenLight>();
            l.mode = Lumen2D.LumenLightMode.Always;
            l.radius = 3.2f;
            l.inner = 0.25f;
            l.color = new Color(0.92f, 0.96f, 1f);
            const float dur = 0.45f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                l.intensity = 2.2f * (1f - t / dur);
                yield return null;
            }
            Destroy(go);
        }

        private int RevealHidden(Vector3 center, float radius, float seconds)
        {
            int count = 0;
            var points = InvestigationPoint.All;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (p == null || !p.hiddenUntilLit || !p.isActiveAndEnabled || p.IsConsumed) continue;
                if (Vector2.Distance(p.transform.position, center) > radius) continue;
                p.FlashReveal(seconds);
                count++;
            }
            return count;
        }

        private void SetFlashlight(bool on)
        {
            FlashlightOn = on;
            if (flashlightCone != null) flashlightCone.gameObject.SetActive(false);   // 旧的遮罩光锥，已由 Lumen2D 手电光代替
            if (_flashlight != null) _flashlight.on = on;
            // 关灯后由 LateUpdate 按环境光 / 其他光源重新判断。
        }

        private Vector3 FrontPoint(Direction4 facing, float distance)
        {
            return transform.position + (Vector3)(Direction4Util.ToVector(facing) * distance);
        }

        /// <summary>面前（朝向夹角内、使用范围内）最近的、需要这件工具的点。</summary>
        private InvestigationPoint FindTarget(ToolType tool, Direction4 facing)
        {
            Vector2 origin = transform.position;
            Vector2 dir = Direction4Util.ToVector(facing);
            InvestigationPoint best = null;
            float bestDistance = float.MaxValue;
            var points = InvestigationPoint.All;
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (p == null || p.requiredTool != tool || !p.CanBeUsedWith(tool)) continue;
                Vector2 to = (Vector2)p.transform.position - origin;
                float d = to.magnitude;
                if (d > useRange) continue;
                if (d > 0.35f && Vector2.Dot(to / d, dir) < facingDot) continue;
                if (d < bestDistance) { bestDistance = d; best = p; }
            }
            return best;
        }
    }
}
