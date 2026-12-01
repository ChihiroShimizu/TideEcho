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

        /// <summary>进入节点时按顺序检查，第一个条件满足的分支会直接跳转到 nextNode（用于周目差分、坦白/隐瞒路线等）。</summary>
        public DialogueBranch[] branches;

        /// <summary>进入节点（且没有被分支跳走）时执行的效果。</summary>
        public DialogueEffect[] effects;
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

        /// <summary>旧字段：璃信任增量。新内容请用 effects。</summary>
        public int trustDelta;

        /// <summary>旧字段：潮痕增量。新内容请用 effects。</summary>
        public int tideDelta;

        /// <summary>全部满足才显示此选项。</summary>
        public DialogueCondition[] conditions;

        /// <summary>选中后执行。</summary>
        public DialogueEffect[] effects;
    }

    [Serializable]
    public class DialogueBranch
    {
        public DialogueCondition[] conditions;
        public string nextNode;
    }

    [Serializable]
    public class DialogueCondition
    {
        public string key;
        public string op;
        public int value;
    }

    [Serializable]
    public class DialogueEffect
    {
        public string op;
        public string key;
        public int value;
        public string text;
        public bool persistent;
    }
}
