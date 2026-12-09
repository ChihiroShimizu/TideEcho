using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DialogueStage
{
    /// <summary>
    /// uGUI 对话框：说话人、正文、立绘、继续按钮、选项列表。
    /// 选项按钮从 choiceButtonPrefab 复制，用过的会隐藏回收，下次复用。
    /// </summary>
    public class ReusableDialogueView : MonoBehaviour, IDialogueView
    {
        public GameObject root;
        public Text speakerText;
        public Text bodyText;
        public Image portraitImage;
        [UnityEngine.Tooltip("可选：肖像外框。旁白等没有肖像的台词会把整个外框一起隐藏，而不是留一个空框。")]
        public GameObject portraitRoot;
        public Button continueButton;
        public GameObject choiceContainer;
        public Transform choiceRoot;
        public Button choiceButtonPrefab;

        private readonly List<Button> _activeChoices = new List<Button>();
        private readonly Stack<Button> _freeChoices = new Stack<Button>();
        private readonly Dictionary<Button, Text> _choiceLabels = new Dictionary<Button, Text>();

        public void ShowLine(string speaker, string body, Sprite portrait, Action onContinue)
        {
            if (root != null) root.SetActive(true);
            BringToFront();
            if (speakerText != null) speakerText.text = speaker ?? "";
            if (bodyText != null) bodyText.text = body ?? "";

            SetPortrait(portrait);
            ClearChoices();
            if (choiceContainer != null) choiceContainer.SetActive(false);

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.onClick.RemoveAllListeners();
                if (onContinue != null) continueButton.onClick.AddListener(() => onContinue());
            }
        }

        public void ShowChoices(IReadOnlyList<string> choices, Action<int> onChoose)
        {
            if (root != null) root.SetActive(true);
            BringToFront();
            if (continueButton != null) continueButton.gameObject.SetActive(false);
            ClearChoices();
            if (choiceContainer != null) choiceContainer.SetActive(true);
            if (choices == null) return;

            for (int i = 0; i < choices.Count; i++)
            {
                int index = i;
                var button = GetChoiceButton();
                if (button == null) return;
                if (!_choiceLabels.TryGetValue(button, out var text))
                {
                    text = button.GetComponentInChildren<Text>(true);
                    _choiceLabels[button] = text;
                }
                if (text != null) text.text = choices[i] ?? "";
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => onChoose?.Invoke(index));
            }
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
            if (choiceContainer != null) choiceContainer.SetActive(false);
            ClearChoices();
        }

        public void SetPortrait(Sprite portrait)
        {
            if (portraitImage == null) return;
            portraitImage.sprite = portrait;
            portraitImage.preserveAspect = true;
            portraitImage.gameObject.SetActive(portrait != null);
            if (portraitRoot != null) portraitRoot.SetActive(portrait != null);
        }

        public void ClearChoices()
        {
            foreach (var button in _activeChoices)
            {
                if (button == null) continue;
                button.onClick.RemoveAllListeners();
                button.gameObject.SetActive(false);
                _freeChoices.Push(button);
            }
            _activeChoices.Clear();
        }

        private Button GetChoiceButton()
        {
            if (choiceButtonPrefab == null || choiceRoot == null) return null;
            choiceButtonPrefab.gameObject.SetActive(false);

            Button button = null;
            while (_freeChoices.Count > 0 && button == null) button = _freeChoices.Pop();
            if (button == null) button = Instantiate(choiceButtonPrefab, choiceRoot);

            button.gameObject.SetActive(true);
            button.transform.SetAsLastSibling();
            _activeChoices.Add(button);
            return button;
        }

        private void BringToFront()
        {
            if (root != null) root.transform.SetAsLastSibling();
        }
    }
}
