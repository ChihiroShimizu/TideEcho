using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 凝视：玩家站在调查点旁边、不移动、没有对话，持续 seconds 秒 → 播放 nodeId（每周目一次，旗标 gazed_&lt;节点&gt;）。
    /// 用于“凝视合照超过三秒插入蓝色闪回”这类不提示的伏笔。
    /// </summary>
    public class GazeTrigger : MonoBehaviour
    {
        public float seconds = 3f;
        public float radius = 1f;
        public string nodeId;
        public DialogueCondition[] conditions;

        private float _timer;

        private string Flag => "gazed_" + nodeId;

        private void Update()
        {
            var game = TideEchoGame.Instance;
            var player = PlayerController2D.Instance;
            if (game == null || player == null || string.IsNullOrEmpty(nodeId)) return;
            if (DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding || game.State.HasFlag(Flag))
            {
                _timer = 0f;
                return;
            }

            bool near = ((Vector2)(player.transform.position - transform.position)).sqrMagnitude <= radius * radius;
            if (!near || player.IsMoving || !StoryLogic.Check(conditions))
            {
                _timer = 0f;
                return;
            }

            _timer += Time.deltaTime;
            if (_timer < seconds) return;
            _timer = 0f;
            game.State.SetFlag(Flag, true);
            game.Dialogue?.StartNode(nodeId);
        }
    }
}
