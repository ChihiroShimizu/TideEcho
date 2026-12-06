using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// HUD 只读数据、只订阅事件：任何系统都不直接调用 HUD。
    /// 一帧内收到多次事件只重绘一次（LateUpdate）。
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public Text loopText;
        public Text tideText;
        public Text trustText;
        public Text anchorText;
        public Text locationText;
        public Text toolText;
        public Text notebookText;
        public Text toastText;
        [Tooltip("当前目标。由 ObjectiveSystem 提供文本。")]
        public Text objectiveText;

        [Min(0.5f)] public float toastSeconds = 2.2f;

        private bool _dirty = true;
        private Coroutine _toastRoutine;
        private WaitForSeconds _toastWait;
        private float _toastWaitSeconds = -1f;

        private void OnEnable()
        {
            GameEvents.StateChanged += MarkDirty;
            GameEvents.InventoryChanged += MarkDirty;
            GameEvents.NotebookChanged += MarkDirty;
            GameEvents.EquipmentChanged += MarkDirty;
            GameEvents.ObjectiveChanged += MarkDirty;
            GameEvents.ToastRequested += ShowToast;
            _dirty = true;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= MarkDirty;
            GameEvents.InventoryChanged -= MarkDirty;
            GameEvents.NotebookChanged -= MarkDirty;
            GameEvents.EquipmentChanged -= MarkDirty;
            GameEvents.ObjectiveChanged -= MarkDirty;
            GameEvents.ToastRequested -= ShowToast;
        }

        private void MarkDirty() => _dirty = true;

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            var game = TideEchoGame.Instance;
            if (game != null) Refresh(game.State, game.Inventory, game.Notebook);
        }

        public void Refresh(GameState state, InventorySystem inventory, RewindNotebook notebook)
        {
            if (state == null) return;
            SetText(loopText, "第 " + state.loopIndex + " 周目 | 封存 " + state.sealProgress + "/" + StoryKeys.SealMax
                + " | 回溯点 " + (CheckpointCatalog.Get(CheckpointCatalog.LatestReached(state))?.label ?? ""));
            SetText(tideText, "潮位: " + state.tideMark + "/" + StoryKeys.TideMax);
            SetText(trustText, "璃信任: " + state.ruriTrust);
            SetText(anchorText, "锚定: " + state.AnchorCount + "/" + StoryKeys.AnchorTotal);
            SetText(locationText, state.currentTimeLabel + " | " + state.currentLocationLabel);
            if (notebook != null) SetText(notebookText, "回溯笔记: " + notebook.GetLatest());

            var playerTool = PlayerToolController.Instance;
            if (playerTool != null)
                SetText(toolText, "装备: " + PlayerToolController.GetToolDisplayName(playerTool.equippedTool));

            if (objectiveText != null)
            {
                var objectives = TideEchoGame.Instance != null ? TideEchoGame.Instance.Objectives : null;
                string objective = objectives != null ? objectives.CurrentText : "";
                SetText(objectiveText, string.IsNullOrEmpty(objective) ? "" : "目标：" + objective);
            }
        }

        // 文本没变就不赋值：给 Text 赋值会让所在 Canvas 重建网格。
        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        public void ShowToast(string message)
        {
            if (toastText == null || !isActiveAndEnabled) return;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            if (_toastWait == null || !Mathf.Approximately(_toastWaitSeconds, toastSeconds))
            {
                _toastWaitSeconds = toastSeconds;
                _toastWait = new WaitForSeconds(toastSeconds);
            }

            toastText.text = message;
            toastText.gameObject.SetActive(true);
            yield return _toastWait;
            toastText.gameObject.SetActive(false);
            _toastRoutine = null;
        }
    }
}
