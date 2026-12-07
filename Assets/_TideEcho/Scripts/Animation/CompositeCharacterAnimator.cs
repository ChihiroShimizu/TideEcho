using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
#endif

namespace TideEcho
{
    [Serializable]
    public class DirectionalSpriteFrames
    {
        public Direction4 direction = Direction4.Down;
        public Sprite[] frames;
    }

    [Serializable]
    public class ActionSpriteSet
    {
        public string action = "idle";
        public DirectionalSpriteFrames[] directions;
    }

    public class CompositeCharacterAnimator : MonoBehaviour
    {
        [Header("Renderers")]
        public SpriteRenderer mainRenderer;
        public SpriteRenderer lowerRenderer;
        public SpriteRenderer upperRenderer;
        public SpriteRenderer propRenderer;

        [Header("Frame Sets")]
        public ActionSpriteSet[] actionSets;
        public ActionSpriteSet[] lowerActionSets;
        public ActionSpriteSet[] upperActionSets;

        [Header("Playback")]
        public float fps = 8f;
        public float idleFps = 3f;
        public string defaultAction = "idle";

        private string _action;
        private string _baseAction;
        private Direction4 _direction = Direction4.Down;
        private float _timer;
        private int _frame;
        // 当前动作/方向解析出的帧序列缓存；只有动作或方向变化时才重新查找。
        private Sprite[] _cachedFrames;
        private bool _framesDirty = true;
        private bool _pingPongForward = true;
        private float _overrideUntil;

        private void Awake()
        {
            EnsureSingleRenderer();
#if UNITY_EDITOR
            EnsureEditorFullBodyFrames();
#endif
            _action = defaultAction;
            _baseAction = defaultAction;
            ApplyFrame();
        }

        private void OnValidate()
        {
            EnsureSingleRenderer();
        }

        private void Update()
        {
            Tick();
        }

        public void SetAction(string action, Direction4 direction)
        {
            if (Time.time < _overrideUntil) return;

            _baseAction = string.IsNullOrEmpty(action) ? defaultAction : action;
            SetActionInternal(_baseAction, direction);
        }

        /// <summary>这个角色有没有某个动作的帧（任一朝向）。用来在可选动作（如打着手电走路）缺图时退回普通动作。</summary>
        public bool HasAction(string action)
        {
            var sets = GetActionSets();
            if (sets == null || string.IsNullOrEmpty(action)) return false;
            foreach (var set in sets)
            {
                if (set == null || set.directions == null || !string.Equals(set.action, action, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var d in set.directions)
                    if (d != null && HasUsableFrames(d.frames)) return true;
            }
            return false;
        }

        public void PlayActionOnce(string action, Direction4 direction, float duration)
        {
            _overrideUntil = Time.time + duration;
            SetActionInternal(string.IsNullOrEmpty(action) ? defaultAction : action, direction);
        }

        public void SetLower(string action, Direction4 direction)
        {
            SetAction(action, direction);
        }

        public void SetUpper(string action, Direction4 direction)
        {
            SetAction(action, direction);
        }

        public void PlayUpperOnce(string action, Direction4 direction, float duration)
        {
            PlayActionOnce(action, direction, duration);
        }

        private void SetActionInternal(string action, Direction4 direction)
        {
            if (_action != action || _direction != direction)
            {
                _action = action;
                _direction = direction;
                _framesDirty = true;
                _frame = 0;
                _pingPongForward = true;
                _timer = 0f;
                ApplyFrame();
            }
        }

        private void Tick()
        {
            if (Time.time >= _overrideUntil && _overrideUntil > 0f)
            {
                _overrideUntil = 0f;
                SetActionInternal(_baseAction, _direction);
            }

            var renderer = GetRenderer();
            var frames = GetCurrentFrames();
            if (frames == null || frames.Length == 0 || renderer == null)
            {
                if (renderer != null) renderer.sprite = null;
                return;
            }

            _timer += Time.deltaTime;
            float actionFps = IsIdleAction(_action) ? idleFps : fps;
            if (_timer >= 1f / Mathf.Max(1f, actionFps))
            {
                _timer = 0f;
                _frame = GetNextFrameIndex(frames.Length);
                renderer.sprite = frames[_frame];
            }
        }

        private void ApplyFrame()
        {
            var renderer = GetRenderer();
            _framesDirty = true;
            var frames = GetCurrentFrames();
            _frame = 0;
            _pingPongForward = true;
            if (renderer != null) renderer.sprite = frames != null && frames.Length > 0 ? frames[0] : null;
        }

        private Sprite[] GetCurrentFrames()
        {
            if (_framesDirty || _cachedFrames == null)
            {
                _cachedFrames = ResolveFrames(GetActionSets(), _action, _direction, defaultAction);
                _framesDirty = false;
            }
            return _cachedFrames;
        }

        private int GetNextFrameIndex(int frameCount)
        {
            if (frameCount <= 1) return 0;
            if (!IsIdleAction(_action)) return (_frame + 1) % frameCount;

            if (_pingPongForward)
            {
                if (_frame < frameCount - 1) return _frame + 1;
                _pingPongForward = false;
                return frameCount - 2;
            }

            if (_frame > 0) return _frame - 1;
            _pingPongForward = true;
            return 1;
        }

        private static bool IsIdleAction(string action)
        {
            return string.Equals(action, "idle", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "neutral", StringComparison.OrdinalIgnoreCase)
                || string.Equals(action, "float_idle", StringComparison.OrdinalIgnoreCase);
        }

        private SpriteRenderer GetRenderer()
        {
            if (mainRenderer != null) return mainRenderer;
            if (lowerRenderer != null) return lowerRenderer;
            return GetComponentInChildren<SpriteRenderer>();
        }

        private ActionSpriteSet[] GetActionSets()
        {
            if (HasAnyFrames(actionSets)) return actionSets;
            if (HasAnyFrames(lowerActionSets)) return lowerActionSets;
            return upperActionSets;
        }

        private void EnsureSingleRenderer()
        {
            if (mainRenderer == null) mainRenderer = lowerRenderer != null ? lowerRenderer : GetComponentInChildren<SpriteRenderer>();

            if (mainRenderer != null)
            {
                mainRenderer.transform.localPosition = Vector3.zero;
                mainRenderer.enabled = true;
            }

            if (upperRenderer != null && upperRenderer != mainRenderer)
            {
                upperRenderer.sprite = null;
                upperRenderer.enabled = false;
            }

            if (propRenderer != null && propRenderer != mainRenderer)
            {
                propRenderer.sprite = null;
                propRenderer.enabled = false;
            }
        }

        private static Sprite[] FindFrames(ActionSpriteSet[] sets, string action, Direction4 direction)
        {
            if (sets == null) return null;
            foreach (var set in sets)
            {
                if (set == null || !string.Equals(set.action, action, StringComparison.OrdinalIgnoreCase)) continue;
                if (set.directions == null) continue;
                foreach (var d in set.directions)
                {
                    if (d != null && d.direction == direction) return d.frames;
                }
            }
            return null;
        }

        private static Sprite[] ResolveFrames(ActionSpriteSet[] sets, string action, Direction4 direction, string defaultAction)
        {
            var frames = FindFrames(sets, action, direction);
            if (HasUsableFrames(frames)) return frames;

            if (!string.Equals(action, defaultAction, StringComparison.OrdinalIgnoreCase))
            {
                frames = FindFrames(sets, defaultAction, direction);
                if (HasUsableFrames(frames)) return frames;
            }

            frames = FindFrames(sets, action, Direction4.Down);
            if (HasUsableFrames(frames)) return frames;

            if (!string.Equals(action, defaultAction, StringComparison.OrdinalIgnoreCase))
            {
                frames = FindFrames(sets, defaultAction, Direction4.Down);
                if (HasUsableFrames(frames)) return frames;
            }

            return FindFirstFrames(sets);
        }

        private static bool HasAnyFrames(ActionSpriteSet[] sets)
        {
            return FindFirstFrames(sets) != null;
        }

        private static bool HasUsableFrames(Sprite[] frames)
        {
            return frames != null && frames.Length > 0;
        }

        private static Sprite[] FindFirstFrames(ActionSpriteSet[] sets)
        {
            if (sets == null) return null;
            foreach (var set in sets)
            {
                if (set?.directions == null) continue;
                foreach (var direction in set.directions)
                {
                    if (direction != null && HasUsableFrames(direction.frames)) return direction.frames;
                }
            }

            return null;
        }

#if UNITY_EDITOR
        private void EnsureEditorFullBodyFrames()
        {
            if (HasAnyFrames(actionSets)) return;

            string characterId = InferCharacterId(gameObject);
            if (string.IsNullOrEmpty(characterId)) return;

            string root = "Assets/_TideEcho/Art/CharacterFullBody/" + characterId;
            var sets = BuildEditorFrameSets(root);
            if (!HasAnyFrames(sets)) return;

            actionSets = sets;
            lowerActionSets = sets;
            _framesDirty = true;
            defaultAction = PickEditorDefaultAction(sets, "idle", "float_idle", "neutral");
        }

        private static ActionSpriteSet[] BuildEditorFrameSets(string root)
        {
            var result = new List<ActionSpriteSet>();
            if (!AssetDatabase.IsValidFolder(root)) return result.ToArray();

            foreach (string actionDir in Directory.GetDirectories(root))
            {
                string action = Path.GetFileName(actionDir).ToLowerInvariant();
                var directions = new List<DirectionalSpriteFrames>();

                foreach (string directionDir in Directory.GetDirectories(actionDir))
                {
                    string directionName = Path.GetFileName(directionDir).ToLowerInvariant();
                    if (!TryParseEditorDirection(directionName, out var direction)) continue;

                    var frames = Directory.GetFiles(directionDir, "*.png")
                        .OrderBy(p => p)
                        .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(ToAssetPath(p)))
                        .Where(s => s != null)
                        .ToArray();

                    if (frames.Length > 0)
                        directions.Add(new DirectionalSpriteFrames { direction = direction, frames = frames });
                }

                result.Add(new ActionSpriteSet { action = action, directions = directions.ToArray() });
            }

            return result.ToArray();
        }

        private static bool TryParseEditorDirection(string name, out Direction4 direction)
        {
            direction = Direction4.Down;
            if (name.Contains("down")) { direction = Direction4.Down; return true; }
            if (name.Contains("left")) { direction = Direction4.Left; return true; }
            if (name.Contains("right")) { direction = Direction4.Right; return true; }
            if (name.Contains("up")) { direction = Direction4.Up; return true; }
            return false;
        }

        private static string PickEditorDefaultAction(ActionSpriteSet[] sets, params string[] preferred)
        {
            foreach (string action in preferred)
            {
                var match = sets.FirstOrDefault(s => s != null && string.Equals(s.action, action, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.action;
            }

            return sets.Length > 0 && sets[0] != null ? sets[0].action : "idle";
        }

        private static string InferCharacterId(GameObject go)
        {
            if (go == null) return "";
            string name = go.name;
            if (name.Contains("Sumito") || name.Contains("澄人")) return "sumito_kaibara";
            if (name.Contains("七濑璃")) return "ruri_nanase";
            if (name.Contains("回声璃")) return "echo_ruri";
            if (name.Contains("七濑航")) return "wataru_nanase";
            if (name.Contains("久我")) return "renji_kuga";
            if (name.Contains("白石")) return "nagi_shiraishi";
            if (name.Contains("御堂")) return "masago_mido";
            return "";
        }

        private static string ToAssetPath(string absoluteOrRelative)
        {
            string p = absoluteOrRelative.Replace("\\", "/");
            int index = p.IndexOf("Assets/");
            return index >= 0 ? p.Substring(index) : p;
        }
#endif
    }
}
