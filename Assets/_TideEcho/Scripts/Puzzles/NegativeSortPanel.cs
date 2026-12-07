using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TideEcho
{
    /// <summary>
    /// S01-02 暗房谜题：把四张底片按拍摄时间排好（画面里钟塔的时间：16:20 → 16:47 → 17:14 → 17:41）。
    /// 点底片放进下一个空位，点空位上的底片放回去；四格都放满后“对照看片台”。排对了接 successNode。
    /// 对话效果 "negatives"（key = 成功后的节点）在对话结束后打开。
    /// </summary>
    public class NegativeSortPanel : MonoBehaviour
    {
        private static readonly string[] Files =
        {
            "Puzzle/cg_12_negative_01_pier", "Puzzle/cg_12_negative_02_rocks",
            "Puzzle/cg_12_negative_03_warehouse", "Puzzle/cg_12_negative_04_lighthouse_path"
        };

        public static NegativeSortPanel Instance { get; private set; }

        private string _successNode;
        private readonly int[] _slots = { -1, -1, -1, -1 };
        private readonly List<Image> _slotImages = new List<Image>();
        private readonly List<Button> _trayButtons = new List<Button>();
        private Sprite[] _sprites;
        private Text _hint;
        private int[] _trayOrder;

        public static void OpenAfterDialogue(string successNode)
        {
            var host = TideEchoGame.Instance;
            if (host == null) return;
            host.StartCoroutine(OpenWhenFree(successNode));
        }

        private static IEnumerator OpenWhenFree(string successNode)
        {
            while (DialogueManager.IsDialogueActive || AreaManager.IsTransitioning) yield return null;
            Open(successNode);
        }

        public static void Open(string successNode)
        {
            if (Instance != null) return;
            var canvas = StoryUi.RootCanvas();
            if (canvas == null) return;
            var root = StoryUi.Rect("NegativeSortPanel", canvas.transform);
            StoryUi.Stretch(root);
            var sub = root.gameObject.AddComponent<Canvas>();
            sub.overrideSorting = true;
            sub.sortingOrder = 170;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var panel = root.gameObject.AddComponent<NegativeSortPanel>();
            panel.Build(successNode);
        }

        private void Build(string successNode)
        {
            Instance = this;
            StoryUi.ModalOpen = true;
            _successNode = successNode;
            _sprites = new Sprite[Files.Length];
            for (int i = 0; i < Files.Length; i++) _sprites[i] = Resources.Load<Sprite>(Files[i]);

            // 背景是暗房看片台的 CG，四个底片位画在上面
            var bg = StoryUi.Image("LightTable", transform, Resources.Load<Sprite>("Puzzle/cg_12_darkroom_negatives"), Vector2.zero, Vector2.zero);
            StoryUi.Stretch(bg.rectTransform);
            bg.preserveAspect = false;
            bg.color = Color.white;

            StoryUi.Text("Title", transform, "看片台：把四张底片按拍摄的先后排好", 34, new Vector2(0f, 495f), new Vector2(1400f, 60f));
            _hint = StoryUi.Text("Hint", transform,  "点下面的底片（或按 1–4）放进看片台；点看片台上的底片（或按退格）拿回来。回车 = 对照，Esc = 先不排。", 24, new Vector2(0f, -205f), new Vector2(1500f, 50f));

            float[] slotX = { -605f, -203f, 195f, 610f };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var slot = StoryUi.Image("Slot" + i, transform, null, new Vector2(slotX[i], 115f), new Vector2(380f, 360f));
                slot.color = new Color(1f, 1f, 1f, 0.001f);
                var pic = StoryUi.Image("Pic", slot.transform, null, Vector2.zero, new Vector2(350f, 233f));
                pic.color = Color.white;
                pic.enabled = false;
                var btn = slot.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => TakeBack(idx));
                var no = StoryUi.Text("No", slot.transform, (i + 1).ToString(), 30, new Vector2(0f, -150f), new Vector2(60f, 40f));
                no.color = new Color(0.35f, 0.15f, 0.1f, 0.9f);
                _slotImages.Add(pic);
            }

            _trayOrder = new[] { 2, 0, 3, 1 };
            for (int i = 0; i < 4; i++)
            {
                int neg = _trayOrder[i];
                var img = StoryUi.Image("Neg" + neg, transform, _sprites[neg], new Vector2(-480f + i * 320f, -300f), new Vector2(300f, 200f));
                img.color = Color.white;
                var btn = img.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => Place(neg));
                _trayButtons.Add(btn);
                StoryUi.Text("Key", img.transform, "[" + (i + 1) + "]", 24, new Vector2(0f, -120f), new Vector2(80f, 36f));
            }

            StoryUi.Button("Check", transform, "对照看片台", new Vector2(160f, -460f), new Vector2(260f, 64f), Check);
            StoryUi.Button("Close", transform, "先不排", new Vector2(-160f, -460f), new Vector2(200f, 64f), () => Close(false));
        }

        private void Update()
        {
            for (int i = 0; i < 4; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    int neg = _trayOrder[i];
                    if (System.Array.IndexOf(_slots, neg) < 0) Place(neg);
                }
            if (Input.GetKeyDown(KeyCode.Backspace))
                for (int i = 3; i >= 0; i--)
                    if (_slots[i] != -1) { TakeBack(i); break; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Check();
            if (Input.GetKeyDown(KeyCode.Escape)) Close(false);
        }

        private void Place(int neg)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_slots[i] != -1) continue;
                _slots[i] = neg;
                Refresh();
                return;
            }
        }

        private void TakeBack(int slot)
        {
            if (_slots[slot] == -1) return;
            _slots[slot] = -1;
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < 4; i++)
            {
                var pic = _slotImages[i];
                pic.enabled = _slots[i] >= 0;
                pic.sprite = _slots[i] >= 0 ? _sprites[_slots[i]] : null;
                pic.preserveAspect = true;
            }
            for (int i = 0; i < _trayButtons.Count; i++)
            {
                int neg = _trayOrder[i];
                bool used = System.Array.IndexOf(_slots, neg) >= 0;
                _trayButtons[i].gameObject.SetActive(!used);
            }
        }

        private void Check()
        {
            if (System.Array.IndexOf(_slots, -1) >= 0)
            {
                _hint.text = "还有空着的位置。";
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                if (_slots[i] == i) continue;
                _hint.text = "顺序不对……每张底片右上角都拍到了一只钟，看看上面的时间。";
                for (int k = 0; k < 4; k++) _slots[k] = -1;
                Refresh();
                return;
            }
            Close(true);
        }

        private void Close(bool solved)
        {
            StoryUi.ModalOpen = false;
            Instance = null;
            Destroy(gameObject);
            if (solved && !string.IsNullOrEmpty(_successNode)) TideEchoGame.Instance?.Dialogue?.StartNode(_successNode);
        }

        private void OnDestroy()
        {
            if (Instance == this) { Instance = null; StoryUi.ModalOpen = false; }
        }
    }
}
