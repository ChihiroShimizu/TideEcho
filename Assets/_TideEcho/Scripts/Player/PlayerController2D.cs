using UnityEngine;
using UnityEngine.EventSystems;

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
        private float _actionUntil;
        private float _inputLockedUntil;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            if (characterAnimator == null) characterAnimator = GetComponent<CompositeCharacterAnimator>();
            if (toolController == null) toolController = GetComponent<PlayerToolController>();
            if (toolController == null) toolController = gameObject.AddComponent<PlayerToolController>();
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

            bool moving = _moveInput.sqrMagnitude > 0.01f;
            bool running = moving && Input.GetKey(KeyCode.LeftShift);
            string action = moving ? (running ? "run" : "walk") : "idle";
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
                TideEchoGame.Instance?.HUD?.ShowToast("附近没有可交互对象");
                return;
            }

            _actionUntil = Time.time + 0.18f;
            _inputLockedUntil = Time.time + 0.18f;
            nearest.Interact(this);
        }

        private void UseEquippedTool()
        {
            if (toolController == null) return;
            if (!toolController.HasEquippedTool())
            {
                TideEchoGame.Instance?.HUD?.ShowToast("未装备可使用道具");
                return;
            }

            string action = toolController.GetUseActionName();
            characterAnimator?.PlayActionOnce(action, _facing, 0.45f);
            _actionUntil = Time.time + 0.45f;
            _inputLockedUntil = Time.time + 0.45f;

            switch (toolController.equippedTool)
            {
                case ToolType.Melee:
                    TideEchoGame.Instance?.HUD?.ShowToast("挥击：可破坏障碍 / 击退回声体");
                    break;
                case ToolType.Flashlight:
                    TideEchoGame.Instance?.HUD?.ShowToast("照明：照出隐藏线索");
                    break;
                case ToolType.Camera:
                    TideEchoGame.Instance?.HUD?.ShowToast("拍摄：记录证据 / 干扰回声");
                    break;
                case ToolType.Relic:
                    TideEchoGame.Instance?.Notebook?.AddEntry("裂纹贝壳微微发光，潮声像从背后传来。");
                    TideEchoGame.Instance?.HUD?.ShowToast("回溯道具：记录异常");
                    break;
            }
        }

        private bool IsInputLocked()
        {
            if (Time.time < _inputLockedUntil) return true;
            if (Time.frameCount <= DialogueManager.LastClosedFrame) return true;
            if (AreaManager.IsTransitioning) return true;
            if (InventoryPanelController.IsOpen) return true;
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
