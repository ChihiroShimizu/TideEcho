using System;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 剧情截止时刻（Resources/Story/deadlines.json）：时间自己流动以后，错过某个时刻要有后果。
    /// 到点且条件满足时播放 node（每个周目只触发一次；对话、回溯进行中会顺延）。
    /// </summary>
    public class StoryDeadlines : MonoBehaviour
    {
        public const string ConfigPath = "Story/deadlines";

        [Serializable] private class Deadline { public string id; public int day; public string at; public string node; public DialogueCondition[] conditions; }
        [Serializable] private class File { public Deadline[] deadlines; }

        private File _file;
        private float _next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<TideEchoGame>() == null || FindObjectOfType<StoryDeadlines>() != null) return;
            new GameObject("StoryDeadlines").AddComponent<StoryDeadlines>();
        }

        private void Awake()
        {
            var asset = Resources.Load<TextAsset>(ConfigPath);
            if (asset != null) _file = JsonUtility.FromJson<File>(asset.text);
        }

        private void Update()
        {
            if (_file?.deadlines == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            var game = TideEchoGame.Instance;
            if (game == null || DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding) return;

            int now = game.State.NowAbsolute;
            foreach (var d in _file.deadlines)
            {
                if (d == null || string.IsNullOrEmpty(d.node)) continue;
                string flag = "deadline_" + d.id;
                if (game.State.HasFlag(flag)) continue;
                StoryLogic.TryParseClock(d.at, out int m);
                if (now < d.day * 1440 + m) continue;
                if (d.conditions != null && !StoryLogic.Check(d.conditions)) continue;
                game.State.SetFlag(flag, true);
                game.Dialogue?.StartNode(d.node);
                return;
            }
        }
    }
}
