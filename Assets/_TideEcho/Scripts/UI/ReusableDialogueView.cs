using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ReusableDialogueView : MonoBehaviour
{
    public GameObject root;
    public Text speakerText;
    public Text bodyText;
    public Image portraitImage;
    public Button continueButton;
    public GameObject choiceContainer;
    public Transform choiceRoot;
    public Button choiceButtonPrefab;

    private readonly List<Button> _choiceButtons = new List<Button>();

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

        if (choices == null || choiceButtonPrefab == null || choiceRoot == null) return;

        for (int i = 0; i < choices.Count; i++)
        {
            int index = i;
            var button = Instantiate(choiceButtonPrefab, choiceRoot);
            button.gameObject.SetActive(true);
            var text = button.GetComponentInChildren<Text>();
            if (text != null) text.text = choices[i] ?? "";
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onChoose?.Invoke(index));
            _choiceButtons.Add(button);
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
        portraitImage.gameObject.SetActive(portrait != null);
    }

    public void ClearChoices()
    {
        foreach (var button in _choiceButtons)
        {
            if (button != null) Destroy(button.gameObject);
        }

        _choiceButtons.Clear();
    }

    private void BringToFront()
    {
        if (root != null) root.transform.SetAsLastSibling();
    }
}
