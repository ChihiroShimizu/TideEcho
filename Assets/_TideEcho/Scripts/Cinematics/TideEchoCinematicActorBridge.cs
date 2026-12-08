using CharacterAnim2D;
using CharacterAnim2D.DialogueStageIntegration;
using DialogueStage;
using UnityEngine;

namespace TideEcho
{
    /// <summary>潮汐回声的演出角色桥接。通用逻辑在 CompositeAnimatorCinematicAdapter，这里保留旧接口。</summary>
    [RequireComponent(typeof(ReusableCinematicActor))]
    public class TideEchoCinematicActorBridge : CompositeAnimatorCinematicAdapter
    {
        public void PlayUpperOnce(string action)
        {
            animator?.PlayActionOnce(action, facing, 0.45f);
        }

        public void SetUpper(string action)
        {
            animator?.SetAction(action, facing);
        }
    }
}
