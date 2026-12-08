using System.Collections;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    public class TideEchoGame : MonoBehaviour
    {
        public static TideEchoGame Instance { get; private set; }

        public GameState State { get; private set; } = new GameState();

        public InventorySystem Inventory { get; private set; }
        public RewindNotebook Notebook { get; private set; }
        public TimeLoopManager TimeLoop { get; private set; }
        public DialogueManager Dialogue { get; private set; }
        public HUDController HUD { get; private set; }
        public SaveSystem Save { get; private set; }
        public ObjectiveSystem Objectives { get; private set; }
        public bool playOpeningDialogueOnStart = true;
        public string openingDialogueNodeId = "S00_00_PROLOGUE";

        [Header("Debug")]
        public KeyCode quickSaveKey = KeyCode.F5;
        public KeyCode quickLoadKey = KeyCode.F9;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            Inventory = GetComponent<InventorySystem>();
            Notebook = GetComponent<RewindNotebook>();
            TimeLoop = GetComponent<TimeLoopManager>();
            Dialogue = GetComponent<DialogueManager>();
            HUD = GetComponent<HUDController>();
            Save = GetComponent<SaveSystem>();
            Objectives = GetComponent<ObjectiveSystem>();

            if (Inventory == null) Inventory = gameObject.AddComponent<InventorySystem>();
            if (Notebook == null) Notebook = gameObject.AddComponent<RewindNotebook>();
            if (TimeLoop == null) TimeLoop = gameObject.AddComponent<TimeLoopManager>();
            if (Dialogue == null) Dialogue = gameObject.AddComponent<DialogueManager>();
            if (HUD == null) HUD = gameObject.AddComponent<HUDController>();
            if (Save == null) Save = gameObject.AddComponent<SaveSystem>();
            if (Objectives == null) Objectives = gameObject.AddComponent<ObjectiveSystem>();
        }

        private void Start()
        {
            NpcSpawnManager.EnsureExists();
            InteractionSpawnManager.EnsureExists();
            InventoryPanelController.EnsureExists();
            RefreshHud();
            if (playOpeningDialogueOnStart && !string.IsNullOrEmpty(openingDialogueNodeId))
            {
                StartCoroutine(StartOpeningDialogueNextFrame());
            }
        }

        private void Update()
        {
            if (DialogueManager.IsDialogueActive || AreaManager.IsTransitioning || TimeLoopManager.IsRewinding) return;
            var director = ReusableCinematicDirector.Instance;
            if (director != null && director.IsActive) return;
            if (Input.GetKeyDown(quickSaveKey)) SaveGame();
            if (Input.GetKeyDown(quickLoadKey)) LoadGame();
        }

        private IEnumerator StartOpeningDialogueNextFrame()
        {
            yield return null;
            if (!DialogueManager.IsDialogueActive)
                Dialogue?.StartNode(openingDialogueNodeId);
        }

        /// <summary>旧版选项字段 trustDelta / tideDelta 的兼容入口：分别对应璃信任与潮痕。</summary>
        public void ApplyChoiceDelta(int trustDelta, int tideDelta)
        {
            if (trustDelta != 0) State.AddInt(StoryKeys.RuriTrust, trustDelta);
            if (tideDelta != 0)
            {
                State.AddInt(StoryKeys.TideMark, tideDelta);
                TimeLoop?.CheckTideOverflow();
            }
            RefreshHud();
        }

        /// <summary>通知所有表现层整体刷新（HUD 等订阅 GameEvents，自己决定何时重绘）。</summary>
        public void RefreshHud()
        {
            GameEvents.RaiseAll();
        }

        /// <summary>重新开始（最终失败后）：清空跨周目状态、道具和笔记，回到码头播放开场。</summary>
        public void StartNewGame()
        {
            if (InventoryPanelController.IsOpen) InventoryPanelController.Instance?.Close();
            CgView.Instance?.HideImmediate();
            ChapterCardView.Hide();
            State = new GameState();
            Inventory?.ResetForNewLoop();
            Notebook?.Restore(null);
            InvestigationPoint.ResetAllForNewLoop();
            TimeLoop?.OnStateLoaded();
            if (AreaManager.Instance != null && TimeLoop != null)
                AreaManager.Instance.PlaceAt(TimeLoop.rewindAreaId, TimeLoop.rewindSpawnId);
            RefreshHud();
            if (!string.IsNullOrEmpty(openingDialogueNodeId)) Dialogue?.StartNode(openingDialogueNodeId);
        }

        public void SaveGame()
        {
            var player = PlayerToolController.Instance != null ? PlayerToolController.Instance.transform : null;
            Save?.Save(State, Inventory, Notebook, player);
        }

        public void LoadGame()
        {
            if (Save == null) return;
            var data = Save.Load();
            if (data == null)
            {
                GameEvents.Toast("没有存档");
                return;
            }

            if (InventoryPanelController.IsOpen) InventoryPanelController.Instance?.Close();
            State = data.state ?? new GameState();
            Inventory?.Restore(data.itemIds);
            Notebook?.Restore(data.notebookEntries);
            InvestigationPoint.ResetAllForNewLoop();
            TimeLoop?.OnStateLoaded();
            if (data.hasPlayerPosition && AreaManager.Instance != null)
                AreaManager.Instance.PlaceAtPosition(data.areaId, new Vector2(data.playerX, data.playerY));
            RefreshHud();
            GameEvents.Toast("已读取存档");
        }
    }
}
