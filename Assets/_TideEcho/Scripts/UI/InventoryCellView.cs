using System;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// 背包格子的视图：缓存按钮 / 文本 / 图标引用，配合对象池复用，绑定时不再查找子物体。
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class InventoryCellView : MonoBehaviour
    {
        public Button button;
        public Text label;
        public Image icon;

        private Action _onClick;

        private void Awake()
        {
            AutoWire();
            button.onClick.AddListener(HandleClick);
        }

        public void AutoWire()
        {
            if (button == null) button = GetComponent<Button>();
            if (label == null) label = GetComponentInChildren<Text>(true);
            if (icon == null)
            {
                var iconTransform = transform.Find("Icon");
                if (iconTransform != null) icon = iconTransform.GetComponent<Image>();
            }
        }

        public void Bind(string text, Sprite sprite, Action onClick)
        {
            name = "InventoryRow_" + text;
            if (label != null && label.text != text) label.text = text;
            if (icon != null)
            {
                icon.sprite = sprite;
                icon.enabled = sprite != null;
                icon.preserveAspect = true;
            }
            _onClick = onClick;
        }

        public void Unbind()
        {
            _onClick = null;
        }

        private void HandleClick()
        {
            _onClick?.Invoke();
        }
    }
}
