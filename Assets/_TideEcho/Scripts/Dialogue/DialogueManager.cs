using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TideEcho
{
    public class DialogueManager : MonoBehaviour
    {
        public static bool IsDialogueActive { get; private set; }

        /// <summary>最近一次对话结束的帧。同一帧里玩家的按键（E、数字键、鼠标）不应再触发调查或道具。</summary>
        public static int LastClosedFrame { get; private set; } = -1;

        public TextAsset dialogueJson;
        public ReusableDialogueView view;
        public ReusableCinematicDirector cinematicDirector;

        private Dictionary<string, DialogueNode> _nodes = new Dictionary<string, DialogueNode>();
        private DialogueNode _currentNode;
        private int _lineIndex;
        private bool _currentUsesCinematic;
        private Coroutine _lineRoutine;
        private readonly List<DialogueChoice> _visibleChoices = new List<DialogueChoice>();
        private const int MaxBranchDepth = 16;
        private bool _awaitingChoice;
        private int _inputBlockedFrame = -1;
        private int _lastAdvanceFrame = -1;
        private bool _beatPlaying;

        [Header("键盘操作")]
        [Tooltip("翻页：空格 / 回车 / E。选项：数字键 1–9。")]
        public bool enableKeyboardInput = true;

        private void Update()
        {
            if (!enableKeyboardInput || !IsDialogueActive || _currentNode == null) return;

            // 鼠标点过的按钮会被 EventSystem 选中，之后按空格/回车会同时触发按钮 Submit 和这里的 Continue，
            // 造成一次按键翻两页。对话期间不保留 UI 选中状态。
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                EventSystem.current.SetSelectedGameObject(null);
            // 打开对话的那一帧（例如按 E 调查）不处理输入，避免直接跳过第一句。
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

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.E))
            {
                Continue();
            }
        }

        private void Start()
        {
            if (cinematicDirector == null) cinematicDirector = FindObjectOfType<ReusableCinematicDirector>();
            LoadDatabase();
        }

        public void LoadDatabase()
        {
            _nodes.Clear();
            if (dialogueJson == null) return;

            var db = JsonUtility.FromJson<DialogueDatabase>(dialogueJson.text);
            if (db?.nodes == null) return;

            foreach (var node in db.nodes)
            {
                if (node != null && !string.IsNullOrEmpty(node.id))
                    _nodes[node.id] = node;
            }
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

            if (!_nodes.TryGetValue(id, out _currentNode))
            {
                GameEvents.Toast("找不到剧情节点：" + id);
                return;
            }

            bool nextUsesCinematic = _currentNode.useCinematic;
            if (IsDialogueActive && _currentUsesCinematic != nextUsesCinematic)
            {
                if (_currentUsesCinematic && cinematicDirector != null)
                    cinematicDirector.HideDialogue(true);
                else
                    view?.Hide();
            }

            if (InventoryPanelController.IsOpen) InventoryPanelController.Instance?.Close();
            // 上一个节点的演出节拍可能还在等待（例如从外部直接切换节点），先停掉，否则会锁住翻页。
            if (_lineRoutine != null)
            {
                StopCoroutine(_lineRoutine);
                _lineRoutine = null;
            }
            _beatPlaying = false;
            _lineIndex = 0;
            _awaitingChoice = false;
            _inputBlockedFrame = Time.frameCount;
            IsDialogueActive = true;
            _currentUsesCinematic = nextUsesCinematic;
            ApplyNodeRewards(_currentNode);
            StoryLogic.Apply(_currentNode.effects);
            ShowCurrentLine();
        }

        /// <summary>
        /// 从 startNodeId 出发（沿选项、分支）是否有可能发放 itemId。
        /// 调查点用它判断：道具交给对话发放（尊重“暂时离开”之类的选项），还是交互时直接拾取。
        /// </summary>
        public bool CanGrantItem(string startNodeId, string itemId)
        {
            if (string.IsNullOrEmpty(startNodeId) || string.IsNullOrEmpty(itemId)) return false;
            if (_nodes.Count == 0) LoadDatabase();

            var visited = new HashSet<string>();
            var stack = new Stack<string>();
            stack.Push(startNodeId);
            while (stack.Count > 0)
            {
                string id = stack.Pop();
                if (string.IsNullOrEmpty(id) || id == "END" || !visited.Add(id)) continue;
                if (!_nodes.TryGetValue(id, out var node)) continue;

                if (node.grantItemId == itemId || GrantsItem(node.effects, itemId)) return true;
                if (node.cinematicBeats != null)
                    foreach (var beat in node.cinematicBeats)
                        if (beat != null && beat.grantItemId == itemId) return true;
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

        /// <summary>沿着节点的 branches 跳转，直到落在一个没有满足分支的节点。</summary>
        private string ResolveBranches(string id)
        {
            for (int depth = 0; depth < MaxBranchDepth; depth++)
            {
                if (string.IsNullOrEmpty(id) || id == "END") return id;
                if (!_nodes.TryGetValue(id, out var node) || node.branches == null) return id;

                string next = null;
                foreach (var branch in node.branches)
                {
                    if (branch != null && !string.IsNullOrEmpty(branch.nextNode) && StoryLogic.Check(branch.conditions))
                    {
                        next = branch.nextNode;
                        break;
                    }
                }

                if (next == null || next == id) return id;
                id = next;
            }

            Debug.LogWarning("[Tide Echo] 对话分支跳转超过 " + MaxBranchDepth + " 层，可能存在循环：" + id);
            return id;
        }

        public void Continue()
        {
            if (_currentNode == null || _awaitingChoice) return;
            // 演出节拍（移动、特效、等待）还在播时不允许翻页，否则会跳过台词，角色停在半路。
            if (_beatPlaying) return;
            // 同一帧内只翻一页（键盘 + 按钮回调同时到达时）。
            if (Time.frameCount == _lastAdvanceFrame) return;
            _lastAdvanceFrame = Time.frameCount;
            _lineIndex++;
            if (_currentNode.lines != null && _lineIndex < _currentNode.lines.Length)
            {
                ShowCurrentLine();
            }
            else
            {
                ShowChoicesOrEnd();
            }
        }

        public void Choose(int index)
        {
            if (_currentNode == null || !_awaitingChoice || index < 0 || index >= _visibleChoices.Count)
                return;
            if (Time.frameCount == _lastAdvanceFrame) return;
            _lastAdvanceFrame = Time.frameCount;
            _awaitingChoice = false;

            var choice = _visibleChoices[index];
            if (choice.trustDelta != 0 || choice.tideDelta != 0)
                TideEchoGame.Instance?.ApplyChoiceDelta(choice.trustDelta, choice.tideDelta);
            StoryLogic.Apply(choice.effects);

            if (string.IsNullOrEmpty(choice.nextNode) || choice.nextNode == "END")
            {
                EndDialogue();
            }
            else
            {
                StartNode(choice.nextNode);
            }
        }

        private void ShowCurrentLine()
        {
            if (view == null && cinematicDirector == null) return;
            string line = "";
            if (_currentNode.lines != null && _lineIndex >= 0 && _lineIndex < _currentNode.lines.Length)
                line = ExpandTokens(_currentNode.lines[_lineIndex]);

            Sprite portrait = LoadPortrait(_currentNode.characterId, _currentNode.emotion);
            if (_currentUsesCinematic && cinematicDirector != null)
            {
                if (_lineRoutine != null) StopCoroutine(_lineRoutine);
                var beat = GetCinematicBeat(_currentNode, _lineIndex);
                string speaker = string.IsNullOrEmpty(beat?.speaker) ? _currentNode.speaker : beat.speaker;
                string portraitCharacter = string.IsNullOrEmpty(beat?.characterId) ? _currentNode.characterId : beat.characterId;
                string portraitEmotion = string.IsNullOrEmpty(beat?.emotion) ? _currentNode.emotion : beat.emotion;
                portrait = LoadPortrait(portraitCharacter, portraitEmotion);
                _beatPlaying = true;
                _lineRoutine = StartCoroutine(ShowCinematicLineAfterBeat(speaker, line, portrait, beat));
                if (!_beatPlaying) _lineRoutine = null; // 无等待的节拍会同步执行完
            }
            else
            {
                view.ShowLine(_currentNode.speaker, line, portrait, Continue);
            }
        }

        private IEnumerator ShowCinematicLineAfterBeat(string speaker, string line, Sprite portrait, CinematicBeat beat)
        {
            if (beat != null)
            {
                ApplyBeatRewards(beat);
                cinematicDirector.ApplyBeat(beat);
                if (beat.waitSeconds > 0f)
                    yield return new WaitForSeconds(beat.waitSeconds);
            }

            _beatPlaying = false;
            _lineRoutine = null;
            cinematicDirector.ShowLine(speaker, line, portrait, Continue);
        }

        private static CinematicBeat GetCinematicBeat(DialogueNode node, int lineIndex)
        {
            if (node?.cinematicBeats == null) return null;
            if (lineIndex < 0 || lineIndex >= node.cinematicBeats.Length) return null;
            return node.cinematicBeats[lineIndex];
        }

        private static void ApplyBeatRewards(CinematicBeat beat)
        {
            if (beat == null || TideEchoGame.Instance == null) return;

            if (!string.IsNullOrEmpty(beat.grantItemId))
            {
                TideEchoGame.Instance.Inventory?.AddItem(beat.grantItemId);
                InvestigationPoint.ConsumeCollectedPickups(beat.grantItemId);
            }

            if (!string.IsNullOrEmpty(beat.notebookEntry))
            {
                TideEchoGame.Instance.Notebook?.AddEntry(beat.notebookEntry);
            }
        }

        private void ShowChoicesOrEnd()
        {
            if (view == null && cinematicDirector == null) return;
            _visibleChoices.Clear();
            if (_currentNode.choices != null)
            {
                foreach (var choice in _currentNode.choices)
                {
                    if (choice != null && StoryLogic.Check(choice.conditions))
                        _visibleChoices.Add(choice);
                }
            }

            if (_visibleChoices.Count > 0)
            {
                _awaitingChoice = true;
                var choices = new string[_visibleChoices.Count];
                for (int i = 0; i < _visibleChoices.Count; i++)
                {
                    choices[i] = _visibleChoices[i].text ?? "";
                }

                if (_currentUsesCinematic && cinematicDirector != null)
                {
                    cinematicDirector.ShowChoices(choices, Choose);
                }
                else
                {
                    view.ShowChoices(choices, Choose);
                }
            }
            else
            {
                EndDialogue();
            }
        }

/// <summary>台词里的 {time}（当前时间）、{tide}（潮位）、{checkpoint}（本周目最后到达的回溯点）、{loop}（周目）替换成实际值。</summary>
        private static string ExpandTokens(string line)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf('{') < 0) return line;
            var state = TideEchoGame.Instance != null ? TideEchoGame.Instance.State : null;
            if (state == null) return line;
            return line.Replace("{time}", state.currentTimeLabel)
                       .Replace("{tide}", state.tideMark + "/" + StoryKeys.TideMax)
                       .Replace("{checkpoint}", CheckpointCatalog.Get(CheckpointCatalog.LatestReached(state))?.label ?? "")
                       .Replace("{loop}", state.loopIndex.ToString());
        }

        // 立绘缓存：每句台词都会取立绘，避免重复拼路径和 Resources.Load。
        private static readonly Dictionary<string, Sprite> PortraitCache = new Dictionary<string, Sprite>();

        private static Sprite LoadPortrait(string characterId, string emotion)
        {
            if (string.IsNullOrEmpty(characterId)) return null;
            if (string.IsNullOrEmpty(emotion)) emotion = "neutral";
            string key = characterId + "|" + emotion;
            if (PortraitCache.TryGetValue(key, out var cached)) return cached;
            string path = "Portraits/" + characterId + "/" + characterId + "_portrait_" + emotion;
            Sprite sprite = Resources.Load<Sprite>(path);

            if (sprite == null && emotion != "neutral")
            {
                sprite = Resources.Load<Sprite>("Portraits/" + characterId + "/" + characterId + "_portrait_neutral");
            }
            PortraitCache[key] = sprite;
            return sprite;
        }

        private static void ApplyNodeRewards(DialogueNode node)
        {
            if (node == null || TideEchoGame.Instance == null) return;

            if (!string.IsNullOrEmpty(node.grantItemId))
            {
                TideEchoGame.Instance.Inventory?.AddItem(node.grantItemId);
                InvestigationPoint.ConsumeCollectedPickups(node.grantItemId);
            }

            if (!string.IsNullOrEmpty(node.notebookEntry))
            {
                TideEchoGame.Instance.Notebook?.AddEntry(node.notebookEntry);
            }
        }

        /// <summary>调试 / 跳过演出用：立即关闭当前对话（不执行剩余选项）。</summary>
        public void ForceEnd()
        {
            if (IsDialogueActive) EndDialogue();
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

            if (_currentUsesCinematic && cinematicDirector != null)
            {
                cinematicDirector.HideDialogue(true);
            }
            else
            {
                view?.Hide();
            }

            _currentUsesCinematic = false;
        }
    }
}
