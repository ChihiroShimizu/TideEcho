using DialogueStage;
using UnityEngine;

namespace CharacterAnim2D.DialogueStageIntegration
{
    /// <summary>
    /// 让 DialogueStage 的演出角色用 CompositeCharacterAnimator 播动画。
    /// 挂在同时有 ReusableCinematicActor 和 CompositeCharacterAnimator 的物体上即可。
    /// </summary>
    public class CompositeAnimatorCinematicAdapter : MonoBehaviour, ICinematicActorAnimation
    {
        public CompositeCharacterAnimator animator;
        public Direction4 facing = Direction4.Down;

        public Vector2 Facing => Direction4Util.ToVector(facing);

        protected virtual void Awake()
        {
            if (animator == null) animator = GetComponent<CompositeCharacterAnimator>();
        }

        public void SetLoop(string action, Vector2 direction)
        {
            facing = Direction4Util.FromVector(direction, facing);
            if (animator == null) animator = GetComponent<CompositeCharacterAnimator>();
            animator?.SetAction(action, facing);
        }

        public void PlayOnce(string action, Vector2 direction, float seconds)
        {
            facing = Direction4Util.FromVector(direction, facing);
            if (animator == null) animator = GetComponent<CompositeCharacterAnimator>();
            animator?.PlayActionOnce(action, facing, seconds);
        }

        /// <summary>只转身，播待机动作。</summary>
        public void Face(Direction4 direction)
        {
            facing = direction;
            animator?.SetAction("idle", facing);
        }
    }
}

