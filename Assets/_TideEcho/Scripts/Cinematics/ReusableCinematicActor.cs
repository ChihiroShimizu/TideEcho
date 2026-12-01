using System;
using System.Collections;
using TideEcho;
using UnityEngine;
using UnityEngine.Events;

public class ReusableCinematicActor : MonoBehaviour
{
    [Serializable]
    public class CueEvent
    {
        public string cue;
        public UnityEvent onCue;
    }

    public string actorId;
    public float defaultMoveSeconds = 0.6f;
    public CueEvent[] cueEvents;

    private Coroutine _moveRoutine;

    public void MoveTo(Vector3 worldPosition)
    {
        MoveTo(worldPosition, defaultMoveSeconds);
    }

    public void MoveTo(Vector3 worldPosition, float seconds)
    {
        if (_moveRoutine != null) StopCoroutine(_moveRoutine);
        _moveRoutine = StartCoroutine(MoveRoutine(worldPosition, Mathf.Max(0.01f, seconds)));
    }

    public void LookAt(Transform target)
    {
        if (target == null) return;
        LookAt(target.position);
    }

    public void LookAt(Vector3 worldPosition)
    {
        Vector3 delta = worldPosition - transform.position;
        if (delta.sqrMagnitude < 0.001f) return;

        Face(Direction4Util.FromVector(delta, Direction4.Down));
    }

    public void PlayCue(string cue)
    {
        if (cueEvents == null || string.IsNullOrEmpty(cue)) return;

        foreach (var evt in cueEvents)
        {
            if (evt != null && string.Equals(evt.cue, cue, StringComparison.OrdinalIgnoreCase))
            {
                evt.onCue?.Invoke();
            }
        }
    }

    private IEnumerator MoveRoutine(Vector3 target, float seconds)
    {
        Vector3 start = transform.position;
        var animator = GetComponent<CompositeCharacterAnimator>();
        Direction4 facing = Direction4Util.FromVector(target - start, Direction4.Down);
        Face(facing);
        animator?.SetAction("walk", facing);

        float elapsed = 0f;

        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            t = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(start, target, t);
            yield return null;
        }

        transform.position = target;
        animator?.SetAction("idle", facing);
        _moveRoutine = null;
    }

    public void Face(Direction4 direction)
    {
        var bridge = GetComponent<TideEchoCinematicActorBridge>();
        if (bridge != null)
        {
            bridge.Face(direction);
            return;
        }

        var animator = GetComponent<CompositeCharacterAnimator>();
        animator?.SetAction("idle", direction);
    }
}
