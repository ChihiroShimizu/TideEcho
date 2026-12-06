using System;
using System.Collections;
using TideEcho;
using UnityEngine;
using UnityEngine.UI;

public class ReusableCinematicDirector : MonoBehaviour
{
    public static ReusableCinematicDirector Instance { get; private set; }

    [Header("References")]
    public Canvas canvas;
    public ReusableDialogueView dialogueView;
    public RectTransform topMask;
    public RectTransform bottomMask;
    public RectTransform subtitleRoot;
    public Text subtitleSpeakerText;
    public Text subtitleBodyText;
    public Image screenEffectImage;

    [Header("Letterbox")]
    public float maskHeight = 142f;
    public float transitionSeconds = 0.42f;
    public Color maskColor = new Color(0.005f, 0.009f, 0.014f, 0.96f);
    public Color echoEffectColor = new Color(0.65f, 0.92f, 1f, 0.42f);

    [Header("Dialogue")]
    public bool useDialoguePanel = true;
    public bool useSubtitleFallback = true;

    private Coroutine _transition;
    private Coroutine _effectRoutine;
    private GameObject _cameraAnchor;
    private Transform _previousCameraTarget;
    private bool _active;

    public bool IsActive => _active || (_transition != null && GetMaskProgress() > 0.01f);

    private void Awake()
    {
        if (Instance == null) Instance = this;
        EnsureRig();
        SetMaskProgress(0f);
    }

    public void Enter()
    {
        if (_active && GetMaskProgress() >= 0.98f) return;
        SetActive(true, transitionSeconds);
    }

    public void Exit()
    {
        SetActive(false, transitionSeconds);
    }

    public void SetActive(bool active, float seconds)
    {
        EnsureRig();
        float target = active ? 1f : 0f;
        if (_active == active && Mathf.Abs(GetMaskProgress() - target) < 0.01f)
            return;

        _active = active;

        if (_transition != null) StopCoroutine(_transition);
        _transition = StartCoroutine(AnimateMask(target, Mathf.Max(0.01f, seconds)));
    }

    public void ShowLine(string speaker, string body, Sprite portrait, Action onContinue)
    {
        Enter();
        HideSubtitle();
        SendMasksBehindDialogue();

        if (useDialoguePanel && dialogueView != null)
        {
            dialogueView.ShowLine(speaker, body, portrait, onContinue);
            return;
        }

        if (useSubtitleFallback)
        {
            ShowSubtitle(speaker, body);
        }
    }

    public void ShowChoices(System.Collections.Generic.IReadOnlyList<string> choices, Action<int> onChoose)
    {
        Enter();
        HideSubtitle();
        SendMasksBehindDialogue();
        if (dialogueView != null)
        {
            dialogueView.ShowChoices(choices, onChoose);
        }
    }

    public void HideDialogue(bool exitCinematic = true)
    {
        if (dialogueView != null) dialogueView.Hide();
        HideSubtitle();
        if (exitCinematic)
        {
            RestoreCameraTarget();
            Exit();
        }
    }

    public void ApplyBeat(CinematicBeat beat)
    {
        if (beat == null) return;
        Enter();

        var actor = ResolveActor(beat.actor);
        if (actor != null)
        {
            if (beat.showActor) actor.gameObject.SetActive(true);
            if (beat.setPosition) actor.transform.position = beat.position;

            if (beat.lookAtPosition)
                actor.LookAt(beat.lookAt);
            else if (!string.IsNullOrEmpty(beat.face) && TryParseDirection(beat.face, out var direction))
                actor.Face(direction);

            if (beat.moveToPosition) actor.MoveTo(beat.moveTo, beat.moveSeconds > 0f ? beat.moveSeconds : actor.defaultMoveSeconds);
            if (!string.IsNullOrEmpty(beat.action)) PlayActorAction(actor, beat.action);
            if (!string.IsNullOrEmpty(beat.cue)) actor.PlayCue(beat.cue);
            if (beat.hideActor) actor.gameObject.SetActive(false);
        }

        var cameraTarget = ResolveActor(string.IsNullOrEmpty(beat.cameraTarget) ? beat.actor : beat.cameraTarget);
        if (cameraTarget != null)
        {
            SetCameraTarget(cameraTarget.transform);
        }
        else if (beat.lookAtPosition)
        {
            SetCameraPosition(beat.lookAt);
        }

        PlayEffect(beat.effect);
    }

    public void ShowSubtitle(string speaker, string body)
    {
        EnsureRig();

        if (subtitleRoot == null) return;
        if (subtitleSpeakerText != null)
        {
            subtitleSpeakerText.text = string.IsNullOrEmpty(speaker) ? "" : speaker;
            subtitleSpeakerText.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
        }

        if (subtitleBodyText != null) subtitleBodyText.text = body ?? "";
        subtitleRoot.gameObject.SetActive(true);
    }

    public void HideSubtitle()
    {
        if (subtitleRoot != null) subtitleRoot.gameObject.SetActive(false);
    }

    private IEnumerator AnimateMask(float target, float seconds)
    {
        float start = GetMaskProgress();
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            t = t * t * (3f - 2f * t);
            SetMaskProgress(Mathf.Lerp(start, target, t));
            yield return null;
        }

        SetMaskProgress(target);
        _transition = null;
    }

    private float GetMaskProgress()
    {
        if (topMask == null) return _active ? 1f : 0f;
        return Mathf.Clamp01(topMask.sizeDelta.y / Mathf.Max(1f, maskHeight));
    }

    private void SetMaskProgress(float progress)
    {
        EnsureRig();
        float h = Mathf.Lerp(0f, maskHeight, Mathf.Clamp01(progress));
        if (topMask != null) topMask.sizeDelta = new Vector2(0f, h);
        if (bottomMask != null) bottomMask.sizeDelta = new Vector2(0f, h);
    }

    public void EnsureRig()
    {
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        if (topMask != null && bottomMask != null)
        {
            Transform existingMaskRoot = topMask.parent != null ? topMask.parent : transform;
            if (subtitleRoot == null || subtitleSpeakerText == null || subtitleBodyText == null)
                CreateSubtitleRig(existingMaskRoot);
            if (screenEffectImage == null) CreateScreenEffectRig(existingMaskRoot);
            SendMasksBehindDialogue();
            return;
        }

        Transform existing = transform.Find("CinematicMasks");
        RectTransform maskRoot;
        if (existing != null)
        {
            maskRoot = existing as RectTransform;
        }
        else
        {
            var rootGo = new GameObject("CinematicMasks");
            rootGo.transform.SetParent(transform, false);
            maskRoot = rootGo.AddComponent<RectTransform>();
            maskRoot.anchorMin = Vector2.zero;
            maskRoot.anchorMax = Vector2.one;
            maskRoot.offsetMin = Vector2.zero;
            maskRoot.offsetMax = Vector2.zero;
        }

        if (topMask == null) topMask = CreateMask(maskRoot, "TopMask", true);
        if (bottomMask == null) bottomMask = CreateMask(maskRoot, "BottomMask", false);
        if (subtitleRoot == null || subtitleSpeakerText == null || subtitleBodyText == null)
            CreateSubtitleRig(maskRoot);
        if (screenEffectImage == null) CreateScreenEffectRig(maskRoot);

        SendMasksBehindDialogue();
    }

    private void SendMasksBehindDialogue()
    {
        if (topMask != null)
        {
            topMask.transform.SetAsFirstSibling();
        }

        if (bottomMask != null)
        {
            bottomMask.transform.SetSiblingIndex(topMask != null ? 1 : 0);
        }

        Transform maskRoot = topMask != null ? topMask.parent : bottomMask != null ? bottomMask.parent : transform.Find("CinematicMasks");
        if (maskRoot != null) maskRoot.SetAsFirstSibling();
    }

    private ReusableCinematicActor ResolveActor(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        string normalizedKey = NormalizeKey(key);

        if (normalizedKey == "player")
        {
            var player = FindObjectOfType<PlayerController2D>();
            if (player != null)
            {
                var actor = player.GetComponent<ReusableCinematicActor>();
                if (actor != null) return actor;
            }
        }

        // 同一角色可能有多个日程实例（白天 / 夜里），优先当前显示的那个。
        var actors = FindObjectsOfType<ReusableCinematicActor>(true);
        System.Array.Sort(actors, (a, b) => (b != null && b.gameObject.activeInHierarchy).CompareTo(a != null && a.gameObject.activeInHierarchy));
        foreach (var actor in actors)
        {
            if (actor == null) continue;
            if (NormalizeKey(actor.actorId) == normalizedKey) return actor;
            if (NormalizeKey(actor.name) == normalizedKey) return actor;
        }

        foreach (var actor in actors)
        {
            if (actor == null) continue;
            string normalizedName = NormalizeKey(actor.name);
            if (normalizedName.Contains(normalizedKey) || normalizedKey.Contains(normalizedName)) return actor;
        }

        return null;
    }

    private static string NormalizeKey(string value)
    {
        return string.IsNullOrEmpty(value)
            ? ""
            : value.Replace("NPC_", "").Replace(" ", "").Trim().ToLowerInvariant();
    }

    private static bool TryParseDirection(string value, out Direction4 direction)
    {
        direction = Direction4.Down;
        if (string.IsNullOrEmpty(value)) return false;

        switch (value.Trim().ToLowerInvariant())
        {
            case "up":
            case "back":
            case "north":
                direction = Direction4.Up;
                return true;
            case "down":
            case "front":
            case "south":
                direction = Direction4.Down;
                return true;
            case "left":
            case "west":
                direction = Direction4.Left;
                return true;
            case "right":
            case "east":
                direction = Direction4.Right;
                return true;
            default:
                return false;
        }
    }

    private static void PlayActorAction(ReusableCinematicActor actor, string action)
    {
        if (actor == null || string.IsNullOrEmpty(action)) return;

        var bridge = actor.GetComponent<TideEchoCinematicActorBridge>();
        if (bridge != null)
        {
            bridge.PlayUpperOnce(action);
            return;
        }

        var animator = actor.GetComponent<CompositeCharacterAnimator>();
        animator?.PlayActionOnce(action, Direction4.Down, 0.45f);
    }

    private void SetCameraTarget(Transform target)
    {
        var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        if (cameraFollow == null || target == null) return;

        if (_previousCameraTarget == null) _previousCameraTarget = cameraFollow.target;
        cameraFollow.target = target;
    }

    private void SetCameraPosition(Vector3 position)
    {
        if (_cameraAnchor == null) _cameraAnchor = new GameObject("CinematicCameraAnchor");
        _cameraAnchor.transform.position = position;
        SetCameraTarget(_cameraAnchor.transform);
    }

    private void RestoreCameraTarget()
    {
        var cameraFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow2D>() : null;
        if (cameraFollow == null) return;

        if (_previousCameraTarget != null)
        {
            cameraFollow.target = _previousCameraTarget;
            _previousCameraTarget = null;
            return;
        }

        var player = FindObjectOfType<PlayerController2D>();
        if (player != null) cameraFollow.target = player.transform;
    }

    private void PlayEffect(string effect)
    {
        if (string.IsNullOrEmpty(effect)) return;
        EnsureRig();

        Color color = echoEffectColor;
        switch (effect.Trim().ToLowerInvariant())
        {
            case "dark":
            case "memory":
                color = new Color(0.18f, 0.24f, 0.32f, 0.18f);
                break;
            case "tide":
                color = new Color(0.35f, 0.78f, 0.9f, 0.18f);
                break;
            case "flash":
                color = new Color(0.72f, 0.94f, 1f, 0.26f);
                break;
        }

        if (_effectRoutine != null)
        {
            StopCoroutine(_effectRoutine);
            if (screenEffectImage != null)
            {
                screenEffectImage.color = Color.clear;
                screenEffectImage.gameObject.SetActive(false);
            }
        }
        _effectRoutine = StartCoroutine(FlashEffect(color, 0.42f));
    }

    private IEnumerator FlashEffect(Color color, float seconds)
    {
        if (screenEffectImage == null) yield break;

        screenEffectImage.gameObject.SetActive(true);
        screenEffectImage.transform.SetAsLastSibling();
        float elapsed = 0f;
        float startAlpha = color.a;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);
            float pulse = t < 0.28f
                ? Mathf.SmoothStep(0f, 1f, t / 0.28f)
                : Mathf.SmoothStep(1f, 0f, (t - 0.28f) / 0.72f);
            color.a = startAlpha * pulse;
            screenEffectImage.color = color;
            yield return null;
        }

        screenEffectImage.color = Color.clear;
        screenEffectImage.gameObject.SetActive(false);
        _effectRoutine = null;
    }

    private RectTransform CreateMask(Transform parent, string name, bool top)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = top ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        rect.anchorMax = top ? new Vector2(1f, 1f) : new Vector2(1f, 0f);
        rect.pivot = top ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;

        var image = go.AddComponent<Image>();
        image.color = maskColor;
        image.raycastTarget = false;
        return rect;
    }

    private void CreateSubtitleRig(Transform parent)
    {
        Transform existing = parent.Find("CinematicSubtitles");
        if (existing != null)
        {
            subtitleRoot = existing as RectTransform;
            if (subtitleRoot != null)
            {
                subtitleSpeakerText = subtitleRoot.Find("Speaker")?.GetComponent<Text>();
                subtitleBodyText = subtitleRoot.Find("Body")?.GetComponent<Text>();
            }
            return;
        }

        var rootGo = new GameObject("CinematicSubtitles");
        rootGo.transform.SetParent(parent, false);
        subtitleRoot = rootGo.AddComponent<RectTransform>();
        subtitleRoot.anchorMin = new Vector2(0.5f, 0f);
        subtitleRoot.anchorMax = new Vector2(0.5f, 0f);
        subtitleRoot.pivot = new Vector2(0.5f, 0f);
        subtitleRoot.anchoredPosition = new Vector2(0f, maskHeight + 28f);
        subtitleRoot.sizeDelta = new Vector2(1240f, 120f);

        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.015f, 0.025f, 0.03f, 0.72f);
        bg.raycastTarget = false;

        subtitleSpeakerText = CreateSubtitleText(subtitleRoot, "Speaker", new Vector2(0f, 74f), 24, FontStyle.Bold);
        subtitleSpeakerText.color = new Color(0.72f, 0.91f, 0.88f, 1f);

        subtitleBodyText = CreateSubtitleText(subtitleRoot, "Body", new Vector2(0f, 22f), 30, FontStyle.Normal);
        subtitleBodyText.color = new Color(0.94f, 0.98f, 0.95f, 1f);
        subtitleRoot.gameObject.SetActive(false);
    }

    private void CreateScreenEffectRig(Transform parent)
    {
        Transform existing = parent.Find("CinematicScreenEffect");
        if (existing != null)
        {
            screenEffectImage = existing.GetComponent<Image>();
            if (screenEffectImage != null) return;
        }

        var go = new GameObject("CinematicScreenEffect");
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        screenEffectImage = go.AddComponent<Image>();
        screenEffectImage.color = Color.clear;
        screenEffectImage.raycastTarget = false;
        go.SetActive(false);
    }

    private static Text CreateSubtitleText(Transform parent, string name, Vector2 anchoredPosition, int fontSize, FontStyle style)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(-72f, 38f);

        var text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.raycastTarget = false;
        return text;
    }
}
