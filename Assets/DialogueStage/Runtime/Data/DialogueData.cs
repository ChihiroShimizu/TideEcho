using System;
using UnityEngine;

namespace DialogueStage
{
    /// <summary>对话数据库：JSON 根对象 { "nodes": [...] }，用 JsonUtility 读取。</summary>
    [Serializable]
    public class DialogueDatabase
    {
        public DialogueNode[] nodes;
    }

    /// <summary>
    /// 一个对话节点：若干句台词，然后选项或结束。
    /// 进入节点时先按顺序检查 branches，第一个条件满足的分支直接跳走；没有跳走才执行 effects 并显示台词。
    /// </summary>
    [Serializable]
    public class DialogueNode
    {
        public string id;
        public string speaker;
        /// <summary>立绘用的角色 id（见 IPortraitProvider）。</summary>
        public string characterId;
        /// <summary>立绘表情，例如 neutral / happy / sad。</summary>
        public string emotion;
        /// <summary>true：用演出导演（遮幅、镜头、角色走位）显示；false：普通对话框。</summary>
        public bool useCinematic;
        /// <summary>与 lines 一一对应：第 i 句台词显示前先播第 i 个节拍。</summary>
        public CinematicBeat[] cinematicBeats;
        public string[] lines;
        public DialogueChoice[] choices;
        public DialogueBranch[] branches;
        public DialogueEffect[] effects;
        /// <summary>台词说完、又没有可选的选项时，自动接到这个节点（多人轮流说话时不用每句都点“继续”）。</summary>
        public string next;
    }

    /// <summary>演出节拍：一句台词之前，角色、镜头、画面要做的事。</summary>
    [Serializable]
    public class CinematicBeat
    {
        /// <summary>覆盖这一句的说话人 / 立绘。</summary>
        public string speaker;
        public string characterId;
        public string emotion;

        /// <summary>要操作的角色（ReusableCinematicActor.actorId，"player" 表示玩家）。</summary>
        public string actor;
        /// <summary>镜头跟随的角色，留空则跟随 actor。</summary>
        public string cameraTarget;

        public bool setPosition;
        public Vector3 position;
        public bool moveToPosition;
        public Vector3 moveTo;
        public float moveSeconds;
        public bool lookAtPosition;
        public Vector3 lookAt;
        /// <summary>朝向：down / left / right / up。</summary>
        public string face;
        /// <summary>一次性动作名（交给角色动画接口播放）。</summary>
        public string action;
        /// <summary>触发角色上配置的 UnityEvent。</summary>
        public string cue;
        /// <summary>画面效果：echo / dark / memory / tide / flash。</summary>
        public string effect;
        /// <summary>节拍播完后等多少秒再显示台词。</summary>
        public float waitSeconds;
        public bool showActor;
        public bool hideActor;
        /// <summary>节拍开始时执行的效果（交给 IDialogueHooks）。</summary>
        public DialogueEffect[] effects;
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text;
        public string nextNode;
        /// <summary>全部满足才显示这个选项。</summary>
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

    /// <summary>条件。含义完全由项目的 IDialogueHooks.CheckConditions 决定。</summary>
    [Serializable]
    public class DialogueCondition
    {
        public string key;
        public string op;
        public int value;
    }

    /// <summary>效果。含义完全由项目的 IDialogueHooks.ApplyEffects 决定。</summary>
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
