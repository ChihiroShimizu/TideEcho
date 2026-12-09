using Lumen2D;
using UnityEngine;

namespace Water2D.Lumen2DIntegration
{
    /// <summary>
    /// 把 Lumen2D 的光照贴图和天色交给 Water2D：灯光会在水面上拉出倒影，天色决定水面反光和碎闪。
    /// 挂在任何物体上即可（通常和 LumenManager 一起挂在主相机上）。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class LumenWaterBridge : MonoBehaviour
    {
        [Tooltip("天色的影响倍数（太亮时调低）。")] public float skyColorScale = 0.8f;

        private void LateUpdate()
        {
            var lumen = LumenManager.Instance;
            if (lumen == null)
            {
                Water2DGlobals.SetLightTexture(null, false);
                return;
            }
            Water2DGlobals.SetLightTexture(lumen.LightTexture, lumen.flipY);
            Water2DGlobals.SetSky(lumen.SkyColor * skyColorScale, lumen.SkyLevel);
        }

        private void OnDisable()
        {
            Water2DGlobals.SetLightTexture(null, false);
        }
    }
}
