using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 可交互点（调查点 / NPC 共用）：只负责交互逻辑和拾取状态。
    /// 视觉层（图标、光晕）来自 prefab 里的 InteractionVisual 子物体，由
    /// “Tide Echo/Prefabs/Build Interaction Visuals” 生成；贴图从共享缓存获取。
    /// </summary>
    public class InvestigationPoint : MonoBehaviour, IInteractable
    {
        public const string VisualRootName = "InteractionVisual";
        public const string IconName = "ItemIcon";
        public const string AuraName = "InteractionAuraVfx";

        public string displayName = "调查点";
        public string dialogueNodeId = "";
        public string evidenceId = "";
        [TextArea] public string notebookEntry;
        [Tooltip("留空时按道具类型使用共享的程序图标。")]
        public Sprite iconSprite;
        public GameObject visualRoot;
        public GameObject hintVfx;
        public bool hideHintAfterInteract = true;
        public bool showIcon = true;
        public float iconScale = 0.22f;
        public Vector3 hintLocalOffset = new Vector3(0f, 0.42f, 0f);

        [Header("工具目标")]
        [Tooltip("需要用这件装备才能调查（相机拍、撬棍撬、手电照）。None = 普通调查。")]
        public ToolType requiredTool = ToolType.None;
        [Tooltip("只有被手电筒照到时才显形、才能调查。")]
        public bool hiddenUntilLit;

        public string DisplayName => displayName;
        public bool HasEvidence => !string.IsNullOrEmpty(evidenceId);

        // 注册表：包含被条件隐藏（未激活）的点，避免到处 FindObjectsOfType。
        private static readonly List<InvestigationPoint> Registry = new List<InvestigationPoint>();
        private static bool _warnedMissingVisuals;

        private Collider2D[] _colliders;
        private bool _consumed;
        private bool _lit;
        private float _flashUntil = -1f;   // 相机闪光短暂照亮

        public static IReadOnlyList<InvestigationPoint> All => Registry;
        public bool IsLit => _lit || Time.time < _flashUntil;
        public bool IsConsumed => _consumed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Registry.Clear();
            _warnedMissingVisuals = false;
        }

        private void Awake()
        {
            Registry.Add(this);
            _colliders = GetComponents<Collider2D>();
            ResolveVisuals();
        }

        private void OnDestroy()
        {
            Registry.Remove(this);
        }

        private void OnEnable()
        {
            // 被条件隐藏期间道具可能已经拿到 / 已回溯清空，重新显示时同步一次。
            SyncWithInventory();
        }

        // ---------------- 交互 ----------------

        public void Interact(PlayerController2D player)
        {
            if (_consumed || (hiddenUntilLit && !IsLit)) return;

            // 工具目标：手上拿着对应装备时按 E 也能用（手电要开着），否则提示需要什么。
            if (requiredTool != ToolType.None)
            {
                var tools = PlayerToolController.Instance;
                bool ready = tools != null && tools.equippedTool == requiredTool && tools.HasEquippedTool();
                if (requiredTool == ToolType.Flashlight)
                {
                    var use = player != null ? player.GetComponent<ToolUseSystem>() : null;
                    ready = ready && use != null && use.FlashlightOn;
                }
                if (!ready)
                {
                    string toolName = PlayerToolController.GetToolDisplayName(requiredTool);
                    bool owns = tools != null && tools.HasTool(requiredTool);
                    GameEvents.Toast(owns ? "装备「" + toolName + "」后按 Q 使用" : "这里好像需要「" + toolName + "」");
                    return;
                }
            }

            RunInteraction();
        }

        /// <summary>用装备作用在这个点上（ToolUseSystem 调用）。</summary>
        public bool TryUseTool(ToolType tool)
        {
            if (!CanBeUsedWith(tool)) return false;
            RunInteraction();
            return true;
        }

        public bool CanBeUsedWith(ToolType tool)
        {
            return requiredTool == tool && !_consumed && isActiveAndEnabled && (!hiddenUntilLit || IsLit);
        }

        /// <summary>手电照到 / 移开时调用。只影响需要照亮才显形的点。</summary>
        public void SetLit(bool lit)
        {
            if (!hiddenUntilLit || _lit == lit) return;
            _lit = lit;
            RefreshVisibility();
        }

        /// <summary>相机闪光灯：把需要照亮才显形的点短暂照出来。</summary>
        public void FlashReveal(float seconds)
        {
            if (!hiddenUntilLit) return;
            _flashUntil = Mathf.Max(_flashUntil, Time.time + seconds);
            RefreshVisibility();
        }

        private void Update()
        {
            if (_flashUntil > 0f && Time.time >= _flashUntil)
            {
                _flashUntil = -1f;
                RefreshVisibility();
            }
        }

        /// <summary>显示与可交互状态只由“是否已拾取”和“是否被照亮”决定。</summary>
        private void RefreshVisibility()
        {
            bool available = !_consumed && (!hiddenUntilLit || IsLit);
            SetVisualVisible(available);
            if (_colliders == null) _colliders = GetComponents<Collider2D>();
            foreach (var c in _colliders)
                if (c != null) c.enabled = available;
        }

        private void RunInteraction()
        {
            var game = TideEchoGame.Instance;
            bool hasDialogue = !string.IsNullOrEmpty(dialogueNodeId);

            // 对话里会发放这个道具时，交给对话发放（玩家可能选择“暂时离开”）；否则交互即拾取。
            bool dialogueGrants = HasEvidence && hasDialogue && game?.Dialogue != null
                && game.Dialogue.CanGrantItem(dialogueNodeId, evidenceId);

            if (hideHintAfterInteract && !dialogueGrants) SetVisualVisible(false);

            bool pickedUp = HasEvidence && !dialogueGrants && game?.Inventory?.AddItem(evidenceId) == true;

            // 有道具的点由道具本身记录（背包“线索/道具”页），笔记只留剧情性的记录，避免重复。
            if (!HasEvidence && !string.IsNullOrEmpty(notebookEntry))
                game?.Notebook?.AddEntry(notebookEntry);

            if (hasDialogue) game?.Dialogue?.StartNode(dialogueNodeId);
            else GameEvents.Toast("调查：" + displayName);

            if (HasEvidence && (pickedUp || game?.Inventory?.HasItem(evidenceId) == true))
                ConsumeCollectedPickups(evidenceId);
        }

        // ---------------- 拾取状态 ----------------

        public static void ConsumeCollectedPickups(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            for (int i = 0; i < Registry.Count; i++)
            {
                var point = Registry[i];
                if (point != null && point.evidenceId == itemId) point.SetConsumed(true);
            }
        }

        /// <summary>回溯 / 读档后调用：本周目被拾取的点重新出现（仍持有的道具除外，例如锚定的锚点物）。</summary>
        public static void ResetAllForNewLoop()
        {
            for (int i = 0; i < Registry.Count; i++)
            {
                var point = Registry[i];
                if (point == null) continue;
                point.SetConsumed(point.IsOwned());
            }
        }

        private bool IsOwned()
        {
            var inventory = TideEchoGame.Instance != null ? TideEchoGame.Instance.Inventory : null;
            return HasEvidence && inventory != null && inventory.HasItem(evidenceId);
        }

        private void SyncWithInventory()
        {
            if (!HasEvidence) return;
            bool owned = IsOwned();
            if (owned != _consumed) SetConsumed(owned);
        }

        private void SetConsumed(bool consumed)
        {
            _consumed = consumed;
            RefreshVisibility();
        }

        private void SetVisualVisible(bool visible)
        {
            if (visualRoot != null) visualRoot.SetActive(visible);
            else if (hintVfx != null) hintVfx.SetActive(visible);
        }

        // ---------------- 视觉层 ----------------

        private void ResolveVisuals()
        {
            if (visualRoot == null)
            {
                var found = transform.Find(VisualRootName);
                if (found != null) visualRoot = found.gameObject;
            }

            if (visualRoot == null)
            {
                if (!_warnedMissingVisuals)
                {
                    _warnedMissingVisuals = true;
                    Debug.LogWarning("[Tide Echo] 调查点 prefab 缺少 InteractionVisual，运行时临时补建。请执行 Tide Echo/Prefabs/Build Interaction Visuals。");
                }
                visualRoot = BuildVisualHierarchy(transform, showIcon);
            }

            if (hintVfx == null)
            {
                var aura = visualRoot.transform.Find(AuraName);
                if (aura != null) hintVfx = aura.gameObject;
            }

            if (hiddenUntilLit) RefreshVisibility();
var icon = visualRoot.transform.Find(IconName);
            if (icon != null)
            {
                icon.gameObject.SetActive(showIcon);
                if (showIcon)
                {
                    icon.localScale = Vector3.one * iconScale;
                    var iconRenderer = icon.GetComponent<SpriteRenderer>();
                    if (iconRenderer != null)
                        iconRenderer.sprite = iconSprite != null ? iconSprite : PickupIconFactory.Get(evidenceId, displayName);
                }
            }
        }

        /// <summary>
        /// 建立标准视觉层：InteractionVisual / ItemIcon + InteractionAuraVfx（含光圈、闪光子物体）。
        /// 编辑器生成 prefab 时调用；运行时只在 prefab 缺失时兜底调用。
        /// </summary>
        public static GameObject BuildVisualHierarchy(Transform parent, bool withIcon)
        {
            var root = new GameObject(VisualRootName);
            root.transform.SetParent(parent, false);

            var icon = new GameObject(IconName);
            icon.transform.SetParent(root.transform, false);
            icon.transform.localScale = Vector3.one * 0.22f;
            var iconRenderer = icon.AddComponent<SpriteRenderer>();
            iconRenderer.sortingOrder = 22;
            icon.SetActive(withIcon);

            var aura = new GameObject(AuraName);
            aura.transform.SetParent(root.transform, false);
            aura.transform.localScale = Vector3.one * 0.42f;
            var auraRenderer = aura.AddComponent<SpriteRenderer>();
            auraRenderer.sortingOrder = 21;
            auraRenderer.color = new Color(0.55f, 0.94f, 1f, 0.28f);

            var vfx = aura.AddComponent<InteractionHintVfx>();
            vfx.useLegacyFrames = false;
            vfx.bobAmplitude = 0.018f;
            vfx.pulseAlphaMin = 0.16f;
            vfx.pulseAlphaMax = 0.36f;
            vfx.sortingOrderBase = 21;
            vfx.BuildChildrenForPrefab();
            return root;
        }
    }
}
