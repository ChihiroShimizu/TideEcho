using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TideEcho;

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

    // 选项按钮对象池：每次出现选项只复用已有按钮。
    private ComponentPool<Button> _choicePool;
    private readonly Dictionary<Button, Text> _choiceLabels = new Dictionary<Button, Text>();

    private ComponentPool<Button> ChoicePool
    {
        get
        {
            if (_choicePool == null && choiceButtonPrefab != null && choiceRoot != null)
            {
                choiceButtonPrefab.gameObject.SetActive(false);
                _choicePool = new ComponentPool<Button>(choiceButtonPrefab, choiceRoot);
            }
            return _choicePool;
        }
    }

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

        var pool = ChoicePool;
        if (choices == null || pool == null) return;

        for (int i = 0; i < choices.Count; i++)
        {
            int index = i;
            var button = pool.Get();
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
        portraitImage.gameObject.SetActive(portrait != null);
    }

    public void ClearChoices()
    {
        _choicePool?.ReleaseAll(button => button.onClick.RemoveAllListeners());
    }

    private void BringToFront()
    {
        if (root != null) root.transform.SetAsLastSibling();
    }
}
