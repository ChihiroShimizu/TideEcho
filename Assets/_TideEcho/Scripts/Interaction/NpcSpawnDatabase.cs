using System;
using UnityEngine;

namespace TideEcho
{
    [Serializable]
    public class NpcSpawnDefinition
    {
        public string displayName = "NPC";
        public string characterId = "";
        public GameObject prefab;
        public Vector3 position;
        public string dialogueNodeId = "";
        public Vector3 scale = Vector3.one;
        public float colliderRadius = 0.75f;
        public float hintOffsetY = 1.05f;
    }

    [CreateAssetMenu(menuName = "Tide Echo/NPC Spawn Database", fileName = "NpcSpawnDatabase")]
    public class NpcSpawnDatabase : ScriptableObject
    {
        public NpcSpawnDefinition[] npcs;
    }
}
