using UnityEngine;
using UnityEngine.UI;
using System.Collections;

namespace TideEcho
{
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

        public void Refresh(GameState state, InventorySystem inventory, RewindNotebook notebook)
        {
            if (state == null) return;
            if (loopText != null) loopText.text = "第 " + state.loopIndex + " 周目 | 封存 " + state.sealProgress + "/" + StoryKeys.SealMax;
            if (tideText != null) tideText.text = "潮痕: " + state.tideMark + "/" + StoryKeys.TideMax;
            if (trustText != null) trustText.text = "璃信任: " + state.ruriTrust;
            if (anchorText != null) anchorText.text = "锚定: " + state.AnchorCount + "/" + StoryKeys.AnchorTotal;
            if (locationText != null) locationText.text = state.currentTimeLabel + " | " + state.currentLocationLabel;
            if (notebookText != null && notebook != null) notebookText.text = "回溯笔记: " + notebook.GetLatest();

            var playerTool = FindObjectOfType<PlayerToolController>();
            if (toolText != null && playerTool != null)
                toolText.text = "装备: " + PlayerToolController.GetToolDisplayName(playerTool.equippedTool);
        }

        public void ShowToast(string message)
        {
            if (toastText == null) return;
            StopAllCoroutines();
            StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            yield return new WaitForSeconds(2.2f);
            toastText.gameObject.SetActive(false);
        }
    }
}
