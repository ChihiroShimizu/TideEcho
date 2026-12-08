using System;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    [Serializable]
    public class NpcSpawnDefinition
    {
        [Tooltip("唯一标识（同一角色在不同时段有多个出现位置时必填，例如 ruri_night）。留空 = characterId。")]
        public string spawnId = "";
        public string displayName = "NPC";
        public string characterId = "";
        public GameObject prefab;
        public Vector3 position;
        public string dialogueNodeId = "";
        public Vector3 scale = Vector3.one;
        public float colliderRadius = 0.75f;
        public float hintOffsetY = 1.05f;
        [Tooltip("全部满足时出现；留空 = 一直在。用来写 NPC 日程，例如白天在店里、夜里在码头。")]
        public DialogueCondition[] showWhen;

        public string Key => string.IsNullOrEmpty(spawnId) ? characterId : spawnId;
    }

    [CreateAssetMenu(menuName = "Tide Echo/NPC Spawn Database", fileName = "NpcSpawnDatabase")]
    public class NpcSpawnDatabase : ScriptableObject
    {
        public NpcSpawnDefinition[] npcs;
    }
}
