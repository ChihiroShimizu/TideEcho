using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// S01-05 礁洞潮位门的倒计时：潮水每隔一段时间涨一次，时间到还没打开阀门 → 进入 timeoutNode。
    /// 对话效果 "tideTimer"：value = 秒数（0 = 停止），key = 超时节点。对话进行时不计时。
    /// </summary>
    public class TideGateTimer : MonoBehaviour
    {
        public static TideGateTimer Instance { get; private set; }

        private float _total;
        private float _left;
        private string _timeoutNode;
        private Image _water;
        private Text _label;

        public static bool Running => Instance != null;

        public static void Begin(float seconds, string timeoutNode)
        {
            Stop();
            var canvas = StoryUi.RootCanvas();
            if (canvas == null) return;
            var root = StoryUi.Rect("TideGateTimer", canvas.transform);
            root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
            root.pivot = new Vector2(1f, 0.5f);
            root.anchoredPosition = new Vector2(-40f, 40f);
            root.sizeDelta = new Vector2(118f, 604f);
            var t = root.gameObject.AddComponent<TideGateTimer>();
            t.Build(seconds, timeoutNode);
        }

        public static void Stop()
        {
            if (Instance != null) Destroy(Instance.gameObject);
            Instance = null;
        }

        private void Build(float seconds, string node)
        {
            Instance = this;
            _total = _left = Mathf.Max(1f, seconds);
            _timeoutNode = node;
            var frame = StoryUi.Image("Frame", transform, Resources.Load<Sprite>("UI/tide_gate_timer"), Vector2.zero, new Vector2(118f, 604f));
            frame.color = Color.white;
            _water = StoryUi.Image("Water", transform, Resources.Load<Sprite>("UI/tide_gate_timer_water"), Vector2.zero, new Vector2(118f, 604f));
            _water.color = new Color(1f, 1f, 1f, 0.9f);
            _water.type = Image.Type.Filled;
            _water.fillMethod = Image.FillMethod.Vertical;
            _water.fillOrigin = (int)Image.OriginVertical.Bottom;
            _water.preserveAspect = false;
            _label = StoryUi.Text("Label", transform, "", 24, new Vector2(0f, -340f), new Vector2(220f, 60f));
            GameEvents.LoopStarted += OnLoop;
            Refresh();
        }

        private void OnDestroy()
        {
            GameEvents.LoopStarted -= OnLoop;
            if (Instance == this) Instance = null;
        }

        private void OnLoop(int _) => Stop();

        private void Update()
        {
            if (DialogueManager.IsDialogueActive || TimeLoopManager.IsRewinding || AreaManager.IsTransitioning || StoryUi.ModalOpen) return;
            _left -= Time.deltaTime;
            Refresh();
            if (_left > 0f) return;
            string node = _timeoutNode;
            Stop();
            if (!string.IsNullOrEmpty(node)) TideEchoGame.Instance?.Dialogue?.StartNode(node);
        }

        private void Refresh()
        {
            float k = 1f - Mathf.Clamp01(_left / _total);
            if (_water != null) _water.fillAmount = Mathf.Lerp(0.12f, 1f, k);
            int s = Mathf.CeilToInt(Mathf.Max(0f, _left));
            if (_label != null) _label.text = "涨潮 " + (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
