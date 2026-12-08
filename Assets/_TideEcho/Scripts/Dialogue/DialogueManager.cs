using System.Collections.Generic;
using CharacterAnim2D;
using DialogueStage;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 潮汐回声的对话入口。对话流程在通用模块 DialogueStage.DialogueRunner 里，
    /// 这里只接上游戏规则（TideEchoDialogueHooks）、镜头和道具查询。
    /// </summary>
    public class DialogueManager : DialogueRunner
    {
        private void Awake()
        {
            Hooks = new TideEchoDialogueHooks();
            if (ReusableCinematicDirector.DefaultCameraRig == null)
                ReusableCinematicDirector.DefaultCameraRig = new TideEchoCinematicCamera();
        }

        protected override void Start()
        {
            base.Start();
            EnsureActorBridges();
        }

        /// <summary>场景里有动画但没有桥接组件的演出角色，补上桥接，让演出能播行走和动作。</summary>
        public static void EnsureActorBridges()
        {
            foreach (var actor in FindObjectsOfType<ReusableCinematicActor>(true))
            {
                if (actor == null || actor.GetComponent<ICinematicActorAnimation>() != null) continue;
                if (actor.GetComponent<CompositeCharacterAnimator>() == null) continue;
                actor.gameObject.AddComponent<TideEchoCinematicActorBridge>();
            }
        }

        /// <summary>
        /// 从 startNodeId 出发（沿选项、分支）是否有可能发放 itemId。
        /// 调查点用它判断：道具交给对话发放（尊重“暂时离开”之类的选项），还是交互时直接拾取。
        /// </summary>
        public bool CanGrantItem(string startNodeId, string itemId)
        {
            if (string.IsNullOrEmpty(startNodeId) || string.IsNullOrEmpty(itemId)) return false;

            var visited = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(startNodeId);
            while (stack.Count > 0)
            {
                string id = stack.Pop();
                if (string.IsNullOrEmpty(id) || id == "END" || !visited.Add(id)) continue;
                if (!TryGetNode(id, out var node)) continue;

                if (GrantsItem(node.effects, itemId)) return true;
                if (node.cinematicBeats != null)
                    foreach (var beat in node.cinematicBeats)
                        if (beat != null && GrantsItem(beat.effects, itemId)) return true;
                if (node.branches != null)
                    foreach (var branch in node.branches)
                        if (branch != null) stack.Push(branch.nextNode);
                if (node.choices != null)
                    foreach (var choice in node.choices)
                    {
                        if (choice == null) continue;
                        if (GrantsItem(choice.effects, itemId)) return true;
                        stack.Push(choice.nextNode);
                    }
            }
            return false;
        }

        private static bool GrantsItem(DialogueEffect[] effects, string itemId)
        {
            if (effects == null) return false;
            foreach (var e in effects)
                if (e != null && (e.op == "item" || e.op == "anchor") && e.key == itemId) return true;
            return false;
        }
    }
}
