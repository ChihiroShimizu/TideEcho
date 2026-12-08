using System;
using System.Collections.Generic;
using UnityEngine;

namespace DialogueStage
{
    /// <summary>
    /// 对话系统和游戏之间的唯一接口：条件怎么判断、效果怎么执行、台词里的占位符怎么替换。
    /// 每个项目实现一份，赋给 DialogueRunner.Hooks。
    /// </summary>
    public interface IDialogueHooks
    {
        bool CheckConditions(DialogueCondition[] conditions);
        void ApplyEffects(DialogueEffect[] effects);
        /// <summary>显示前替换台词里的占位符，例如 {time}。</summary>
        string ExpandText(string text);
        /// <summary>每次进入一个节点时调用（例如关闭背包界面）。</summary>
        void OnNodeStarted(DialogueNode node);
        /// <summary>找不到节点时调用。</summary>
        void OnMissingNode(string id);
    }

    /// <summary>默认实现：条件一律满足，效果不做任何事。</summary>
    public class DefaultDialogueHooks : IDialogueHooks
    {
        public static readonly DefaultDialogueHooks Instance = new DefaultDialogueHooks();
        public bool CheckConditions(DialogueCondition[] conditions) => true;
        public void ApplyEffects(DialogueEffect[] effects) { }
        public string ExpandText(string text) => text;
        public void OnNodeStarted(DialogueNode node) { }
        public void OnMissingNode(string id) => Debug.LogWarning("[DialogueStage] 找不到节点：" + id);
    }

    /// <summary>对话框界面。ReusableDialogueView 是 uGUI 的默认实现。</summary>
    public interface IDialogueView
    {
        void ShowLine(string speaker, string body, Sprite portrait, Action onContinue);
        void ShowChoices(IReadOnlyList<string> choices, Action<int> onChoose);
        void Hide();
    }

    /// <summary>根据角色 id 和表情取立绘。</summary>
    public interface IPortraitProvider
    {
        Sprite GetPortrait(string characterId, string emotion);
    }

    [Serializable]
    public class EmotionAlias
    {
        public string from;
        public string to;
        public EmotionAlias() { }
        public EmotionAlias(string from, string to) { this.from = from; this.to = to; }
    }

    /// <summary>
    /// 从 Resources 读立绘。路径格式里 {0} = 角色 id，{1} = 表情。
    /// 找不到该表情时，先查别名表，再退回 fallbackEmotion。
    /// </summary>
    [Serializable]
    public class ResourcesPortraitProvider : IPortraitProvider
    {
        public string pathFormat = "Portraits/{0}/{0}_portrait_{1}";
        public string fallbackEmotion = "neutral";
        public EmotionAlias[] aliases = { new EmotionAlias("annoyed", "angry"), new EmotionAlias("worried", "sad") };

        [NonSerialized] private Dictionary<string, Sprite> _cache;

        public Sprite GetPortrait(string characterId, string emotion)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            if (string.IsNullOrEmpty(emotion)) emotion = fallbackEmotion;
            if (_cache == null) _cache = new Dictionary<string, Sprite>();
            string key = characterId + "|" + emotion;
            if (_cache.TryGetValue(key, out var cached)) return cached;

            Sprite sprite = Load(characterId, emotion);
            if (sprite == null && aliases != null)
            {
                foreach (var a in aliases)
                {
                    if (a == null || !string.Equals(a.from, emotion, StringComparison.OrdinalIgnoreCase)) continue;
                    sprite = Load(characterId, a.to);
                    if (sprite != null) break;
                }
            }
            if (sprite == null && !string.Equals(emotion, fallbackEmotion, StringComparison.OrdinalIgnoreCase))
                sprite = Load(characterId, fallbackEmotion);

            _cache[key] = sprite;
            return sprite;
        }

        public void ClearCache() => _cache?.Clear();

        private Sprite Load(string characterId, string emotion)
        {
            return Resources.Load<Sprite>(string.Format(pathFormat, characterId, emotion));
        }
    }

    /// <summary>演出用的镜头。项目把自己的跟随相机包一层赋给 ReusableCinematicDirector.CameraRig。</summary>
    public interface ICinematicCamera
    {
        Transform Target { get; set; }
        /// <summary>演出结束时调用：让镜头回到平时的目标（通常是玩家）。</summary>
        void RestoreDefaultTarget();
    }

    /// <summary>
    /// 演出角色的动画接口。挂在和 ReusableCinematicActor 同一个物体上。
    /// facing 是单位方向向量（俯视角四方向时取 up/down/left/right）。
    /// </summary>
    public interface ICinematicActorAnimation
    {
        Vector2 Facing { get; }
        /// <summary>切换循环动作，例如 walk / idle。</summary>
        void SetLoop(string action, Vector2 facing);
        /// <summary>播放一次性动作。</summary>
        void PlayOnce(string action, Vector2 facing, float seconds);
    }
}

