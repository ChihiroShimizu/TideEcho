using System.Collections.Generic;
using UnityEngine;

namespace TideEcho
{
    /// <summary>
    /// 世界空间一次性特效的对象池（相机闪光、撬棍火花、贝壳共鸣……）。
    /// 模板与常用贴图都在场景里配置好（由“Tide Echo/Setup/Apply Structure Upgrade”生成），运行时只复用。
    /// </summary>
    public class VfxPool : MonoBehaviour
    {
        public struct Request
        {
            public Sprite sprite;
            public Vector3 position;
            public Transform follow;
            public float rotation;
            public float spinDegreesPerSecond;
            public float scaleFrom;
            public float scaleTo;
            public float duration;
            public Color color;
            public int sortingOrder;
        }

        public static VfxPool Instance { get; private set; }

        public OneShotSprite template;
        [Header("常用贴图")]
        public Sprite flashBurst;
        public Sprite timeRift;
        public Sprite rewindClock;

        private ComponentPool<OneShotSprite> _pool;
        private readonly List<OneShotSprite> _toRelease = new List<OneShotSprite>();

        private void Awake()
        {
            Instance = this;
            if (template != null)
            {
                template.gameObject.SetActive(false);
                _pool = new ComponentPool<OneShotSprite>(template, transform);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Play(Request request)
        {
            if (_pool == null || request.sprite == null) return;
            var fx = _pool.Get();
            fx.Play(this, request);
        }

        public void Release(OneShotSprite fx)
        {
            // ComponentPool 只支持整体回收；单个回收时直接隐藏，等本帧结束统一归还。
            if (fx == null) return;
            fx.gameObject.SetActive(false);
            _toRelease.Add(fx);
        }

        private void LateUpdate()
        {
            if (_toRelease.Count == 0 || _pool == null) return;
            _pool.Release(_toRelease);
            _toRelease.Clear();
        }

        // 常用特效的快捷方法 ------------------------------------------------

        public static void CameraFlash(Vector3 position)
        {
            Instance?.Play(new Request
            {
                sprite = Instance.flashBurst, position = position, rotation = Random.Range(0f, 360f),
                scaleFrom = 0.25f, scaleTo = 1.3f, duration = 0.32f, color = Color.white, sortingOrder = 60
            });
        }

        public static void ImpactSpark(Vector3 position)
        {
            Instance?.Play(new Request
            {
                sprite = Instance.flashBurst, position = position, rotation = Random.Range(0f, 360f),
                scaleFrom = 0.12f, scaleTo = 0.55f, duration = 0.2f, color = new Color(1f, 0.78f, 0.45f, 1f), sortingOrder = 60
            });
        }

        public static void RelicPulse(Transform follow)
        {
            if (follow == null) return;
            Instance?.Play(new Request
            {
                sprite = Instance.timeRift, position = follow.position, follow = follow, spinDegreesPerSecond = -180f,
                scaleFrom = 0.2f, scaleTo = 0.9f, duration = 0.8f, color = new Color(0.7f, 0.9f, 1f, 0.9f), sortingOrder = 59
            });
        }
    }
}
