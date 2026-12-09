using System;
using UnityEngine;
using DialogueStage;

namespace TideEcho
{
    /// <summary>
    /// 剧情时刻（Resources/Story/deadlines.json）：
    ///   · 截止时刻：到点且条件满足时播放 node（错过某个时刻要有后果）。
    ///   · 定时事件：写了 area（和 until）时，只有玩家此刻在这个区域、时间在 [at, until) 之间才播放；
    ///     不在场就不播（事件照样“发生了”，玩家之后看到的是痕迹）。
    /// 每个周目各触发一次；对话、回溯、切换区域、剧情界面打开时顺延。
    /// </summary>
    public class StoryDeadlines : MonoBehaviour
    {
        public const string ConfigPath = "Story/deadlines";

        [Serializable] private class Deadline { public string id; public int day; public string at; public string until; public string area; public string node; public DialogueCondition[] conditions; }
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
            if (AreaManager.IsTransitioning || StoryUi.ModalOpen) return;
            string areaNow = AreaManager.Instance != null && AreaManager.Instance.CurrentArea != null ? AreaManager.Instance.CurrentArea.areaId : "";

            int now = game.State.NowAbsolute;
            foreach (var d in _file.deadlines)
            {
                if (d == null || string.IsNullOrEmpty(d.node)) continue;
                string flag = "deadline_" + d.id;
                if (game.State.HasFlag(flag)) continue;
                StoryLogic.TryParseClock(d.at, out int m);
                int day = d.day > 0 ? d.day : game.State.loop.day;
                if (now < day * 1440 + m) continue;
                if (!string.IsNullOrEmpty(d.area))
                {
                    if (!string.IsNullOrEmpty(d.until) && StoryLogic.TryParseClock(d.until, out int u) && now >= day * 1440 + u) continue;
                    if (!AreaMatches(d.area, areaNow)) continue;
                }
                if (d.conditions != null && !StoryLogic.Check(d.conditions)) continue;
                game.State.SetFlag(flag, true);
                game.Dialogue?.StartNode(d.node);
                return;
            }
        }

        /// <summary>area 可以写多个区域，用 | 分隔。</summary>
        private static bool AreaMatches(string spec, string areaNow)
        {
            if (string.IsNullOrEmpty(areaNow)) return false;
            foreach (var a in spec.Split('|'))
                if (a.Trim() == areaNow) return true;
            return false;
        }
    }
}
