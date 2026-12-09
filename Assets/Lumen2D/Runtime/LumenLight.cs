using UnityEngine;

namespace Lumen2D
{
    public enum LumenLightShape { Point, Cone }

    public enum LumenLightMode
    {
        Always,      // 一直亮（室内灯、手电）
        NightOnly,   // 天暗下来才亮（路灯、灯笼）
        SkyDriven    // 亮度跟着天空走（窗户、洞口透进来的天光）
    }

    /// <summary>
    /// 光源。画面上：往光照贴图里叠一张径向 / 扇形渐变；玩法上：Evaluate 给出某一点被照得多亮，
    /// 两边用同一条衰减曲线，看得见的地方就是判定照得到的地方。
    /// </summary>
    [ExecuteAlways]
    public class LumenLight : MonoBehaviour
    {
        public LumenLightShape shape = LumenLightShape.Point;
        public LumenLightMode mode = LumenLightMode.Always;

        [Tooltip("半径（世界单位）。")] public float radius = 2f;
        [Range(0f, 0.95f), Tooltip("中心不衰减的比例。")] public float inner = 0.15f;
        public Color color = new Color(1f, 0.85f, 0.6f, 1f);
        [Tooltip("强度，可以大于 1（灯下过曝）。")] public float intensity = 1f;

        [Header("扇形")]
        [Range(5f, 180f)] public float coneAngle = 56f;
        [Tooltip("朝向（度，0 = 右，90 = 上）。")] public float direction = 90f;

        [Header("闪烁")]
        [Range(0f, 1f)] public float flicker;
        public float flickerSpeed = 6f;

        [Header("夜灯")]
        [Tooltip("天空亮度低于这个值时开始亮（NightOnly）。")]
        [Range(0f, 1f)] public float turnOnBelow = 0.55f;

        [Tooltip("手动开关（例如手电）。")] public bool on = true;

        private Transform _visual;
        private SpriteRenderer _renderer;
        private MaterialPropertyBlock _block;
        private float _seed;
        private float _currentFactor;
        private float _builtCone = -1f;
        private LumenLightShape _builtShape;

        /// <summary>这一帧的有效强度系数（模式、开关、闪烁都算进去）。</summary>
        public float CurrentFactor => _currentFactor;

        private void OnEnable()
        {
            _seed = Random.value * 100f;
            LumenManager.Register(this);
        }

        private void OnDisable()
        {
            LumenManager.Unregister(this);
            if (_renderer != null) _renderer.enabled = false;
        }

        /// <summary>由 LumenManager 每帧调用。skyLevel = 天空亮度 0–1。</summary>
        internal void Tick(float skyLevel, Color skyColor, int layer, Material material)
        {
            float f = on ? 1f : 0f;
            switch (mode)
            {
                case LumenLightMode.NightOnly:
                    f *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(turnOnBelow - 0.15f, turnOnBelow, skyLevel));
                    break;
                case LumenLightMode.SkyDriven:
                    f *= skyLevel;
                    break;
            }
            if (flicker > 0f && Application.isPlaying)
                f *= 1f + flicker * (Mathf.PerlinNoise(_seed, Time.time * flickerSpeed) - 0.5f) * 2f;
            _currentFactor = Mathf.Max(0f, f);

            EnsureVisual(layer, material);
            bool visible = _currentFactor > 0.001f && radius > 0f;
            _renderer.enabled = visible;
            if (!visible) return;

            Color c = (mode == LumenLightMode.SkyDriven ? skyColor * color : color);
            _renderer.GetPropertyBlock(_block);
            // 自定义属性块会盖掉 SpriteRenderer 自己设置的贴图，这里手动补上
            if (_renderer.sprite != null) _block.SetTexture("_MainTex", _renderer.sprite.texture);
            _block.SetColor("_LightColor", new Color(c.r, c.g, c.b, 1f));
            _block.SetFloat("_Intensity", intensity * _currentFactor);
            _renderer.SetPropertyBlock(_block);

            var s = transform.lossyScale;
            float sx = Mathf.Abs(s.x) > 0.0001f ? Mathf.Abs(s.x) : 1f, sy = Mathf.Abs(s.y) > 0.0001f ? Mathf.Abs(s.y) : 1f;
            _visual.localScale = new Vector3(radius * 2f / sx, radius * 2f / sy, 1f);
            _visual.rotation = shape == LumenLightShape.Cone ? Quaternion.Euler(0f, 0f, direction) : Quaternion.identity;
        }

        /// <summary>这盏灯在 worldPos 处贡献的光（线性 RGB）。</summary>
        public Color Evaluate(Vector2 worldPos, Color skyColor)
        {
            if (!isActiveAndEnabled || _currentFactor <= 0.001f || radius <= 0f) return Color.clear;
            Vector2 to = worldPos - (Vector2)transform.position;
            float d = to.magnitude / radius;
            if (d >= 1f) return Color.clear;
            float a = LumenShapes.Radial(d, inner);
            if (shape == LumenLightShape.Cone)
            {
                if (to.sqrMagnitude < 0.0001f) a *= 1f;
                else
                {
                    float ang = Mathf.Abs(Mathf.DeltaAngle(direction, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg));
                    a *= LumenShapes.ConeEdge(ang, coneAngle * 0.5f);
                }
            }
            Color c = (mode == LumenLightMode.SkyDriven ? skyColor * color : color);
            return c * (a * intensity * _currentFactor);
        }

        private void EnsureVisual(int layer, Material material)
        {
            if (_visual == null)
            {
                var existing = transform.Find("LumenLightSprite");
                var go = existing != null ? existing.gameObject : new GameObject("LumenLightSprite");
                go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
                go.transform.SetParent(transform, false);
                _visual = go.transform;
                _renderer = go.GetComponent<SpriteRenderer>();
                if (_renderer == null) _renderer = go.AddComponent<SpriteRenderer>();
                _block = new MaterialPropertyBlock();
            }
            // 运行中重新编译脚本后，私有字段里的 Transform 会被保留，属性块不会，所以单独补上。
            if (_block == null) _block = new MaterialPropertyBlock();
            if (_renderer == null) _renderer = _visual.GetComponent<SpriteRenderer>();
            if (_visual.gameObject.layer != layer) _visual.gameObject.layer = layer;
            if (material != null && _renderer.sharedMaterial != material) _renderer.sharedMaterial = material;
            if (_builtShape != shape || (shape == LumenLightShape.Cone && !Mathf.Approximately(_builtCone, coneAngle)) || _renderer.sprite == null)
            {
                _renderer.sprite = shape == LumenLightShape.Cone ? LumenShapes.ConeSprite(coneAngle, inner) : LumenShapes.RadialSprite(inner);
                _builtShape = shape;
                _builtCone = coneAngle;
            }
        }

        private void OnDestroy()
        {
            if (_visual != null)
            {
                if (Application.isPlaying) Destroy(_visual.gameObject);
                else DestroyImmediate(_visual.gameObject);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(color.r, color.g, color.b, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
