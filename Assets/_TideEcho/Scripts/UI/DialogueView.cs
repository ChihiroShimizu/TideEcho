using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace TideEcho
{
    public class DialogueView : MonoBehaviour
    {
        public GameObject root;
        public Text speakerText;
        public Text bodyText;
        public Image portraitImage;
        public Button continueButton;
        public GameObject choiceContainer;
        public Transform choiceRoot;
        public Button choiceButtonPrefab;

        private DialogueManager _manager;
        private readonly List<Button> _choiceButtons = new List<Button>();

        public void ShowLine(string speaker, string body, DialogueManager manager, string characterId = null, string emotion = null)
        {
            _manager = manager;
            if (root != null) root.SetActive(true);
            if (speakerText != null) speakerText.text = speaker;
            if (bodyText != null) bodyText.text = body;
            SetPortrait(characterId, emotion);
            ClearChoices();
            if (choiceContainer != null) choiceContainer.SetActive(false);

            if (continueButton != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.onClick.RemoveAllListeners();
                continueButton.onClick.AddListener(() => _manager.Continue());
            }
        }

        public void ShowChoices(DialogueNode node, DialogueManager manager)
        {
            _manager = manager;
            if (root != null) root.SetActive(true);
            if (continueButton != null) continueButton.gameObject.SetActive(false);
            ClearChoices();
            if (choiceContainer != null) choiceContainer.SetActive(true);

            if (node.choices == null || choiceButtonPrefab == null || choiceRoot == null) return;

            for (int i = 0; i < node.choices.Length; i++)
            {
                int index = i;
                var button = Instantiate(choiceButtonPrefab, choiceRoot);
                button.gameObject.SetActive(true);
                var text = button.GetComponentInChildren<Text>();
                if (text != null) text.text = node.choices[i].text;
                button.onClick.AddListener(() => _manager.Choose(index));
                _choiceButtons.Add(button);
            }
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
            if (choiceContainer != null) choiceContainer.SetActive(false);
            ClearChoices();
        }

        private void SetPortrait(string characterId, string emotion)
        {
            if (portraitImage == null) return;

            if (string.IsNullOrEmpty(characterId))
            {
                portraitImage.gameObject.SetActive(false);
                return;
            }

            if (string.IsNullOrEmpty(emotion)) emotion = "neutral";
            string path = "Portraits/" + characterId + "/" + characterId + "_portrait_" + emotion;
            Sprite sprite = Resources.Load<Sprite>(path);

            if (sprite == null && emotion != "neutral")
            {
                sprite = Resources.Load<Sprite>("Portraits/" + characterId + "/" + characterId + "_portrait_neutral");
            }

            portraitImage.sprite = sprite;
            portraitImage.gameObject.SetActive(sprite != null);
        }

        private void ClearChoices()
        {
            foreach (var b in _choiceButtons)
            {
                if (b != null) Destroy(b.gameObject);
            }
            _choiceButtons.Clear();
        }
    }
}
