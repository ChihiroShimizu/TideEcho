using UnityEngine;
using UnityEngine.EventSystems;
using CharacterAnim2D;
using DialogueStage;

namespace TideEcho
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController2D : MonoBehaviour
    {
        public float walkSpeed = 3.2f;
        public float runSpeed = 5.2f;
        public float actionMoveMultiplier = 0.55f;
        public float interactRadius = 1.1f;
        public LayerMask interactableMask;

        public CompositeCharacterAnimator characterAnimator;
        public PlayerToolController toolController;

        private Rigidbody2D _rb;
        private Vector2 _moveInput;
        private Direction4 _facing = Direction4.Down;
        private ToolUseSystem _toolUse;

        public Direction4 Facing => _facing;
        /// <summary>
        /// 脚本驱动的走路方向（自动试玩等工具用）：不为零时按这个方向播走路动画。位置由调用方自己移动。
        /// </summary>
        [HideInInspector] public Vector2 scriptedWalk;
        private bool _wasDirected;

        public static PlayerController2D Instance { get; private set; }
        /// <summary>本帧是否在移动 / 跑动（潜行的脚步声用）。</summary>
        public bool IsMoving => _moveInput.sqrMagnitude > 0.01f && !IsInputLocked();
        public bool IsRunning => IsMoving && Input.GetKey(KeyCode.LeftShift);
        /// <summary>外部减速（例如摸黑走礁石滩）。1 = 正常。</summary>
        [HideInInspector] public float speedMultiplier = 1f;
        private float _actionUntil;
        private float _inputLockedUntil;

        private void Awake()
        {
            Instance = this;
            _rb = GetComponent<Rigidbody2D>();
            if (characterAnimator == null) characterAnimator = GetComponent<CompositeCharacterAnimator>();
            if (toolController == null) toolController = GetComponent<PlayerToolController>();
            if (toolController == null) toolController = gameObject.AddComponent<PlayerToolController>();
            _toolUse = GetComponent<ToolUseSystem>();
            if (_toolUse == null) _toolUse = gameObject.AddComponent<ToolUseSystem>();
        }

        private void Update()
        {
            ReadInput();
            UpdateAnimation();
        }

        private void FixedUpdate()
        {
            if (IsInputLocked())
            {
                _rb.velocity = Vector2.zero;
                return;
            }

            float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
            if (Time.time < _actionUntil) speed *= actionMoveMultiplier;
            speed *= speedMultiplier;
            _rb.velocity = _moveInput.normalized * speed;
        }

        private void ReadInput()
        {
            if (IsInputLocked())
            {
                _moveInput = Vector2.zero;
                return;
            }

            _moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (_moveInput.sqrMagnitude > 0.01f) _facing = Direction4Util.FromVector(_moveInput, _facing);

            if (Input.GetKeyDown(KeyCode.Alpha1)) toolController.SelectSlot(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) toolController.SelectSlot(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) toolController.SelectSlot(2);
            if (Input.GetKeyDown(KeyCode.Alpha4)) toolController.SelectSlot(3);
            if (Input.GetKeyDown(KeyCode.Alpha0)) toolController.Unequip();

            if (Input.GetKeyDown(KeyCode.E))
            {
                TryInteract();
                if (IsInputLocked()) return;
            }

            bool clickOnUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (Input.GetKeyDown(KeyCode.Q) || (Input.GetMouseButtonDown(0) && !clickOnUi)) UseEquippedTool();

            // 手动回溯只用于调试（编辑器 / Development Build）。
            if (Debug.isDebugBuild && Input.GetKeyDown(KeyCode.R))
            {
                TideEchoGame.Instance?.TimeLoop?.TriggerRewind("手动测试回溯：玩家按下 R");
            }
        }

        private void UpdateAnimation()
        {
            if (characterAnimator == null) return;

            // 对话 / 演出进行中，动画交给演出（ReusableCinematicActor 播 walk_方向、转身、动作）。
            // 这里每帧写 idle 会把演出里的走路动画盖掉，人物看起来就是在平移。
            var director = ReusableCinematicDirector.Instance;
            bool cinematic = director != null && director.IsActive;
            if (DialogueManager.IsDialogueActive || cinematic)
            {
                // 普通对话框（不是演出）开始时停下脚步：按 E 时如果正在走，不要一直播走路
                if (!_wasDirected && !cinematic) characterAnimator.SetAction("idle", _facing);
                _wasDirected = true;
                return;
            }
            if (_wasDirected)
            {
                // 演出结束：沿用演出最后的朝向，不要突然转回演出前的方向
                _wasDirected = false;
                var adapter = GetComponent<CharacterAnim2D.DialogueStageIntegration.CompositeAnimatorCinematicAdapter>();
                if (adapter != null) _facing = adapter.facing;
            }

            if (scriptedWalk.sqrMagnitude > 0.0001f)
            {
                _facing = Direction4Util.FromVector(scriptedWalk, _facing);
                characterAnimator.SetAction("walk", _facing);
                return;
            }

            bool moving = _moveInput.sqrMagnitude > 0.01f;
            bool running = moving && Input.GetKey(KeyCode.LeftShift);
            string action = moving ? (running ? "run" : "walk") : "idle";
            if (_toolUse != null && _toolUse.FlashlightOn && !running)
            {
                // 打着手电：用举手电的走路 / 站立帧（没有这套图的角色保持普通动作）
                string lit = moving ? "walk_flashlight" : "flashlight";
                if (characterAnimator.HasAction(lit)) action = lit;
            }
            characterAnimator.SetAction(action, _facing);
        }

        private void TryInteract()
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, interactRadius, interactableMask);
            IInteractable nearest = null;
            float nearestDistance = float.MaxValue;

            foreach (var hit in hits)
            {
                if (hit == null || hit.attachedRigidbody == _rb) continue;

                var interactable = hit.GetComponent<IInteractable>();
                if (interactable == null) continue;

                float distance = Vector2.Distance(transform.position, hit.transform.position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = interactable;
                }
            }

            if (nearest == null)
            {
                GameEvents.Toast("附近没有可交互对象");
                return;
            }

            _actionUntil = Time.time + 0.18f;
            _inputLockedUntil = Time.time + 0.18f;
            nearest.Interact(this);
        }

        private void UseEquippedTool()
        {
            if (_toolUse == null) return;
            float lockSeconds = _toolUse.Use(_facing);
            if (lockSeconds <= 0f) return;
            _actionUntil = Time.time + lockSeconds;
            _inputLockedUntil = Time.time + lockSeconds;
        }

        private bool IsInputLocked()
        {
            if (Time.time < _inputLockedUntil) return true;
            if (Time.frameCount <= DialogueManager.LastClosedFrame) return true;
            if (AreaManager.IsTransitioning || TimeLoopManager.IsRewinding) return true;
            if (InventoryPanelController.IsOpen) return true;
            if (StoryUi.ModalOpen) return true;
            if (DialogueManager.IsDialogueActive) return true;

            var cinematicDirector = ReusableCinematicDirector.Instance;
            return cinematicDirector != null && cinematicDirector.IsActive;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
