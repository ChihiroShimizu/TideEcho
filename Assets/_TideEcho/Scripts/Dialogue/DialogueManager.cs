using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace TideEcho
{
    public class DialogueManager : MonoBehaviour
    {
        public static bool IsDialogueActive { get; private set; }

        public TextAsset dialogueJson;
        public ReusableDialogueView view;
        public ReusableCinematicDirector cinematicDirector;

        private Dictionary<string, DialogueNode> _nodes = new Dictionary<string, DialogueNode>();
        private DialogueNode _currentNode;
        private int _lineIndex;
        private bool _currentUsesCinematic;
        private Coroutine _lineRoutine;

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

            if (!_nodes.TryGetValue(id, out _currentNode))
            {
                TideEchoGame.Instance?.HUD?.ShowToast("找不到剧情节点：" + id);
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

            _lineIndex = 0;
            IsDialogueActive = true;
            _currentUsesCinematic = nextUsesCinematic;
            ApplyNodeRewards(_currentNode);
            ShowCurrentLine();
        }

        public void Continue()
        {
            if (_currentNode == null) return;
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
            if (_currentNode == null || _currentNode.choices == null || index < 0 || index >= _currentNode.choices.Length)
                return;

            var choice = _currentNode.choices[index];
            TideEchoGame.Instance?.ApplyChoiceDelta(choice.trustDelta, choice.tideDelta);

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
                line = _currentNode.lines[_lineIndex];

            Sprite portrait = LoadPortrait(_currentNode.characterId, _currentNode.emotion);
            if (_currentUsesCinematic && cinematicDirector != null)
            {
                if (_lineRoutine != null) StopCoroutine(_lineRoutine);
                var beat = GetCinematicBeat(_currentNode, _lineIndex);
                string speaker = string.IsNullOrEmpty(beat?.speaker) ? _currentNode.speaker : beat.speaker;
                string portraitCharacter = string.IsNullOrEmpty(beat?.characterId) ? _currentNode.characterId : beat.characterId;
                string portraitEmotion = string.IsNullOrEmpty(beat?.emotion) ? _currentNode.emotion : beat.emotion;
                portrait = LoadPortrait(portraitCharacter, portraitEmotion);
                _lineRoutine = StartCoroutine(ShowCinematicLineAfterBeat(speaker, line, portrait, beat));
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

            cinematicDirector.ShowLine(speaker, line, portrait, Continue);
            _lineRoutine = null;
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
            if (_currentNode.choices != null && _currentNode.choices.Length > 0)
            {
                var choices = new string[_currentNode.choices.Length];
                for (int i = 0; i < _currentNode.choices.Length; i++)
                {
                    choices[i] = _currentNode.choices[i] != null ? _currentNode.choices[i].text : "";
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

        private static Sprite LoadPortrait(string characterId, string emotion)
        {
            if (string.IsNullOrEmpty(characterId)) return null;

            if (string.IsNullOrEmpty(emotion)) emotion = "neutral";
            string path = "Portraits/" + characterId + "/" + characterId + "_portrait_" + emotion;
            Sprite sprite = Resources.Load<Sprite>(path);

            if (sprite == null && emotion != "neutral")
            {
                sprite = Resources.Load<Sprite>("Portraits/" + characterId + "/" + characterId + "_portrait_neutral");
            }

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

        private void EndDialogue()
        {
            if (_lineRoutine != null)
            {
                StopCoroutine(_lineRoutine);
                _lineRoutine = null;
            }

            _currentNode = null;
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
