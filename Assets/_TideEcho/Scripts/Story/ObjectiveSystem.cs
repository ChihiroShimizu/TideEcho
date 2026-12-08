using System;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    [Serializable]
    public class ObjectiveDefinition
    {
        public string id;
        public string text;
        [Tooltip("全部满足时这条目标生效。列表从上往下取第一条满足的。")]
        public DialogueCondition[] conditions;
    }

    [Serializable]
    public class ObjectiveDatabase
    {
        public ObjectiveDefinition[] objectives;
    }

    /// <summary>
    /// 当前目标：从 Resources/Story/objectives.json 读取有序列表，取第一条条件满足的作为当前目标。
    /// 只在状态 / 背包变化后重新计算，目标变化时发 ObjectiveChanged。
    /// </summary>
    public class ObjectiveSystem : MonoBehaviour
    {
        public const string DefaultResourcePath = "Story/objectives";

        public TextAsset objectivesJson;

        private ObjectiveDefinition[] _objectives = new ObjectiveDefinition[0];
        private bool _dirty = true;

        public string CurrentId { get; private set; } = "";
        public string CurrentText { get; private set; } = "";

        private void Awake()
        {
            Load();
        }

        private void OnEnable()
        {
            GameEvents.StateChanged += MarkDirty;
            GameEvents.InventoryChanged += MarkDirty;
            _dirty = true;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= MarkDirty;
            GameEvents.InventoryChanged -= MarkDirty;
        }

        private void MarkDirty() => _dirty = true;

        public void Load()
        {
            if (objectivesJson == null) objectivesJson = Resources.Load<TextAsset>(DefaultResourcePath);
            if (objectivesJson == null)
            {
                Debug.LogError("[Tide Echo] 找不到目标数据：Resources/" + DefaultResourcePath + ".json");
                return;
            }

            var db = JsonUtility.FromJson<ObjectiveDatabase>(objectivesJson.text);
            _objectives = db?.objectives ?? new ObjectiveDefinition[0];
            _dirty = true;
        }

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            Evaluate();
        }

        public void Evaluate()
        {
            ObjectiveDefinition current = null;
            foreach (var objective in _objectives)
            {
                if (objective != null && StoryLogic.Check(objective.conditions))
                {
                    current = objective;
                    break;
                }
            }

            string id = current != null ? current.id : "";
            if (id == CurrentId) return;
            CurrentId = id;
            CurrentText = current != null ? current.text : "";
            GameEvents.RaiseObjectiveChanged();
        }
    }
}
