using UnityEngine;

namespace TideEcho
{
    [RequireComponent(typeof(ReusableCinematicActor))]
    public class TideEchoCinematicActorBridge : MonoBehaviour
    {
        public CompositeCharacterAnimator animator;
        public Direction4 facing = Direction4.Down;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<CompositeCharacterAnimator>();
        }

        public void Face(Direction4 direction)
        {
            facing = direction;
            animator?.SetAction("idle", facing);
        }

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
