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

        public string DisplayName => displayName;
        public bool HasEvidence => !string.IsNullOrEmpty(evidenceId);

        // 注册表：包含被条件隐藏（未激活）的点，避免到处 FindObjectsOfType。
        private static readonly List<InvestigationPoint> Registry = new List<InvestigationPoint>();
        private static bool _warnedMissingVisuals;

        private Collider2D[] _colliders;
        private bool _consumed;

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
            if (_consumed) return;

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
            SetVisualVisible(!consumed);
            if (_colliders == null) _colliders = GetComponents<Collider2D>();
            foreach (var c in _colliders)
                if (c != null) c.enabled = !consumed;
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
