using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
#endif

namespace TideEcho
{
    public class InvestigationPoint : MonoBehaviour, IInteractable
    {
        public string displayName = "调查点";
        public string dialogueNodeId = "S00_01_DOCK_ARRIVAL";
        public string evidenceId = "";
        [TextArea] public string notebookEntry;
        public Sprite iconSprite;
        public GameObject visualRoot;
        public GameObject hintVfx;
        public bool hideHintAfterInteract = true;
        public bool showIcon = true;
        public float iconScale = 0.22f;
        public Vector3 hintLocalOffset = new Vector3(0f, 0.42f, 0f);

        public string DisplayName => displayName;
        private bool _consumed;

        public static void ConsumeCollectedPickups(string evidenceId)
        {
            if (string.IsNullOrEmpty(evidenceId)) return;

            foreach (var point in FindObjectsOfType<InvestigationPoint>())
            {
                if (point != null && point.evidenceId == evidenceId)
                {
                    point.ConsumePickupVisuals();
                }
            }
        }

        /// <summary>回溯时调用：本周目被拾取的调查点重新出现（仍持有的道具除外，例如锚定的锚点物）。</summary>
        public static void ResetAllForNewLoop()
        {
            var inventory = TideEchoGame.Instance != null ? TideEchoGame.Instance.Inventory : null;
            foreach (var point in FindObjectsOfType<InvestigationPoint>(true))
            {
                if (point == null) continue;
                bool stillOwned = !string.IsNullOrEmpty(point.evidenceId) && inventory != null && inventory.HasItem(point.evidenceId);
                if (stillOwned) point.ConsumePickupVisuals();
                else point.RestorePickupVisuals();
            }
        }

        private void RestorePickupVisuals()
        {
            _consumed = false;
            if (visualRoot != null) visualRoot.SetActive(true);
            if (hintVfx != null) hintVfx.SetActive(true);

            foreach (var collider2d in GetComponents<Collider2D>())
            {
                collider2d.enabled = true;
            }
        }

        private void Awake()
        {
            EnsureVisuals();
            if (!string.IsNullOrEmpty(evidenceId) && TideEchoGame.Instance?.Inventory?.HasItem(evidenceId) == true)
            {
                ConsumePickupVisuals();
            }
        }

        public void Interact(PlayerController2D player)
        {
            if (_consumed) return;

            if (hideHintAfterInteract)
            {
                if (visualRoot != null) visualRoot.SetActive(false);
                else if (hintVfx != null) hintVfx.SetActive(false);
            }

            var game = TideEchoGame.Instance;
            bool hasEvidence = !string.IsNullOrEmpty(evidenceId);
            bool hasDialogue = !string.IsNullOrEmpty(dialogueNodeId);

            // 对话里会发放这个道具时，交给对话发放（玩家可能选择“暂时离开”）；否则交互即拾取。
            bool dialogueGrants = hasEvidence && hasDialogue && game?.Dialogue != null
                && game.Dialogue.CanGrantItem(dialogueNodeId, evidenceId);

            bool pickedUp = false;
            if (hasEvidence && !dialogueGrants)
            {
                pickedUp = game?.Inventory?.AddItem(evidenceId) == true;
            }

            // 有道具的调查点由道具本身记录（背包“线索/道具”页），笔记只留剧情性的记录，避免重复。
            if (!hasEvidence && !string.IsNullOrEmpty(notebookEntry))
            {
                game?.Notebook?.AddEntry(notebookEntry);
            }

            if (!string.IsNullOrEmpty(dialogueNodeId))
            {
                TideEchoGame.Instance?.Dialogue?.StartNode(dialogueNodeId);
            }
            else
            {
                TideEchoGame.Instance?.HUD?.ShowToast("调查：" + displayName);
            }

            if (hasEvidence && (pickedUp || game?.Inventory?.HasItem(evidenceId) == true))
            {
                ConsumeCollectedPickups(evidenceId);
            }
            else if (dialogueGrants && hideHintAfterInteract)
            {
                // 还没拿到道具（例如选择了离开），恢复提示，之后可以再来。
                if (visualRoot != null) visualRoot.SetActive(true);
                else if (hintVfx != null) hintVfx.SetActive(true);
            }
        }

        private void ConsumePickupVisuals()
        {
            _consumed = true;
            if (visualRoot != null) visualRoot.SetActive(false);
            if (hintVfx != null) hintVfx.SetActive(false);

            foreach (var collider2d in GetComponents<Collider2D>())
            {
                collider2d.enabled = false;
            }
        }

        private void EnsureVisuals()
        {
            if (visualRoot != null) return;

            if (hintVfx != null && hintVfx.transform.parent == transform)
            {
                hintVfx.SetActive(false);
            }

            visualRoot = new GameObject("InteractionVisual");
            visualRoot.transform.SetParent(transform, false);
            visualRoot.transform.localPosition = Vector3.zero;

            if (showIcon)
            {
                iconSprite = CreateWorldPickupSprite(evidenceId, displayName);

                var icon = new GameObject("ItemIcon");
                icon.transform.SetParent(visualRoot.transform, false);
                icon.transform.localPosition = Vector3.zero;
                icon.transform.localScale = Vector3.one * iconScale;

                var iconRenderer = icon.AddComponent<SpriteRenderer>();
                iconRenderer.sprite = iconSprite;
                iconRenderer.sortingOrder = 22;
                iconRenderer.color = Color.white;
            }

            var hint = new GameObject("InteractionAuraVfx");
            hint.transform.SetParent(visualRoot.transform, false);
            hint.transform.localPosition = Vector3.zero;
            hint.transform.localScale = Vector3.one * 0.42f;

            var renderer = hint.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 21;
            renderer.color = new Color(0.55f, 0.94f, 1f, 0.28f);

            var vfx = hint.AddComponent<InteractionHintVfx>();
            vfx.useLegacyFrames = false;
            vfx.bobAmplitude = 0.018f;
            vfx.pulseAlphaMin = 0.16f;
            vfx.pulseAlphaMax = 0.36f;
            vfx.sortingOrderBase = 21;

            hintVfx = hint;
        }

        private float GetHintHeight()
        {
            var circle = GetComponent<CircleCollider2D>();
            if (circle != null) return Mathf.Max(0.55f, circle.radius + 0.25f);

            var capsule = GetComponent<CapsuleCollider2D>();
            if (capsule != null) return Mathf.Max(0.55f, capsule.size.y * 0.5f + 0.25f);

            return 0.55f;
        }

        private static Sprite[] LoadDefaultHintFrames()
        {
#if UNITY_EDITOR
            var frames = LoadEditorSprites("Assets/_TideEcho/Art/VFX/light_fx");
            return frames.Length > 0 ? frames : LoadEditorSprites("Assets/_TideEcho/Art/VFX/magic_water_fx_a");
#else
            return new Sprite[0];
#endif
        }

#if UNITY_EDITOR
        private static Sprite LoadEditorIcon(string evidenceId, string displayName)
        {
            string path = ResolveEditorIconPath(evidenceId, displayName);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static string ResolveEditorIconPath(string evidenceId, string displayName)
        {
            if (evidenceId == "anchor_shell" || displayName.Contains("贝壳"))
                return "Assets/_TideEcho/Art/Props/game_item_icon_set/game_item_icon_set_09_square.png";
            if (evidenceId == "old_camera" || displayName.Contains("相机"))
                return "Assets/_TideEcho/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_06_square.png";
            if (evidenceId == "wataru_photo" || displayName.Contains("照片"))
                return "Assets/_TideEcho/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_17_square.png";
            if (evidenceId == "photo_negative" || displayName.Contains("底片"))
                return "Assets/_TideEcho/Art/Props/game_item_icon_set/game_item_icon_set_10_square.png";
            if (evidenceId == "darkroom_note" || displayName.Contains("便条"))
                return "Assets/_TideEcho/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_18_square.png";
            if (displayName.Contains("回溯"))
                return "Assets/_TideEcho/Art/Props/framed_rpg_item_icons/framed_rpg_item_icons_12_square.png";

            return "";
        }

        private static Sprite[] LoadEditorSprites(string folder)
        {
            var sprites = new List<Sprite>();
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("_square")) continue;

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null) sprites.Add(sprite);
            }

            sprites.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
            return sprites.ToArray();
        }
#endif

        private static Sprite CreateFallbackHintSprite()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var clear = new Color(0f, 0f, 0f, 0f);
            var edge = new Color(0.45f, 0.95f, 1f, 0.85f);
            var center = new Color(0.85f, 1f, 1f, 0.35f);
            Vector2 mid = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), mid);
                    bool ring = distance > 9.5f && distance < 12.5f;
                    bool glow = distance <= 5.5f;
                    texture.SetPixel(x, y, ring ? edge : glow ? center : clear);
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        }

        private static Sprite CreateFallbackIconSprite()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var clear = new Color(0f, 0f, 0f, 0f);
            var fill = new Color(0.08f, 0.20f, 0.22f, 0.96f);
            var edge = new Color(0.70f, 0.90f, 0.86f, 1f);
            Vector2 mid = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(x - mid.x) + Mathf.Abs(y - mid.y);
                    bool inside = d < 18f;
                    bool border = d >= 15f && d < 18f;
                    texture.SetPixel(x, y, border ? edge : inside ? fill : clear);
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 48f);
        }

        // 同类道具图标只生成一次。
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> PickupSpriteCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        private static Sprite CreateWorldPickupSprite(string evidenceId, string displayName)
        {
            string cacheKey = (evidenceId ?? "") + "|" + (displayName ?? "");
            if (PickupSpriteCache.TryGetValue(cacheKey, out var cached) && cached != null) return cached;
            var built = BuildWorldPickupSprite(evidenceId, displayName);
            PickupSpriteCache[cacheKey] = built;
            return built;
        }

        private static Sprite BuildWorldPickupSprite(string evidenceId, string displayName)
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;

            Clear(texture, size);
            string key = (evidenceId + " " + displayName).ToLowerInvariant();

            if (key.Contains("shell") || displayName.Contains("贝壳"))
                DrawShell(texture);
            else if (key.Contains("camera") || displayName.Contains("相机"))
                DrawCamera(texture);
            else if (key.Contains("photo") || displayName.Contains("照片"))
                DrawPhoto(texture);
            else if (key.Contains("negative") || displayName.Contains("底片"))
                DrawNegative(texture);
            else if (key.Contains("note") || displayName.Contains("便条") || displayName.Contains("时刻表") || displayName.Contains("告示"))
                DrawPaper(texture);
            else
                DrawClueShard(texture);

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.45f), 96f);
        }

        private static void Clear(Texture2D texture, int size)
        {
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, clear);
            }
        }

        private static void DrawShell(Texture2D texture)
        {
            var outline = new Color(0.36f, 0.24f, 0.22f, 1f);
            var shadow = new Color(0.63f, 0.42f, 0.36f, 1f);
            var fill = new Color(0.95f, 0.76f, 0.58f, 1f);
            var light = new Color(1f, 0.91f, 0.72f, 1f);

            for (int y = 11; y <= 34; y++)
            {
                for (int x = 9; x <= 39; x++)
                {
                    float dx = (x - 24f) / 16f;
                    float dy = (y - 16f) / 18f;
                    bool fan = dx * dx + dy * dy < 1f && y >= 14;
                    bool baseCut = y < 17 && Mathf.Abs(x - 24f) > 8f;
                    if (!fan || baseCut) continue;

                    bool edge = dx * dx + dy * dy > 0.82f || y <= 16;
                    texture.SetPixel(x, y, edge ? outline : y < 22 ? shadow : fill);
                }
            }

            for (int i = -3; i <= 3; i++)
            {
                DrawLine(texture, 24, 16, 24 + i * 4, 33, outline);
                DrawLine(texture, 24, 17, 24 + i * 3, 30, light);
            }

            FillRect(texture, 17, 12, 31, 17, outline);
            FillRect(texture, 19, 14, 29, 17, shadow);
        }

        private static void DrawCamera(Texture2D texture)
        {
            var outline = new Color(0.12f, 0.15f, 0.17f, 1f);
            var body = new Color(0.20f, 0.27f, 0.32f, 1f);
            var top = new Color(0.42f, 0.49f, 0.52f, 1f);
            var lens = new Color(0.10f, 0.18f, 0.22f, 1f);
            var glass = new Color(0.52f, 0.88f, 0.95f, 1f);

            FillRect(texture, 10, 17, 38, 33, outline);
            FillRect(texture, 12, 19, 36, 31, body);
            FillRect(texture, 15, 14, 27, 19, outline);
            FillRect(texture, 17, 15, 25, 19, top);
            FillCircle(texture, 24, 25, 8, outline);
            FillCircle(texture, 24, 25, 6, lens);
            FillCircle(texture, 22, 27, 2, glass);
            FillRect(texture, 31, 20, 35, 23, glass);
        }

        private static void DrawPhoto(Texture2D texture)
        {
            var outline = new Color(0.25f, 0.22f, 0.20f, 1f);
            var paper = new Color(0.94f, 0.88f, 0.73f, 1f);
            var sea = new Color(0.39f, 0.61f, 0.70f, 1f);
            var sky = new Color(0.72f, 0.84f, 0.84f, 1f);
            var mark = new Color(0.28f, 0.34f, 0.36f, 1f);

            FillRotatedRect(texture, 24f, 24f, 24f, 18f, -10f, outline);
            FillRotatedRect(texture, 24f, 24f, 21f, 15f, -10f, paper);
            FillRotatedRect(texture, 24f, 26f, 16f, 5f, -10f, sky);
            FillRotatedRect(texture, 24f, 21f, 16f, 5f, -10f, sea);
            FillCircle(texture, 29, 28, 2, mark);
        }

        private static void DrawNegative(Texture2D texture)
        {
            var outline = new Color(0.08f, 0.10f, 0.12f, 1f);
            var film = new Color(0.18f, 0.21f, 0.24f, 0.96f);
            var frame = new Color(0.57f, 0.84f, 0.86f, 0.82f);

            FillRotatedRect(texture, 24f, 24f, 30f, 13f, 8f, outline);
            FillRotatedRect(texture, 24f, 24f, 27f, 10f, 8f, film);
            for (int i = -1; i <= 1; i++)
                FillRotatedRect(texture, 24f + i * 8f, 24f, 5f, 7f, 8f, frame);
        }

        private static void DrawPaper(Texture2D texture)
        {
            var outline = new Color(0.34f, 0.28f, 0.22f, 1f);
            var paper = new Color(0.92f, 0.84f, 0.66f, 1f);
            var line = new Color(0.45f, 0.50f, 0.48f, 1f);
            var seal = new Color(0.72f, 0.23f, 0.18f, 1f);

            FillRotatedRect(texture, 24f, 24f, 20f, 27f, 6f, outline);
            FillRotatedRect(texture, 24f, 24f, 17f, 24f, 6f, paper);
            DrawLine(texture, 18, 28, 29, 29, line);
            DrawLine(texture, 18, 24, 30, 25, line);
            DrawLine(texture, 19, 20, 27, 21, line);
            FillCircle(texture, 29, 17, 3, seal);
        }

        private static void DrawClueShard(Texture2D texture)
        {
            var outline = new Color(0.18f, 0.25f, 0.27f, 1f);
            var fill = new Color(0.60f, 0.85f, 0.88f, 0.9f);
            var light = new Color(0.92f, 1f, 0.94f, 0.95f);

            FillCircle(texture, 24, 24, 10, outline);
            FillCircle(texture, 24, 24, 8, fill);
            FillCircle(texture, 21, 27, 3, light);
        }

        private static void FillRect(Texture2D texture, int xMin, int yMin, int xMax, int yMax, Color color)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                    SetPixelSafe(texture, x, y, color);
            }
        }

        private static void FillCircle(Texture2D texture, int cx, int cy, int radius, Color color)
        {
            int r2 = radius * radius;
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = x - cx;
                    int dy = y - cy;
                    if (dx * dx + dy * dy <= r2) SetPixelSafe(texture, x, y, color);
                }
            }
        }

        private static void FillRotatedRect(Texture2D texture, float cx, float cy, float width, float height, float degrees, Color color)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            float halfW = width * 0.5f;
            float halfH = height * 0.5f;

            for (int y = 0; y < 48; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    float px = x - cx;
                    float py = y - cy;
                    float localX = px * cos + py * sin;
                    float localY = -px * sin + py * cos;
                    if (Mathf.Abs(localX) <= halfW && Mathf.Abs(localY) <= halfH)
                        SetPixelSafe(texture, x, y, color);
                }
            }
        }

        private static void DrawLine(Texture2D texture, int x0, int y0, int x1, int y1, Color color)
        {
            int dx = Mathf.Abs(x1 - x0);
            int dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            while (true)
            {
                SetPixelSafe(texture, x0, y0, color);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy)
                {
                    err += dy;
                    x0 += sx;
                }
                if (e2 <= dx)
                {
                    err += dx;
                    y0 += sy;
                }
            }
        }

        private static void SetPixelSafe(Texture2D texture, int x, int y, Color color)
        {
            if (x < 0 || x >= texture.width || y < 0 || y >= texture.height) return;
            texture.SetPixel(x, y, color);
        }
    }
}
