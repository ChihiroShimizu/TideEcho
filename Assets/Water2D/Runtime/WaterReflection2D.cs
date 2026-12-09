using UnityEngine;

namespace Water2D
{
    /// <summary>
    /// 给一个 Sprite（角色、灯柱、船）加水中倒影：以脚底为镜面上下翻转，
    /// 只在当前水面遮罩里显示，离脚越远越淡，随波摆动。
    /// 站在岸上时倒影不会出现，走到水边或栈桥边才看得到。
    /// </summary>
    [DisallowMultipleComponent]
    public class WaterReflection2D : MonoBehaviour
    {
        [Tooltip("要倒影的 Sprite。留空则取子物体里的第一个 SpriteRenderer。")]
        public SpriteRenderer source;
        [Range(0f, 1f)] public float strength = 0.42f;
        public Color waterTint = new Color(0.35f, 0.55f, 0.7f, 0.35f);
        [Tooltip("倒影淡出所需的距离（世界单位）。")] public float fadeLength = 1.4f;
        [Tooltip("镜面相对脚底的偏移（世界单位，向下为负）。")] public float mirrorOffset = 0f;
        [Tooltip("倒影排序 = 源排序 + 这个值。默认在源后面。")] public int orderOffset = -1;

        private SpriteRenderer _reflection;
        private MaterialPropertyBlock _block;
        private static Material _sharedMaterial;
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int FeetYId = Shader.PropertyToID("_FeetY");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int FadeId = Shader.PropertyToID("_FadeLength");

        private static Material SharedMaterial
        {
            get
            {
                if (_sharedMaterial == null)
                {
                    var shader = Shader.Find("Water2D/Reflection");
                    if (shader != null) _sharedMaterial = new Material(shader) { name = "Water2D_Reflection", hideFlags = HideFlags.DontSave };
                }
                return _sharedMaterial;
            }
        }

        private void OnEnable()
        {
            if (source == null)
            {
                foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr != null && sr.gameObject.name != "Water2D_Reflection") { source = sr; break; }
                }
            }
            if (_reflection == null)
            {
                var go = new GameObject("Water2D_Reflection") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                _reflection = go.AddComponent<SpriteRenderer>();
                _reflection.sharedMaterial = SharedMaterial;
            }
            _reflection.enabled = true;
            _block ??= new MaterialPropertyBlock();
        }

        private void OnDisable()
        {
            if (_reflection != null) _reflection.enabled = false;
        }

        private void OnDestroy()
        {
            if (_reflection != null) Destroy(_reflection.gameObject);
        }

        private void LateUpdate()
        {
            if (source == null || _reflection == null) return;

            bool show = source.enabled && source.gameObject.activeInHierarchy && source.sprite != null && WaterSurface2D.Active != null;
            _reflection.enabled = show;
            if (!show) return;

            _reflection.sprite = source.sprite;
            _reflection.flipX = source.flipX;
            _reflection.flipY = !source.flipY;
            _reflection.color = source.color;
            _reflection.sortingLayerID = source.sortingLayerID;
            _reflection.sortingOrder = source.sortingOrder + orderOffset;

            // 以脚底（源 Sprite 的最低点）为镜面：倒影的轴心 = 2 × 镜面 − 源轴心
            Vector3 p = source.transform.position;
            float feet = source.bounds.min.y + mirrorOffset;
            var t = _reflection.transform;
            t.position = new Vector3(p.x, 2f * feet - p.y, p.z);
            t.rotation = source.transform.rotation;
            Vector3 s = source.transform.lossyScale;
            Vector3 parent = transform.lossyScale;
            t.localScale = new Vector3(s.x / Mathf.Max(1e-4f, parent.x), s.y / Mathf.Max(1e-4f, parent.y), 1f);

            // SpriteRenderer 用属性块时要自己带上贴图，否则会画成方块。
            _reflection.GetPropertyBlock(_block);
            _block.SetTexture(MainTexId, source.sprite.texture);
            _block.SetFloat(FeetYId, feet);
            _block.SetFloat(StrengthId, strength);
            _block.SetColor(TintId, waterTint);
            _block.SetFloat(FadeId, fadeLength);
            _reflection.SetPropertyBlock(_block);
        }
    }
}
