using System.Collections;
using UnityEngine;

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
        public bool playOpeningDialogueOnStart = true;
        public string openingDialogueNodeId = "S00_00_PROLOGUE";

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

            if (Inventory == null) Inventory = gameObject.AddComponent<InventorySystem>();
            if (Notebook == null) Notebook = gameObject.AddComponent<RewindNotebook>();
            if (TimeLoop == null) TimeLoop = gameObject.AddComponent<TimeLoopManager>();
            if (Dialogue == null) Dialogue = gameObject.AddComponent<DialogueManager>();
            if (HUD == null) HUD = gameObject.AddComponent<HUDController>();
            if (Save == null) Save = gameObject.AddComponent<SaveSystem>();
        }

        private void Start()
        {
            NpcSpawnManager.EnsureExists();
            InteractionSpawnManager.EnsureExists();
            InventoryPanelController.EnsureExists();
            HUD.Refresh(State, Inventory, Notebook);
            if (playOpeningDialogueOnStart && !string.IsNullOrEmpty(openingDialogueNodeId))
            {
                StartCoroutine(StartOpeningDialogueNextFrame());
            }
        }

        private IEnumerator StartOpeningDialogueNextFrame()
        {
            yield return null;
            if (!DialogueManager.IsDialogueActive)
                Dialogue?.StartNode(openingDialogueNodeId);
        }

        public void ApplyChoiceDelta(int trustDelta, int tideDelta)
        {
            State.ruriTrust += trustDelta;
            State.tideMark += tideDelta;
            HUD.Refresh(State, Inventory, Notebook);
        }
    }

    [System.Serializable]
    public class GameState
    {
        public int loopIndex = 0;
        public int tideMark = 0;

        public int ruriTrust = 0;
        public int nagiTrust = 0;
        public int renjiTrust = 0;
        public int masagoAlert = 0;
        public int echoRuriHostility = 0;

        public bool hasShellAnchor = false;
        public bool hasOldCameraAnchor = false;
        public bool hasRecorderAnchor = false;
        public bool hasBadgeAnchor = false;
        public bool hasLighthouseKeyAnchor = false;

        public string currentTimeLabel = "8月12日 16:20";
        public string currentLocationLabel = "星见岛码头";

        public int AnchorCount
        {
            get
            {
                int count = 0;
                if (hasShellAnchor) count++;
                if (hasOldCameraAnchor) count++;
                if (hasRecorderAnchor) count++;
                if (hasBadgeAnchor) count++;
                if (hasLighthouseKeyAnchor) count++;
                return count;
            }
        }
    }
}
