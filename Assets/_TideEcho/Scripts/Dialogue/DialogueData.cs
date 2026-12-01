using System;

namespace TideEcho
{
    [Serializable]
    public class DialogueDatabase
    {
        public DialogueNode[] nodes;
    }

    [Serializable]
    public class DialogueNode
    {
        public string id;
        public string speaker;
        public string characterId;
        public string emotion;
        public bool useCinematic;
        public CinematicBeat[] cinematicBeats;
        public string[] lines;
        public DialogueChoice[] choices;
        public string grantItemId;
        public string notebookEntry;
    }

    [Serializable]
    public class CinematicBeat
    {
        public string speaker;
        public string characterId;
        public string emotion;
        public string actor;
        public string cameraTarget;
        public bool setPosition;
        public UnityEngine.Vector3 position;
        public bool moveToPosition;
        public UnityEngine.Vector3 moveTo;
        public float moveSeconds;
        public bool lookAtPosition;
        public UnityEngine.Vector3 lookAt;
        public string face;
        public string action;
        public string cue;
        public string effect;
        public string grantItemId;
        public string notebookEntry;
        public float waitSeconds;
        public bool showActor;
        public bool hideActor;
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text;
        public string nextNode;
        public int trustDelta;
        public int tideDelta;
    }
}
