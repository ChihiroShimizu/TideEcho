using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
#endif

namespace CharacterAnim2D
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

    /// <summary>
    /// 四方向逐帧角色动画：按「动作 + 方向」播放一组 Sprite。
    ///
    /// 用法：
    /// - SetAction("walk", Direction4.Left)：切换到循环动作（同一动作同一方向重复调用不会重置帧）。
    /// - PlayActionOnce("wave", dir, 0.6f)：播一段一次性动作，时间到后回到最后一次 SetAction 的动作。
    /// - 缺帧时按顺序退回：同动作的 down 方向 → 默认动作 → 任意一组帧。
    ///
    /// 帧可以在 Inspector 里配（actionSets），也可以在编辑器里从文件夹自动读取：
    ///   framesFolder/动作名/方向名/*.png，例如 Assets/Art/Hero/walk/left/hero_walk_left_01.png。
    /// framesFolder 留空时，会调用 EditorFramesFolderResolver（由使用它的项目设置）来推断。
    /// </summary>
    public class CompositeCharacterAnimator : MonoBehaviour
    {
        [Header("Renderers")]
        public SpriteRenderer mainRenderer;
        [Tooltip("旧版分层渲染用。只用 mainRenderer 时可以留空。")]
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
        [Tooltip("这些动作按来回（ping-pong）方式播放，其余按循环播放。")]
        public string[] pingPongActions = { "idle", "neutral", "float_idle" };

        [Header("Editor Auto Load")]
        [Tooltip("编辑器里 actionSets 为空时，从这个文件夹读取帧：动作名/方向名/*.png。")]
        public string framesFolder;

#if UNITY_EDITOR
        /// <summary>framesFolder 为空时用来推断文件夹的回调（由项目在编辑器启动时设置）。返回空字符串表示不自动读取。</summary>
        public static Func<CompositeCharacterAnimator, string> EditorFramesFolderResolver;
#endif

        public string CurrentAction => _action;
        public Direction4 CurrentDirection => _direction;

        private string _action;
        private string _baseAction;
        private Direction4 _direction = Direction4.Down;
        private float _timer;
        private int _frame;
        private Sprite[] _cachedFrames;
        private bool _framesDirty = true;
        private bool _pingPongForward = true;
        private float _overrideUntil;

        private void Awake()
        {
            EnsureSingleRenderer();
#if UNITY_EDITOR
            EnsureEditorFrames();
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

        /// <summary>切换循环动作。一次性动作播放期间只记下来，播完后再切换。</summary>
        public void SetAction(string action, Direction4 direction)
        {
            _baseAction = string.IsNullOrEmpty(action) ? defaultAction : action;
            if (Time.time < _overrideUntil) return;
            SetActionInternal(_baseAction, direction);
        }

        /// <summary>这个角色有没有某个动作的帧（任一朝向）。</summary>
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

        /// <summary>播放一次性动作 duration 秒，然后回到当前循环动作。</summary>
        public void PlayActionOnce(string action, Direction4 direction, float duration)
        {
            _overrideUntil = Time.time + Mathf.Max(0.01f, duration);
            SetActionInternal(string.IsNullOrEmpty(action) ? defaultAction : action, direction);
        }

        /// <summary>只换朝向，保持当前动作。</summary>
        public void Face(Direction4 direction)
        {
            SetActionInternal(_action ?? defaultAction, direction);
        }

        // 旧版分层接口，保留兼容。
        public void SetLower(string action, Direction4 direction) => SetAction(action, direction);
        public void SetUpper(string action, Direction4 direction) => SetAction(action, direction);
        public void PlayUpperOnce(string action, Direction4 direction, float duration) => PlayActionOnce(action, direction, duration);

        private void SetActionInternal(string action, Direction4 direction)
        {
            if (_action == action && _direction == direction) return;
            _action = action;
            _direction = direction;
            _framesDirty = true;
            _frame = 0;
            _pingPongForward = true;
            _timer = 0f;
            ApplyFrame();
        }

        private void Tick()
        {
            if (_overrideUntil > 0f && Time.time >= _overrideUntil)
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
            float actionFps = IsPingPong(_action) ? idleFps : fps;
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
            if (!IsPingPong(_action)) return (_frame + 1) % frameCount;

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

        private bool IsPingPong(string action)
        {
            if (pingPongActions == null || string.IsNullOrEmpty(action)) return false;
            foreach (var a in pingPongActions)
                if (string.Equals(a, action, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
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
                if (set == null || set.directions == null || !string.Equals(set.action, action, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var d in set.directions)
                    if (d != null && d.direction == direction) return d.frames;
            }
            return null;
        }

        private static Sprite[] ResolveFrames(ActionSpriteSet[] sets, string action, Direction4 direction, string defaultAction)
        {
            var frames = FindFrames(sets, action, direction);
            if (HasUsableFrames(frames)) return frames;

            bool isDefault = string.Equals(action, defaultAction, StringComparison.OrdinalIgnoreCase);
            if (!isDefault)
            {
                frames = FindFrames(sets, defaultAction, direction);
                if (HasUsableFrames(frames)) return frames;
            }

            frames = FindFrames(sets, action, Direction4.Down);
            if (HasUsableFrames(frames)) return frames;

            if (!isDefault)
            {
                frames = FindFrames(sets, defaultAction, Direction4.Down);
                if (HasUsableFrames(frames)) return frames;
            }

            return FindFirstFrames(sets);
        }

        private static bool HasAnyFrames(ActionSpriteSet[] sets) => FindFirstFrames(sets) != null;

        private static bool HasUsableFrames(Sprite[] frames) => frames != null && frames.Length > 0;

        private static Sprite[] FindFirstFrames(ActionSpriteSet[] sets)
        {
            if (sets == null) return null;
            foreach (var set in sets)
            {
                if (set?.directions == null) continue;
                foreach (var direction in set.directions)
                    if (direction != null && HasUsableFrames(direction.frames)) return direction.frames;
            }
            return null;
        }

#if UNITY_EDITOR
        private void EnsureEditorFrames()
        {
            if (HasAnyFrames(actionSets)) return;

            string folder = !string.IsNullOrEmpty(framesFolder) ? framesFolder : EditorFramesFolderResolver?.Invoke(this);
            if (string.IsNullOrEmpty(folder)) return;

            var sets = BuildFrameSetsFromFolder(folder);
            if (!HasAnyFrames(sets)) return;

            actionSets = sets;
            lowerActionSets = sets;
            _framesDirty = true;
            defaultAction = PickDefaultAction(sets, "idle", "float_idle", "neutral");
        }

        /// <summary>从 folder/动作名/方向名/*.png 读取帧（仅编辑器）。编辑器工具也可以调用它把帧写进 actionSets。</summary>
        public static ActionSpriteSet[] BuildFrameSetsFromFolder(string folder)
        {
            var result = new List<ActionSpriteSet>();
            if (!AssetDatabase.IsValidFolder(folder)) return result.ToArray();

            foreach (string actionDir in Directory.GetDirectories(folder))
            {
                string action = Path.GetFileName(actionDir).ToLowerInvariant();
                var directions = new List<DirectionalSpriteFrames>();

                foreach (string directionDir in Directory.GetDirectories(actionDir))
                {
                    if (!Direction4Util.TryParse(Path.GetFileName(directionDir), out var direction)) continue;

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

        private static string PickDefaultAction(ActionSpriteSet[] sets, params string[] preferred)
        {
            foreach (string action in preferred)
            {
                var match = sets.FirstOrDefault(s => s != null && string.Equals(s.action, action, StringComparison.OrdinalIgnoreCase));
                if (match != null) return match.action;
            }
            return sets.Length > 0 && sets[0] != null ? sets[0].action : "idle";
        }

        private static string ToAssetPath(string path)
        {
            string p = path.Replace("\\", "/");
            int index = p.IndexOf("Assets/", StringComparison.Ordinal);
            return index >= 0 ? p.Substring(index) : p;
        }
#endif
    }
}
