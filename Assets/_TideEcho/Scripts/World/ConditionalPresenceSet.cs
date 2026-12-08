using System.Collections.Generic;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 按剧情条件显示/隐藏一组世界对象（NPC 日程、只在夜里出现的调查点等）。
    /// 由生成器持有：收到状态事件只标记 dirty；对话进行中不切换（避免说着话人消失），
    /// 对话结束后的第一帧统一生效。
    /// </summary>
    public sealed class ConditionalPresenceSet
    {
        private struct Entry
        {
            public GameObject target;
            public DialogueCondition[] showWhen;
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private bool _dirty = true;

        public int Count => _entries.Count;

        public void Add(GameObject target, DialogueCondition[] showWhen)
        {
            if (target == null || showWhen == null || showWhen.Length == 0) return;
            _entries.Add(new Entry { target = target, showWhen = showWhen });
            _dirty = true;
        }

        public void Clear()
        {
            _entries.Clear();
        }

        public void MarkDirty() => _dirty = true;

        /// <param name="force">生成时立即生效，不等对话结束。</param>
        public void EvaluateIfDirty(bool force = false)
        {
            if (!_dirty) return;
            if (!force && DialogueManager.IsDialogueActive) return;
            _dirty = false;

            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                if (e.target == null) continue;
                bool show = StoryLogic.Check(e.showWhen);
                if (e.target.activeSelf != show) e.target.SetActive(show);
            }
        }
    }
}
