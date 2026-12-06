using UnityEngine;

namespace TideEcho
{
    /// <summary>一次性特效精灵：缩放 + 淡出 + 旋转，播完自动回到 VfxPool。</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class OneShotSprite : MonoBehaviour
    {
        public SpriteRenderer spriteRenderer;

        private VfxPool _owner;
        private float _start;
        private float _duration;
        private float _scaleFrom;
        private float _scaleTo;
        private float _spin;
        private Color _color;
        private Transform _follow;
        private Vector3 _followOffset;

        public void Play(VfxPool owner, VfxPool.Request r)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            _owner = owner;
            _start = Time.time;
            _duration = Mathf.Max(0.02f, r.duration);
            _scaleFrom = r.scaleFrom;
            _scaleTo = r.scaleTo;
            _spin = r.spinDegreesPerSecond;
            _color = r.color;
            _follow = r.follow;
            _followOffset = r.position - (r.follow != null ? r.follow.position : Vector3.zero);

            spriteRenderer.sprite = r.sprite;
            spriteRenderer.sortingOrder = r.sortingOrder;
            transform.position = r.position;
            transform.rotation = Quaternion.Euler(0f, 0f, r.rotation);
            Apply(0f);
        }

        private void Update()
        {
            float k = (Time.time - _start) / _duration;
            if (k >= 1f)
            {
                _owner?.Release(this);
                return;
            }
            if (_follow != null) transform.position = _follow.position + _followOffset;
            if (_spin != 0f) transform.Rotate(0f, 0f, _spin * Time.deltaTime);
            Apply(k);
        }

        private void Apply(float k)
        {
            float ease = 1f - (1f - k) * (1f - k);
            transform.localScale = Vector3.one * Mathf.Lerp(_scaleFrom, _scaleTo, ease);
            var c = _color;
            c.a *= 1f - k * k;
            spriteRenderer.color = c;
        }
    }
}
