using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// 等待 / 快进时间：按 T 打开，W/S（↑/↓）每次调 30 分钟，按住 Shift 调 1 小时，
    /// E / 回车确认，Esc / T 取消。只能往后，不会倒流；对话、回溯、潜入、限时危机中不能用。
    /// </summary>
    public class WaitPanel : MonoBehaviour
    {
        public const KeyCode Key = KeyCode.T;
        public int stepMinutes = 30;

        private GameObject _root;
        private Text _title;
        private Text _value;
        private Text _hint;
        private int _target;    // 绝对分钟（day * 1440 + minute）
        private bool _open;
        private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<TideEchoGame>() == null || FindObjectOfType<WaitPanel>() != null) return;
            new GameObject("WaitPanel").AddComponent<WaitPanel>();
        }

        private static bool Blocked(out string why)
        {
            why = null;
            var game = TideEchoGame.Instance;
            if (game == null) { why = ""; return true; }
            if (DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding) { why = ""; return true; }
            if (TideGateTimer.Running) { why = "现在没时间等了。"; return true; }
            if (StealthDirector.Instance != null && StealthDirector.Instance.IsActive) { why = "现在不能停下来。"; return true; }
            return false;
        }

        private void Update()
        {
            if (_busy) return;
            if (!_open)
            {
                if (Input.GetKeyDown(Key) && !StoryUi.ModalOpen)
                {
                    if (Blocked(out var why)) { if (!string.IsNullOrEmpty(why)) GameEvents.Toast(why); return; }
                    Open();
                }
                return;
            }

            if (Blocked(out _)) { Close(); return; }
            int now = Now();
            int step = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 60 : stepMinutes;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) _target += step;
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) _target -= step;
            _target = Mathf.Clamp(_target, now + 10, now + 24 * 60);
            Refresh(now);

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(Key)) { Close(); return; }
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                StartCoroutine(DoWait());
        }

        private static int Now()
        {
            var loop = TideEchoGame.Instance.State.loop;
            return loop.day * 1440 + loop.minuteOfDay;
        }

        private void Open()
        {
            Build();
            int now = Now();
            // 默认到下一个整点或半点之后 30 分钟
            _target = (now / 30 + 2) * 30;
            _open = true;
            _root.SetActive(true);
            StoryUi.ModalOpen = true;
            Refresh(now);
        }

        private void Close()
        {
            _open = false;
            if (_root != null) _root.SetActive(false);
            StoryUi.ModalOpen = false;
        }

        private void Refresh(int now)
        {
            int d = _target - now;
            _value.text = Clock(_target);
            _hint.text = "过 " + (d / 60 > 0 ? d / 60 + " 小时 " : "") + (d % 60 > 0 ? d % 60 + " 分钟" : "") +
                         "\nW / S 调整（Shift 一次一小时）   E 确认   Esc 取消";
        }

        private static string Clock(int abs)
        {
            int day = abs / 1440, m = abs % 1440;
            return "8月" + day + "日 " + (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        }

        private IEnumerator DoWait()
        {
            _busy = true;
            _root.SetActive(false);
            var fade = MakeFade();
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime) { fade.color = new Color(0f, 0f, 0f, t / 0.35f); yield return null; }
            fade.color = Color.black;

            var game = TideEchoGame.Instance;
            int total = _target - Now();
            if (game != null && game.TimeLoop != null && total > 0) game.TimeLoop.AdvanceMinutes(total);
            yield return new WaitForSecondsRealtime(0.25f);

            for (float t = 0f; t < 0.45f; t += Time.unscaledDeltaTime) { fade.color = new Color(0f, 0f, 0f, 1f - t / 0.45f); yield return null; }
            Destroy(fade.transform.parent.gameObject);
            _busy = false;
            Close();
        }

        private Image MakeFade()
        {
            var canvasGo = new GameObject("WaitFade", typeof(Canvas));
            var c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 32000;
            var r = StoryUi.Rect("Black", canvasGo.transform);
            StoryUi.Stretch(r);
            var img = r.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            return img;
        }

        private void Build()
        {
            if (_root != null) return;
            var canvasGo = new GameObject("WaitPanelCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 2000;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var panel = StoryUi.Image("Panel", canvasGo.transform, null, Vector2.zero, new Vector2(620f, 260f));
            panel.color = new Color(0.04f, 0.06f, 0.09f, 0.9f);
            _root = canvasGo;
            _title = StoryUi.Text("Title", panel.transform, "等到……", 30, new Vector2(0f, 82f), new Vector2(560f, 44f));
            _value = StoryUi.Text("Value", panel.transform, "", 52, new Vector2(0f, 14f), new Vector2(560f, 70f));
            _hint = StoryUi.Text("Hint", panel.transform, "", 22, new Vector2(0f, -78f), new Vector2(580f, 80f));
            _root.SetActive(false);
        }
    }
}
