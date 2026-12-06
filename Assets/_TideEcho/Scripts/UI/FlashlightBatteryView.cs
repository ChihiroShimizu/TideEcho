using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>HUD 上的手电电量：持有手电时显示；电量用一块从右往左盖住电池格子的暗色遮罩表示。</summary>
    public class FlashlightBatteryView : MonoBehaviour
    {
        public GameObject root;
        public RectTransform emptyMask;
        [Tooltip("电池格子区域占整张图宽度的比例（左、右）。")]
        public Vector2 cellsSpan = new Vector2(0.07f, 0.86f);
        public Image frame;

        private ToolUseSystem _tools;
        private float _shown = -1f;
        private bool _visible;

        private void LateUpdate()
        {
            var game = TideEchoGame.Instance;
            bool has = game != null && game.Inventory != null && game.Inventory.HasItem("flashlight")
                       && (CgView.Instance == null || !CgView.Instance.IsShowing);
            if (has != _visible)
            {
                _visible = has;
                if (root != null) root.SetActive(has);
            }
            if (!has) return;

            if (_tools == null && PlayerController2D.Instance != null) _tools = PlayerController2D.Instance.GetComponent<ToolUseSystem>();
            if (_tools == null) return;

            float b = Mathf.Round(_tools.Battery * 50f) / 50f;
            if (Mathf.Approximately(b, _shown)) return;
            _shown = b;
            if (emptyMask != null)
            {
                float left = Mathf.Lerp(cellsSpan.x, cellsSpan.y, b);
                emptyMask.anchorMin = new Vector2(left, 0.12f);
                emptyMask.anchorMax = new Vector2(cellsSpan.y, 0.88f);
                emptyMask.offsetMin = emptyMask.offsetMax = Vector2.zero;
            }
            if (frame != null) frame.color = b < 0.2f ? new Color(1f, 0.6f, 0.6f, 1f) : Color.white;
        }
    }
}
