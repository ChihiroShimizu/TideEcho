using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DialogueStage;

namespace TideEcho
{
    public class InventoryPanelController : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static InventoryPanelController Instance { get; private set; }

        public static InventoryPanelController EnsureExists()
        {
            if (Instance != null) return Instance;
            var existing = FindObjectOfType<InventoryPanelController>(true);
            if (existing != null) return existing;

            var canvas = FindObjectOfType<Canvas>();
            if (canvas == null)
            {
                var canvasGo = new GameObject("Canvas");
                canvas = canvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                canvasGo.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
                canvasGo.AddComponent<GraphicRaycaster>();
            }

            return BuildRuntimeUi(canvas.transform);
        }

        public GameObject root;
        public Transform listRoot;
        public Button rowButtonPrefab;
        public Text titleText;
        public Text detailTitleText;
        public Text detailBodyText;
        public Text equippedText;
        public Button itemsTabButton;
        public Button toolsTabButton;
        public Button cluesTabButton;
        public Button equipButton;
        public Button closeButton;
        public Sprite defaultItemIcon;
        public Sprite defaultToolIcon;
        public Sprite defaultClueIcon;
        public ItemIconBinding[] iconBindings;

        [Serializable]
        public class ItemIconBinding
        {
            public string itemId;
            public Sprite icon;
        }

        // 格子对象池：刷新时只回收/复用，避免每次切页、拾取都 Destroy + Instantiate。
        private ComponentPool<InventoryCellView> _cells;
        private bool _dirty;
        private PlayerToolController _player;
        private InventoryTab _tab = InventoryTab.Items;
        private ItemDefinition _selectedItem;
        private string _selectedClue;
        private bool _bound;
        private bool _layoutConfigured;
        private bool _useExternalData;
        private readonly List<ItemDefinition> _externalItems = new List<ItemDefinition>();
        private readonly List<string> _externalClues = new List<string>();

        private enum InventoryTab
        {
            Items,
            Tools,
            Clues
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            BindControls();
            DestroyGeneratedRows();
            Close();
        }

        private ComponentPool<InventoryCellView> Cells
        {
            get
            {
                if (_cells == null && rowButtonPrefab != null && listRoot != null)
                {
                    var template = rowButtonPrefab.GetComponent<InventoryCellView>();
                    if (template == null) template = rowButtonPrefab.gameObject.AddComponent<InventoryCellView>();
                    template.AutoWire();
                    _cells = new ComponentPool<InventoryCellView>(template, listRoot);
                }
                return _cells;
            }
        }

        /// <summary>删除列表里所有运行时生成的格子（含对象池），只保留模板。编辑器校验后也用它清理场景。</summary>
        public void DestroyGeneratedRows()
        {
            _cells?.DestroyAll();
            _cells = null;
            if (listRoot == null) return;
            for (int i = listRoot.childCount - 1; i >= 0; i--)
            {
                var child = listRoot.GetChild(i);
                if (rowButtonPrefab != null && child == rowButtonPrefab.transform) continue;
                if (!child.name.StartsWith("InventoryRow_")) continue;
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
        }

        private void OnEnable()
        {
            BindControls();
            GameEvents.InventoryChanged += MarkDirty;
            GameEvents.NotebookChanged += MarkDirty;
            GameEvents.EquipmentChanged += MarkDirty;
        }

        private void OnDisable()
        {
            GameEvents.InventoryChanged -= MarkDirty;
            GameEvents.NotebookChanged -= MarkDirty;
            GameEvents.EquipmentChanged -= MarkDirty;
        }

        private void MarkDirty() => _dirty = true;

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            if (IsOpen) Refresh();
        }

        private void BindControls()
        {
            AutoWireReferences();
            if (_bound) return;
            if (itemsTabButton == null || toolsTabButton == null || cluesTabButton == null || closeButton == null) return;

            if (itemsTabButton != null) itemsTabButton.onClick.AddListener(() => SetTab(InventoryTab.Items));
            if (toolsTabButton != null) toolsTabButton.onClick.AddListener(() => SetTab(InventoryTab.Tools));
            if (cluesTabButton != null) cluesTabButton.onClick.AddListener(() => SetTab(InventoryTab.Clues));
            if (equipButton != null) equipButton.onClick.AddListener(EquipSelected);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (rowButtonPrefab != null) rowButtonPrefab.gameObject.SetActive(false);
            _bound = true;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab))
            {
                // 剧情、演出、切换区域时不允许打开背包（关闭总是允许）。
                if (IsOpen || CanOpenNow()) Toggle();
            }
            else if (IsOpen && (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)))
            {
                // Esc / 右键：先关详情，再关背包
                var detail = GetDetailPanel();
                if (detail != null && detail.activeSelf) HideDetailPopup();
                else Close();
            }
        }

        public static bool CanOpenNow()
        {
            if (DialogueManager.IsDialogueActive || AreaManager.IsTransitioning || TimeLoopManager.IsRewinding) return false;
            if (Time.frameCount <= DialogueManager.LastClosedFrame) return false;
            var director = ReusableCinematicDirector.Instance;
            return director == null || !director.IsActive;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            AutoWireReferences();
            if (root == null) return;
            BindControls();
            ConfigureCategoryLayout();
            IsOpen = true;
            root.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            IsOpen = false;
            if (root != null) root.SetActive(false);
        }

        public void Refresh()
        {
            ClearRows();
            _selectedItem = null;
            _selectedClue = null;

            if (titleText != null) titleText.text = GetTabTitle();
            RefreshEquipped();
            RefreshTabs();
            HideDetailPopup();

            switch (_tab)
            {
                case InventoryTab.Items:
                    PopulateInventoryItems();
                    break;
                case InventoryTab.Tools:
                    PopulateTools();
                    break;
                case InventoryTab.Clues:
                    PopulateClues();
                    break;
            }

            if (Cells == null || Cells.ActiveCount == 0)
                ShowEmptyDetail();
        }

        public void SetItems(IEnumerable<ItemDefinition> items, IEnumerable<string> clueEntries = null)
        {
            _externalItems.Clear();
            _externalClues.Clear();

            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item != null) _externalItems.Add(item);
                }
            }

            if (clueEntries != null)
            {
                foreach (string clue in clueEntries)
                {
                    if (!string.IsNullOrEmpty(clue)) _externalClues.Add(clue);
                }
            }

            _useExternalData = true;
            if (IsOpen) Refresh();
        }

        public void UseGameInventoryData()
        {
            _useExternalData = false;
            if (IsOpen) Refresh();
        }

        private void SetTab(InventoryTab tab)
        {
            _tab = tab;
            Refresh();
        }

        private void PopulateInventoryItems()
        {
            if (_useExternalData)
            {
                foreach (var item in _externalItems)
                {
                    if (IsInventoryItem(item)) AddItemCell(item);
                }
                return;
            }

            var inventory = GetInventory();
            if (inventory == null) return;

            foreach (var item in inventory.GetOwnedInventoryItems())
            {
                AddItemCell(item);
            }
        }

        private void PopulateTools()
        {
            if (_useExternalData)
            {
                foreach (var item in _externalItems)
                {
                    if (IsTool(item)) AddItemCell(item);
                }
                return;
            }

            var inventory = GetInventory();
            if (inventory == null) return;

            foreach (var item in inventory.GetOwnedTools())
            {
                AddItemCell(item);
            }
        }

        private void PopulateClues()
        {
            if (_useExternalData)
            {
                foreach (var item in _externalItems)
                {
                    if (IsClue(item)) AddItemCell(item);
                }

                for (int i = 0; i < _externalClues.Count; i++)
                {
                    string label = "线索 " + (i + 1);
                    string clue = _externalClues[i];
                    AddRow(label, () => ShowClueDetail(label, clue), defaultClueIcon);
                }
                return;
            }

            var inventory = GetInventory();
            if (inventory != null)
            {
                foreach (var item in inventory.GetOwnedClueDefinitions())
                {
                    AddItemCell(item);
                }
            }

            var notebook = TideEchoGame.Instance != null ? TideEchoGame.Instance.Notebook : null;
            if (notebook == null) notebook = FindObjectOfType<RewindNotebook>();
            if (notebook == null) return;

            int index = 1;
            foreach (string entry in notebook.Entries)
            {
                string label = "笔记 " + index;
                string capturedEntry = entry;
                AddRow(label, () => ShowClueDetail(label, capturedEntry), defaultClueIcon);
                index++;
            }
        }

        private void AddItemCell(ItemDefinition item)
        {
            AddRow(item.name, () => ShowItemDetail(item), ResolveIcon(item));
        }

        private static InventorySystem GetInventory()
        {
            if (TideEchoGame.Instance != null && TideEchoGame.Instance.Inventory != null)
                return TideEchoGame.Instance.Inventory;
            return FindObjectOfType<InventorySystem>();
        }

        private void ShowItemDetail(ItemDefinition item)
        {
            _selectedItem = item;
            _selectedClue = null;
            ShowDetailPopup();
            if (detailTitleText != null) detailTitleText.text = item.name;
            if (detailBodyText != null)
            {
                string type = GetTypeLabel(item);
                detailBodyText.text = type + "\n\n" + item.description;
            }

            if (equipButton != null)
                equipButton.gameObject.SetActive(CanEquip(item));
        }

        private void ShowClueDetail(string label, string clue)
        {
            _selectedItem = null;
            _selectedClue = clue;
            ShowDetailPopup();
            if (detailTitleText != null) detailTitleText.text = label;
            if (detailBodyText != null) detailBodyText.text = clue;
            if (equipButton != null) equipButton.gameObject.SetActive(false);
        }

        private void EquipSelected()
        {
            if (_selectedItem == null || !CanEquip(_selectedItem)) return;

            var player = GetPlayerTools();
            if (player == null) return;

            if (TryParseToolType(_selectedItem.toolType, out var tool))
            {
                player.TryEquip(tool);
                RefreshEquipped();
            }
        }

        private void AddRow(string label, Action onClick, Sprite icon)
        {
            var cell = Cells?.Get();
            if (cell == null) return;
            cell.Bind(label, icon != null ? icon : defaultItemIcon, onClick);
        }

        private void AutoWireReferences()
        {
            if (root == null)
            {
                var rootTransform = transform.Find("InventoryPanel");
                if (rootTransform != null) root = rootTransform.gameObject;
            }

            Transform uiRoot = root != null ? root.transform : transform;
            if (listRoot == null)
            {
                var list = uiRoot.Find("ListPanel/Viewport/ListRoot");
                if (list == null) list = uiRoot.Find("ListPanel/ListRoot");
                if (list != null) listRoot = list;
            }

            if (rowButtonPrefab == null && listRoot != null)
            {
                var row = listRoot.Find("InventoryRowPrefab");
                if (row != null) rowButtonPrefab = row.GetComponent<Button>();
            }

            if (titleText == null) titleText = FindChildText(uiRoot, "Header/Title");
            if (equippedText == null) equippedText = FindChildText(uiRoot, "Header/Equipped");
            if (detailTitleText == null) detailTitleText = FindChildText(uiRoot, "DetailPanel/DetailTitle");
            if (detailBodyText == null) detailBodyText = FindChildText(uiRoot, "DetailPanel/DetailBody");
            if (itemsTabButton == null) itemsTabButton = FindChildButton(uiRoot, "Tabs/ItemsTab");
            if (toolsTabButton == null) toolsTabButton = FindChildButton(uiRoot, "Tabs/ToolsTab");
            if (cluesTabButton == null) cluesTabButton = FindChildButton(uiRoot, "Tabs/CluesTab");
            if (equipButton == null) equipButton = FindChildButton(uiRoot, "DetailPanel/EquipButton");
            if (closeButton == null) closeButton = FindChildButton(uiRoot, "Header/CloseButton");
        }

        private static Text FindChildText(Transform root, string path)
        {
            var child = root != null ? root.Find(path) : null;
            return child != null ? child.GetComponent<Text>() : null;
        }

        private static Button FindChildButton(Transform root, string path)
        {
            var child = root != null ? root.Find(path) : null;
            return child != null ? child.GetComponent<Button>() : null;
        }

        private static Image FindChildImage(Transform root, string path)
        {
            var child = root != null ? root.Find(path) : null;
            return child != null ? child.GetComponent<Image>() : null;
        }

        private void ClearRows()
        {
            Cells?.ReleaseAll(cell => cell.Unbind());
        }

        private void ShowEmptyDetail()
        {
            if (detailTitleText != null)
            {
                detailTitleText.text = "暂无内容";
                detailTitleText.color = new Color(0.015f, 0.105f, 0.130f, 1f);
            }

            if (detailBodyText != null)
            {
                detailBodyText.text = "调查场景、获得道具或记录线索后会显示在这里。";
                detailBodyText.color = new Color(0.075f, 0.185f, 0.210f, 1f);
            }

            if (equipButton != null) equipButton.gameObject.SetActive(false);
            ShowDetailPopup();
        }

        private void ShowDetailPopup()
        {
            var panel = GetDetailPanel();
            if (panel != null) panel.SetActive(true);
        }

        private void HideDetailPopup()
        {
            var panel = GetDetailPanel();
            if (panel != null) panel.SetActive(false);
            if (equipButton != null) equipButton.gameObject.SetActive(false);
        }

        private GameObject GetDetailPanel()
        {
            if (detailTitleText != null && detailTitleText.transform.parent != null)
                return detailTitleText.transform.parent.gameObject;
            if (detailBodyText != null && detailBodyText.transform.parent != null)
                return detailBodyText.transform.parent.gameObject;
            return null;
        }

        private void ConfigureCategoryLayout()
        {
            if (_layoutConfigured) return;
            _layoutConfigured = true;

            var listPanel = GetListPanelRect();
            if (listPanel != null)
            {
                listPanel.anchorMin = new Vector2(1, 1);
                listPanel.anchorMax = new Vector2(1, 1);
                listPanel.pivot = new Vector2(1, 1);
                listPanel.anchoredPosition = new Vector2(-24, -104);
                listPanel.sizeDelta = new Vector2(740, 578);
            }

            var detailPanel = GetDetailPanel();
            var detailRect = detailPanel != null ? detailPanel.GetComponent<RectTransform>() : null;
            if (detailRect != null)
            {
                detailRect.anchorMin = new Vector2(0.5f, 0.5f);
                detailRect.anchorMax = new Vector2(0.5f, 0.5f);
                detailRect.pivot = new Vector2(0.5f, 0.5f);
                detailRect.anchoredPosition = Vector2.zero;
                detailRect.sizeDelta = new Vector2(720, 440);
                detailPanel.transform.SetAsLastSibling();
            }

            if (detailPanel != null)
            {
                // 按钮可能已经存在于场景里（之前搭建时存下来的），点击事件是运行时加的、不会被保存，
                // 所以每次都要重新绑定，否则“返回”点了没反应。
                var existing = detailPanel.transform.Find("DetailCloseButton");
                Button closeDetail;
                if (existing == null)
                {
                    closeDetail = CreateButton(detailPanel.transform, "DetailCloseButton", "返回", new Vector2(1, 1), new Vector2(-24, -24), new Vector2(104, 40));
                    StyleButton(closeDetail, new Color(0.84f, 0.93f, 0.78f, 0.98f), new Color(0.94f, 1.00f, 0.84f, 1f));
                }
                else closeDetail = existing.GetComponent<Button>();
                if (closeDetail != null)
                {
                    closeDetail.onClick.RemoveListener(HideDetailPopup);
                    closeDetail.onClick.AddListener(HideDetailPopup);
                    closeDetail.transform.SetAsLastSibling();   // 别被详情里的其他元素挡住
                }
            }
        }

        private RectTransform GetListPanelRect()
        {
            if (listRoot == null) return null;
            Transform current = listRoot;
            while (current != null && current != transform)
            {
                if (current.name == "ListPanel") return current.GetComponent<RectTransform>();
                current = current.parent;
            }
            return null;
        }

        private void RefreshEquipped()
        {
            var player = GetPlayerTools();
            if (equippedText != null)
            {
                equippedText.text = "当前装备: " + (player != null
                    ? PlayerToolController.GetToolDisplayName(player.equippedTool)
                    : "空手");
            }
        }

        private void RefreshTabs()
        {
            StyleTab(itemsTabButton, _tab == InventoryTab.Items);
            StyleTab(toolsTabButton, _tab == InventoryTab.Tools);
            StyleTab(cluesTabButton, _tab == InventoryTab.Clues);
        }

        private static void StyleTab(Button button, bool active)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null)
            {
                image.color = active
                    ? new Color(0.86f, 0.95f, 0.92f, 1f)
                    : new Color(0.68f, 0.84f, 0.86f, 0.96f);
            }

            var text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.color = active
                    ? new Color(0.015f, 0.105f, 0.130f, 1f)
                    : new Color(0.075f, 0.185f, 0.210f, 1f);
                text.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        private string GetTabTitle()
        {
            switch (_tab)
            {
                case InventoryTab.Tools: return "装备";
                case InventoryTab.Clues: return "线索";
                default: return "道具";
            }
        }

        private PlayerToolController GetPlayerTools()
        {
            if (_player == null) _player = PlayerToolController.Instance;
            return _player;
        }

        private static bool CanEquip(ItemDefinition item)
        {
            return item != null
                && string.Equals(item.type, "Tool", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(item.toolType);
        }

        private static bool IsInventoryItem(ItemDefinition item)
        {
            return item != null && !IsTool(item) && !IsClue(item);
        }

        private static bool IsTool(ItemDefinition item)
        {
            return item != null && string.Equals(item.type, "Tool", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsClue(ItemDefinition item)
        {
            return item != null && string.Equals(item.type, "Clue", StringComparison.OrdinalIgnoreCase);
        }

        private Sprite ResolveIcon(ItemDefinition item)
        {
            if (item == null) return defaultItemIcon;

            if (iconBindings != null)
            {
                foreach (var binding in iconBindings)
                {
                    if (binding != null && binding.icon != null && string.Equals(binding.itemId, item.id, StringComparison.OrdinalIgnoreCase))
                        return binding.icon;
                }
            }

            if (!string.IsNullOrEmpty(item.icon))
            {
                var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
                Sprite s = null;
                if (state != null && state.IsAnchored(item.id)) s = Resources.Load<Sprite>("Icons/" + item.icon + "_anchored");
                if (s == null) s = Resources.Load<Sprite>("Icons/" + item.icon);
                if (s != null) return s;
            }
            if (IsTool(item) && defaultToolIcon != null) return defaultToolIcon;
            if (IsClue(item) && defaultClueIcon != null) return defaultClueIcon;
            return defaultItemIcon;
        }

        private static string GetTypeLabel(ItemDefinition item)
        {
            if (item == null) return "";
            if (string.Equals(item.type, "Tool", StringComparison.OrdinalIgnoreCase)) return "类型: 可装备道具";
            if (string.Equals(item.type, "Evidence", StringComparison.OrdinalIgnoreCase)) return "类型: 证据";
            if (string.Equals(item.type, "Anchor", StringComparison.OrdinalIgnoreCase)) return "类型: 回溯锚点";
            return "类型: " + item.type;
        }

        private static bool TryParseToolType(string value, out ToolType tool)
        {
            tool = ToolType.None;
            if (string.IsNullOrEmpty(value)) return false;
            return Enum.TryParse(value, true, out tool);
        }

        public static InventoryPanelController BuildRuntimeUi(Transform canvasTransform)
        {
            var controllerHost = new GameObject("InventoryPanelController");
            controllerHost.transform.SetParent(canvasTransform, false);
            var hostRect = controllerHost.AddComponent<RectTransform>();
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.pivot = new Vector2(0.5f, 0.5f);
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;

            var root = CreatePanel(controllerHost.transform, "InventoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 720));
            var rootImage = root.GetComponent<Image>();
            rootImage.color = new Color(0.72f, 0.89f, 0.89f, 0.96f);
            AddOutline(rootImage, new Color(0.30f, 0.73f, 0.86f, 0.42f), new Vector2(2, 2));

            var header = CreatePanel(root.transform, "Header", new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(1180, 78));
            header.GetComponent<Image>().color = new Color(0.78f, 0.93f, 0.91f, 0.98f);

            var title = CreateText(header.transform, "Title", "道具", new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(260, 42));
            title.fontSize = 30;
            title.fontStyle = FontStyle.Bold;
            title.color = new Color(0.015f, 0.105f, 0.130f, 1f);

            var equipped = CreateText(header.transform, "Equipped", "当前装备: 空手", new Vector2(1, 0.5f), new Vector2(-250, 0), new Vector2(210, 32));
            equipped.fontSize = 20;
            equipped.alignment = TextAnchor.MiddleRight;
            equipped.color = new Color(0.075f, 0.185f, 0.210f, 1f);

            var close = CreateButton(header.transform, "CloseButton", "关闭", new Vector2(1, 0.5f), new Vector2(-28, 0), new Vector2(120, 42));
            StyleButton(close, new Color(0.80f, 0.91f, 0.88f, 0.98f), new Color(0.90f, 0.98f, 0.94f, 1f));

            var tabs = CreatePanel(root.transform, "Tabs", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -104), new Vector2(260, 170));
            tabs.GetComponent<Image>().color = new Color(0.70f, 0.86f, 0.86f, 0.92f);

            var itemsTab = CreateButton(tabs.transform, "ItemsTab", "道具", new Vector2(0.5f, 1), new Vector2(0, -18), new Vector2(220, 42));
            var toolsTab = CreateButton(tabs.transform, "ToolsTab", "装备", new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(220, 42));
            var cluesTab = CreateButton(tabs.transform, "CluesTab", "线索", new Vector2(0.5f, 1), new Vector2(0, -114), new Vector2(220, 42));

            var listPanel = CreatePanel(root.transform, "ListPanel", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -292), new Vector2(360, 390));
            listPanel.GetComponent<Image>().color = new Color(0.76f, 0.90f, 0.88f, 0.92f);

            var scrollRect = listPanel.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 28f;

            var viewport = CreatePanel(listPanel.transform, "Viewport", new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 16), new Vector2(690, 526));
            var viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(18, 18);
            viewportRect.offsetMax = new Vector2(-42, -18);
            viewport.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            viewport.AddComponent<RectMask2D>();

            var listRoot = new GameObject("ListRoot");
            listRoot.transform.SetParent(viewport.transform, false);
            var listRect = listRoot.AddComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0, 1);
            listRect.anchorMax = new Vector2(1, 1);
            listRect.pivot = new Vector2(0.5f, 1);
            listRect.anchoredPosition = Vector2.zero;
            listRect.sizeDelta = new Vector2(0, 0);
            var listLayout = listRoot.AddComponent<GridLayoutGroup>();
            listLayout.padding = new RectOffset(4, 4, 4, 18);
            listLayout.cellSize = new Vector2(126, 144);
            listLayout.spacing = new Vector2(12, 12);
            listLayout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            listLayout.startAxis = GridLayoutGroup.Axis.Horizontal;
            listLayout.childAlignment = TextAnchor.UpperLeft;
            listLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            listLayout.constraintCount = 5;
            var fitter = listRoot.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollbar = CreateVerticalScrollbar(listPanel.transform);
            scrollRect.viewport = viewportRect;
            scrollRect.content = listRect;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var rowPrefab = CreateInventoryCellButton(listRoot.transform);
            StyleButton(rowPrefab, new Color(0.82f, 0.93f, 0.90f, 0.98f), new Color(0.92f, 0.99f, 0.95f, 1f));
            rowPrefab.gameObject.SetActive(false);

            var detailPanel = CreatePanel(root.transform, "DetailPanel", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -104), new Vector2(740, 578));
            detailPanel.GetComponent<Image>().color = new Color(0.80f, 0.92f, 0.90f, 0.94f);

            var detailTitle = CreateText(detailPanel.transform, "DetailTitle", "暂无内容", new Vector2(0, 1), new Vector2(28, -28), new Vector2(680, 44));
            detailTitle.fontSize = 30;
            detailTitle.fontStyle = FontStyle.Bold;
            detailTitle.color = new Color(0.015f, 0.105f, 0.130f, 1f);

            var detailBody = CreateText(detailPanel.transform, "DetailBody", "", new Vector2(0, 1), new Vector2(28, -92), new Vector2(680, 360));
            detailBody.fontSize = 24;
            detailBody.lineSpacing = 1.12f;
            detailBody.alignment = TextAnchor.UpperLeft;
            detailBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailBody.verticalOverflow = VerticalWrapMode.Truncate;
            detailBody.color = new Color(0.075f, 0.185f, 0.210f, 1f);

            var equip = CreateButton(detailPanel.transform, "EquipButton", "装备", new Vector2(1, 0), new Vector2(-28, 28), new Vector2(150, 50));
            StyleButton(equip, new Color(0.84f, 0.93f, 0.78f, 0.98f), new Color(0.94f, 1.00f, 0.84f, 1f));

            var hint = CreateText(root.transform, "InputHint", "I / Tab 打开或关闭    Esc 关闭    1-4 快捷装备    Q / 鼠标左键使用", new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(900, 28));
            hint.alignment = TextAnchor.MiddleCenter;
            hint.fontSize = 19;
            hint.color = new Color(0.12f, 0.30f, 0.32f, 0.86f);

            var controller = controllerHost.AddComponent<InventoryPanelController>();
            controller.root = root;
            controller.listRoot = listRoot.transform;
            controller.rowButtonPrefab = rowPrefab;
            controller.titleText = title;
            controller.detailTitleText = detailTitle;
            controller.detailBodyText = detailBody;
            controller.equippedText = equipped;
            controller.itemsTabButton = itemsTab;
            controller.toolsTabButton = toolsTab;
            controller.cluesTabButton = cluesTab;
            controller.equipButton = equip;
            controller.closeButton = close;
            root.SetActive(false);
            return controller;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var image = go.AddComponent<Image>();
            image.color = new Color(0.78f, 0.90f, 0.88f, 0.88f);
            return go;
        }

        private static Text CreateText(Transform parent, string name, string value, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = 22;
            text.color = new Color(0.055f, 0.160f, 0.185f, 1f);
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = CreatePanel(parent, name, anchor, anchor, pos, size);
            var button = go.AddComponent<Button>();
            var text = CreateText(go.transform, "Text", label, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 20;
            return button;
        }

        private static Button CreateInventoryCellButton(Transform parent)
        {
            var go = CreatePanel(parent, "InventoryRowPrefab", new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(126, 144));
            var button = go.AddComponent<Button>();

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            var iconRect = iconGo.AddComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 1);
            iconRect.anchorMax = new Vector2(0.5f, 1);
            iconRect.pivot = new Vector2(0.5f, 1);
            iconRect.anchoredPosition = new Vector2(0, -12);
            iconRect.sizeDelta = new Vector2(84, 84);
            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.color = Color.white;

            var text = CreateText(go.transform, "Text", "条目", new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(112, 34));
            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 17;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;

            return button;
        }

        private static Scrollbar CreateVerticalScrollbar(Transform parent)
        {
            var scrollbarRoot = CreatePanel(parent, "VerticalScrollbar", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-14, 18), new Vector2(18, 526));
            var rootRect = scrollbarRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(1, 0);
            rootRect.anchorMax = new Vector2(1, 1);
            rootRect.offsetMin = new Vector2(-28, 18);
            rootRect.offsetMax = new Vector2(-10, -18);
            scrollbarRoot.GetComponent<Image>().color = new Color(0.62f, 0.78f, 0.78f, 0.82f);

            var slidingArea = new GameObject("SlidingArea");
            slidingArea.transform.SetParent(scrollbarRoot.transform, false);
            var slidingRect = slidingArea.AddComponent<RectTransform>();
            slidingRect.anchorMin = Vector2.zero;
            slidingRect.anchorMax = Vector2.one;
            slidingRect.offsetMin = new Vector2(3, 3);
            slidingRect.offsetMax = new Vector2(-3, -3);

            var handle = CreatePanel(slidingArea.transform, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 80));
            handle.GetComponent<Image>().color = new Color(0.92f, 0.98f, 0.92f, 0.98f);
            var handleRect = handle.GetComponent<RectTransform>();
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;

            var scrollbar = scrollbarRoot.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.handleRect = handleRect;
            scrollbar.value = 1f;
            scrollbar.size = 0.35f;
            return scrollbar;
        }

        private static void AddOutline(Graphic graphic, Color color, Vector2 distance)
        {
            if (graphic == null) return;
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            outline.useGraphicAlpha = true;
        }

        private static void StyleButton(Button button, Color normal, Color highlighted)
        {
            if (button == null) return;
            var image = button.GetComponent<Image>();
            if (image != null) image.color = normal;

            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.color = new Color(0.055f, 0.160f, 0.185f, 1f);

            var colors = button.colors;
            colors.normalColor = normal;
            colors.highlightedColor = highlighted;
            colors.pressedColor = highlighted * 0.82f;
            colors.selectedColor = highlighted;
            button.colors = colors;
        }
    }
}
