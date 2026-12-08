using System;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    [Serializable]
    public class InteractionSpawnDefinition
    {
        public string displayName = "调查点";
        public Vector3 position;
        public string dialogueNodeId = "S00_01_DOCK_ARRIVAL";
        public string evidenceId = "";
        [TextArea] public string notebookEntry;
        public bool hideHintAfterInteract = true;
        public bool showIcon = true;
        public float iconScale = 0.22f;
        public float colliderRadius = 0.6f;
        [Tooltip("全部满足时出现；留空 = 一直在。")]
        public DialogueCondition[] showWhen;
        [Tooltip("需要用这件装备才能调查。")]
        public ToolType requiredTool = ToolType.None;
        [Tooltip("只有被手电筒照到时才显形。")]
        public bool hiddenUntilLit;
        [Tooltip("站在旁边不动多少秒后自动触发 gazeNodeId（0 = 没有凝视效果）。")]
        public float gazeSeconds;
        public string gazeNodeId;
        [Tooltip("凝视生效的条件（例如先调查过）。触发一次后记旗标 gazed_<节点>。")]
        public DialogueCondition[] gazeWhen;
    }

    [CreateAssetMenu(menuName = "Tide Echo/Interaction Spawn Database", fileName = "InteractionSpawnDatabase")]
    public class InteractionSpawnDatabase : ScriptableObject
    {
        public GameObject pointPrefab;
        public InteractionSpawnDefinition[] points;
    }
}
