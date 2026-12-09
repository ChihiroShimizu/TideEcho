using CharacterAnim2D;
using UnityEngine;
using Water2D;
using Water2D.Lumen2DIntegration;

namespace TideEcho
{
    /// <summary>
    /// 把游戏接到 Water2D：灯光倒影和天色来自 Lumen2D，下雨时水面出涟漪，玩家和 NPC 走到水边有倒影。
    /// 场景里不需要手动放：进游戏场景时自动挂到主相机上（和 TideLighting 一样）。
    /// </summary>
    public class TideWater : MonoBehaviour
    {
        [Tooltip("多久扫一次新出现的角色（秒）。")] public float scanInterval = 1f;

        private float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var cam = Camera.main;
            if (cam == null || cam.GetComponent<TideWater>() != null) return;
            if (FindObjectOfType<TideEchoGame>() == null) return;
            cam.gameObject.AddComponent<TideWater>();
        }

        private void Awake()
        {
            if (GetComponent<LumenWaterBridge>() == null) gameObject.AddComponent<LumenWaterBridge>();
        }

        private void Update()
        {
            Water2DGlobals.SetRain(Weather.Current == WeatherKind.Rain ? 1f : 0f);

            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + scanInterval;
            foreach (var anim in FindObjectsOfType<CompositeCharacterAnimator>())
            {
                if (anim == null || anim.GetComponent<WaterReflection2D>() != null) continue;
                var reflection = anim.gameObject.AddComponent<WaterReflection2D>();
                reflection.source = anim.mainRenderer;
            }
        }
    }
}
