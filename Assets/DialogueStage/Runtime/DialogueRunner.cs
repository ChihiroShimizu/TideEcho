using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DialogueStage
{
    /// <summary>
    /// 对话流程：读 JSON、按节点显示台词、处理分支和选项、在演出节点里先播节拍再显示台词。
    ///
    /// 游戏逻辑（条件、效果、占位符）全部通过 Hooks 注入；立绘通过 PortraitProvider 获取。
    /// 项目可以直接用这个组件，也可以继承它加自己的功能。
    /// </summary>
    public class DialogueRunner : MonoBehaviour
    {
        public static bool IsDialogueActive { get; private set; }

        /// <summary>最近一次对话结束的帧。同一帧里的按键不应再触发别的交互。</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        public TextAsset dialogueJson;
        public ReusableDialogueView view;
        public ReusableCinematicDirector cinematicDirector;

        [Header("立绘")]
        public ResourcesPortraitProvider portraits = new ResourcesPortraitProvider();

        [Header("键盘操作")]
        [Tooltip("翻页：continueKeys。选项：数字键 1–9。")]
        public bool enableKeyboardInput = true;
        public KeyCode[] continueKeys = { KeyCode.Space, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.E };

        /// <summary>游戏逻辑接口。默认什么都不做。</summary>
        public IDialogueHooks Hooks { get; set; } = DefaultDialogueHooks.Instance;

        /// <summary>立绘来源。默认用 Inspector 里的 portraits（Resources）。</summary>
        public IPortraitProvider PortraitProvider { get; set; }

        /// <summary>非演出节点用的对话框。默认是 view。</summary>
        public IDialogueView View { get; set; }

        public event Action<DialogueNode> NodeStarted;
        public event Action DialogueEnded;

        public DialogueNode CurrentNode => _currentNode;
        /// <summary>当前显示到第几句（工具、自动测试用）。</summary>
        public int CurrentLineIndex => _lineIndex;
        /// <summary>正在等玩家选选项。</summary>
        public bool IsAwaitingChoice => _awaitingChoice;
        /// <summary>演出节拍（走位、等待）还在播，这时不能翻页。</summary>
        public bool IsBeatPlaying => _beatPlaying;
        /// <summary>当前能选的选项（已按条件过滤）。</summary>
        public IReadOnlyList<DialogueChoice> VisibleChoices => _visibleChoices;
        public IReadOnlyDictionary<string, DialogueNode> Nodes => _nodes;

        private readonly Dictionary<string, DialogueNode> _nodes = new Dictionary<string, DialogueNode>();
        private readonly List<DialogueChoice> _visibleChoices = new List<DialogueChoice>();
        private const int MaxBranchDepth = 16;

        private DialogueNode _currentNode;
        private int _lineIndex;
        private bool _currentUsesCinematic;
        private Coroutine _lineRoutine;
        private bool _awaitingChoice;
        private int _inputBlockedFrame = -1;
        private int _lastAdvanceFrame = -1;
        private bool _beatPlaying;

        private IPortraitProvider Portraits => PortraitProvider ?? portraits;
        private IDialogueView DialogueView => View ?? view;

        protected virtual void Start()
        {
            if (cinematicDirector == null) cinematicDirector = FindObjectOfType<ReusableCinematicDirector>();
            if (_nodes.Count == 0) LoadDatabase();
        }

        protected virtual void Update()
        {
            if (!enableKeyboardInput || !IsDialogueActive || _currentNode == null) return;

            // 鼠标点过的按钮会被 EventSystem 选中，之后按空格/回车会同时触发按钮和这里，翻两页。
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                EventSystem.current.SetSelectedGameObject(null);
            // 打开对话的那一帧不处理输入，避免直接跳过第一句。
            if (Time.frameCount <= _inputBlockedFrame) return;

            if (_awaitingChoice)
            {
                for (int i = 0; i < _visibleChoices.Count && i < 9; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    {
                        Choose(i);
                        return;
                    }
                }
                return;
            }

            if (continueKeys == null) return;
            foreach (var key in continueKeys)
            {
                if (Input.GetKeyDown(key))
                {
                    Continue();
                    return;
                }
            }
        }

        /// <summary>从 dialogueJson 读取全部节点。</summary>
        public void LoadDatabase()
        {
            _nodes.Clear();
            if (dialogueJson == null) return;
            AddNodes(JsonUtility.FromJson<DialogueDatabase>(dialogueJson.text));
        }

        /// <summary>追加一批节点（同 id 覆盖），可用于按章节拆分 JSON。</summary>
        public void AddNodes(DialogueDatabase db)
        {
            if (db?.nodes == null) return;
            foreach (var node in db.nodes)
                if (node != null && !string.IsNullOrEmpty(node.id))
                    _nodes[node.id] = node;
        }

        public bool TryGetNode(string id, out DialogueNode node)
        {
            if (_nodes.Count == 0) LoadDatabase();
            return _nodes.TryGetValue(id ?? "", out node);
        }

        public void StartNode(string id)
        {
            if (_nodes.Count == 0) LoadDatabase();

            id = ResolveBranches(id);
            if (string.IsNullOrEmpty(id) || id == "END")
            {
                if (IsDialogueActive) EndDialogue();
                return;
            }

            if (!_nodes.TryGetValue(id, out var next))
            {
                Hooks?.OnMissingNode(id);
                return;
            }

            if (next.useCinematic && cinematicDirector == null)
                cinematicDirector = ReusableCinematicDirector.Instance != null ? ReusableCinematicDirector.Instance : FindObjectOfType<ReusableCinematicDirector>();
            bool nextUsesCinematic = next.useCinematic && cinematicDirector != null;
            if (IsDialogueActive && _currentUsesCinematic != nextUsesCinematic)
            {
                if (_currentUsesCinematic) cinematicDirector.HideDialogue(true);
                else DialogueView?.Hide();
            }

            // 上一个节点的节拍可能还在等待（例如从外部直接切换节点），先停掉，否则会锁住翻页。
            if (_lineRoutine != null)
            {
                StopCoroutine(_lineRoutine);
                _lineRoutine = null;
            }

            _currentNode = next;
            _beatPlaying = false;
            _lineIndex = 0;
            _awaitingChoice = false;
            _inputBlockedFrame = Time.frameCount;
            IsDialogueActive = true;
            _currentUsesCinematic = nextUsesCinematic;

            Hooks?.OnNodeStarted(_currentNode);
            Hooks?.ApplyEffects(_currentNode.effects);
            NodeStarted?.Invoke(_currentNode);
            ShowCurrentLine();
        }

        public void Continue()
        {
            if (_currentNode == null || _awaitingChoice) return;
            // 节拍（移动、等待）还在播时不翻页，否则角色会停在半路。
            if (_beatPlaying) return;
            // 同一帧只翻一页（键盘和按钮回调同时到达时）。
            if (Time.frameCount == _lastAdvanceFrame) return;
            _lastAdvanceFrame = Time.frameCount;

            _lineIndex++;
            if (_currentNode.lines != null && _lineIndex < _currentNode.lines.Length)
                ShowCurrentLine();
            else
                ShowChoicesOrEnd();
        }

        public void Choose(int index)
        {
            if (_currentNode == null || !_awaitingChoice || index < 0 || index >= _visibleChoices.Count) return;
            if (Time.frameCount == _lastAdvanceFrame) return;
            _lastAdvanceFrame = Time.frameCount;
            _awaitingChoice = false;

            var choice = _visibleChoices[index];
            Hooks?.ApplyEffects(choice.effects);

            if (string.IsNullOrEmpty(choice.nextNode) || choice.nextNode == "END") EndDialogue();
            else StartNode(choice.nextNode);
        }

        /// <summary>立即关闭当前对话（不执行剩余内容）。</summary>
        public void ForceEnd()
        {
            if (IsDialogueActive) EndDialogue();
        }

        /// <summary>沿 branches 跳转，直到落在一个没有满足分支的节点。</summary>
        protected string ResolveBranches(string id)
        {
            for (int depth = 0; depth < MaxBranchDepth; depth++)
            {
                if (string.IsNullOrEmpty(id) || id == "END") return id;
                if (!_nodes.TryGetValue(id, out var node) || node.branches == null) return id;

                string next = null;
                foreach (var branch in node.branches)
                {
                    if (branch != null && !string.IsNullOrEmpty(branch.nextNode) && CheckConditions(branch.conditions))
                    {
                        next = branch.nextNode;
                        break;
                    }
                }

                if (next == null || next == id) return id;
                id = next;
            }

            Debug.LogWarning("[DialogueStage] 分支跳转超过 " + MaxBranchDepth + " 层，可能存在循环：" + id);
            return id;
        }

        private bool CheckConditions(DialogueCondition[] conditions)
        {
            if (conditions == null || conditions.Length == 0) return true;
            return Hooks == null || Hooks.CheckConditions(conditions);
        }

        private void ShowCurrentLine()
        {
            if (DialogueView == null && cinematicDirector == null) return;

            string line = "";
            if (_currentNode.lines != null && _lineIndex >= 0 && _lineIndex < _currentNode.lines.Length)
                line = Hooks != null ? Hooks.ExpandText(_currentNode.lines[_lineIndex]) : _currentNode.lines[_lineIndex];

            if (_currentUsesCinematic)
            {
                var beat = GetBeat(_currentNode, _lineIndex);
                string speaker = string.IsNullOrEmpty(beat?.speaker) ? _currentNode.speaker : beat.speaker;
                string characterId = string.IsNullOrEmpty(beat?.characterId) ? _currentNode.characterId : beat.characterId;
                string emotion = string.IsNullOrEmpty(beat?.emotion) ? _currentNode.emotion : beat.emotion;
                Sprite portrait = Portraits?.GetPortrait(characterId, emotion);

                _beatPlaying = true;
                _lineRoutine = StartCoroutine(ShowLineAfterBeat(speaker, line, portrait, beat));
                if (!_beatPlaying) _lineRoutine = null; // 没有等待的节拍会同步执行完
            }
            else
            {
                Sprite portrait = Portraits?.GetPortrait(_currentNode.characterId, _currentNode.emotion);
                DialogueView?.ShowLine(_currentNode.speaker, line, portrait, Continue);
            }
        }

        private IEnumerator ShowLineAfterBeat(string speaker, string line, Sprite portrait, CinematicBeat beat)
        {
            if (beat != null)
            {
                Hooks?.ApplyEffects(beat.effects);
                cinematicDirector.ApplyBeat(beat);
                if (beat.waitSeconds > 0f) yield return new WaitForSeconds(beat.waitSeconds);
            }

            _beatPlaying = false;
            _lineRoutine = null;
            cinematicDirector.ShowLine(speaker, line, portrait, Continue);
        }

        private static CinematicBeat GetBeat(DialogueNode node, int lineIndex)
        {
            if (node?.cinematicBeats == null || lineIndex < 0 || lineIndex >= node.cinematicBeats.Length) return null;
            return node.cinematicBeats[lineIndex];
        }

        private void ShowChoicesOrEnd()
        {
            _visibleChoices.Clear();
            if (_currentNode.choices != null)
            {
                foreach (var choice in _currentNode.choices)
                    if (choice != null && CheckConditions(choice.conditions))
                        _visibleChoices.Add(choice);
            }

            if (_visibleChoices.Count == 0)
            {
                string next = _currentNode.next;
                if (!string.IsNullOrEmpty(next) && next != "END") StartNode(next);
                else EndDialogue();
                return;
            }

            _awaitingChoice = true;
            var labels = new string[_visibleChoices.Count];
            for (int i = 0; i < _visibleChoices.Count; i++)
            {
                string text = _visibleChoices[i].text ?? "";
                labels[i] = Hooks != null ? Hooks.ExpandText(text) : text;
            }

            if (_currentUsesCinematic) cinematicDirector.ShowChoices(labels, Choose);
            else DialogueView?.ShowChoices(labels, Choose);
        }

        private void EndDialogue()
        {
            if (_lineRoutine != null)
            {
                StopCoroutine(_lineRoutine);
                _lineRoutine = null;
            }

            _beatPlaying = false;
            _currentNode = null;
            _visibleChoices.Clear();
            _awaitingChoice = false;
            _inputBlockedFrame = Time.frameCount;
            LastClosedFrame = Time.frameCount;
            IsDialogueActive = false;

            if (_currentUsesCinematic) cinematicDirector.HideDialogue(true);
            else DialogueView?.Hide();

            _currentUsesCinematic = false;
            DialogueEnded?.Invoke();
        }
    }
}

