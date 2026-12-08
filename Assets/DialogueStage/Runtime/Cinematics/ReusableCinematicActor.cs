using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace DialogueStage
{
    /// <summary>
    /// 可以被演出操作的角色：走到某处、转向、播动作、触发事件。
    /// 动画交给同一物体上实现了 ICinematicActorAnimation 的组件；没有的话只移动位置，不播动画。
    /// 行走时按四方向拆成先横后竖（或先竖后横）两段，每段播对应方向的 walk。
    /// </summary>
    public class ReusableCinematicActor : MonoBehaviour
    {
        [Serializable]
        public class CueEvent
        {
            public string cue;
            public UnityEvent onCue;
        }

        [Tooltip("演出数据里用来指定这个角色的 id。玩家用 \"player\"。")]
        public string actorId;
        public float defaultMoveSeconds = 0.6f;
        [Tooltip("走位时只走横竖两段（俯视角四方向游戏用）。关掉则直线移动。")]
        public bool axisAlignedMoves = true;
        public string walkAction = "walk";
        public string idleAction = "idle";
        public float defaultActionSeconds = 0.45f;
        public CueEvent[] cueEvents;

        private Coroutine _moveRoutine;
        private ICinematicActorAnimation _animation;
        private bool _animationResolved;

        public bool IsMoving => _moveRoutine != null;

        public ICinematicActorAnimation Animation
        {
            get
            {
                if (!_animationResolved || (_animation as UnityEngine.Object) == null)
                {
                    _animation = GetComponent<ICinematicActorAnimation>();
                    _animationResolved = true;
                }
                return _animation;
            }
        }

        public Vector2 Facing => Animation != null ? Animation.Facing : Vector2.down;

        public void MoveTo(Vector3 worldPosition) => MoveTo(worldPosition, defaultMoveSeconds);

        public void MoveTo(Vector3 worldPosition, float seconds)
        {
            if (_moveRoutine != null) StopCoroutine(_moveRoutine);
            _moveRoutine = StartCoroutine(MoveRoutine(worldPosition, Mathf.Max(0.01f, seconds)));
        }

        public void LookAt(Transform target)
        {
            if (target != null) LookAt(target.position);
        }

        public void LookAt(Vector3 worldPosition)
        {
            Vector2 delta = worldPosition - transform.position;
            if (delta.sqrMagnitude < 0.001f) return;
            Face(delta);
        }

        /// <summary>转向（保持待机动作）。</summary>
        public void Face(Vector2 direction)
        {
            Animation?.SetLoop(idleAction, Snap(direction));
        }

        /// <summary>播一次性动作，朝向不变。</summary>
        public void PlayAction(string action, float seconds = -1f)
        {
            if (string.IsNullOrEmpty(action)) return;
            Animation?.PlayOnce(action, Facing, seconds > 0f ? seconds : defaultActionSeconds);
        }

        public void PlayCue(string cue)
        {
            if (cueEvents == null || string.IsNullOrEmpty(cue)) return;
            foreach (var evt in cueEvents)
                if (evt != null && string.Equals(evt.cue, cue, StringComparison.OrdinalIgnoreCase))
                    evt.onCue?.Invoke();
        }

        private IEnumerator MoveRoutine(Vector3 target, float seconds)
        {
            Vector3 start = transform.position;
            Vector3 delta = target - start;

            if (axisAlignedMoves && Mathf.Abs(delta.x) > 0.01f && Mathf.Abs(delta.y) > 0.01f)
            {
                // 先走长的一段，再走短的一段，时间按距离分配。
                bool horizontalFirst = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
                Vector3 corner = horizontalFirst ? new Vector3(target.x, start.y, start.z) : new Vector3(start.x, target.y, start.z);
                float d1 = Vector3.Distance(start, corner), d2 = Vector3.Distance(corner, target);
                float t1 = seconds * d1 / Mathf.Max(0.001f, d1 + d2);
                yield return Segment(start, corner, t1, false);
                yield return Segment(corner, target, seconds - t1, true);
            }
            else
            {
                yield return Segment(start, target, seconds, true);
            }

            _moveRoutine = null;
        }

        private IEnumerator Segment(Vector3 from, Vector3 to, float seconds, bool last)
        {
            Vector2 dir = Snap(to - from);
            Animation?.SetLoop(walkAction, dir);

            float elapsed = 0f;
            seconds = Mathf.Max(0.01f, seconds);
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(elapsed / seconds));
                yield return null;
            }
            transform.position = to;
            if (last) Animation?.SetLoop(idleAction, dir);
        }

        /// <summary>把任意方向吸附到上下左右。</summary>
        public static Vector2 Snap(Vector2 v)
        {
            if (v.sqrMagnitude < 0.0001f) return Vector2.down;
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) return v.x >= 0 ? Vector2.right : Vector2.left;
            return v.y >= 0 ? Vector2.up : Vector2.down;
        }
    }
}
