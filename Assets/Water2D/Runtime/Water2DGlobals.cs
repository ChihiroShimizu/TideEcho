using UnityEngine;

namespace Water2D
{
    /// <summary>
    /// 所有水面共用的全局参数（shader 全局变量）。由项目或桥接组件每帧设置：
    /// 天空颜色、雨量、光照贴图（灯光倒影用）、当前水面遮罩（角色倒影用）。
    /// </summary>
    public static class Water2DGlobals
    {
        private static readonly int SkyColorId = Shader.PropertyToID("_Water2DSkyColor");
        private static readonly int RainId = Shader.PropertyToID("_Water2DRain");
        private static readonly int TimeId = Shader.PropertyToID("_Water2DTime");
        private static readonly int LightTexId = Shader.PropertyToID("_Water2DLightTex");
        private static readonly int HasLightId = Shader.PropertyToID("_Water2DHasLight");
        private static readonly int LightFlipId = Shader.PropertyToID("_Water2DLightFlipY");
        private static readonly int MaskTexId = Shader.PropertyToID("_Water2DMaskTex");
        private static readonly int MaskRectId = Shader.PropertyToID("_Water2DMaskRect");
        private static readonly int HasMaskId = Shader.PropertyToID("_Water2DHasMask");

        private static int _timeFrame = -1;
        private static float _time;

        /// <summary>波浪时间的倍速。0 = 冻结（例如暂停时）。</summary>
        public static float TimeScale = 1f;

        /// <summary>天空颜色和亮度（0–1）。影响水面的天光反射和阳光碎闪。默认白天。</summary>
        public static void SetSky(Color color, float brightness)
        {
            color.a = Mathf.Clamp01(brightness);
            Shader.SetGlobalColor(SkyColorId, color);
        }

        /// <summary>雨量 0–1：水面出现雨点涟漪。</summary>
        public static void SetRain(float amount) => Shader.SetGlobalFloat(RainId, Mathf.Clamp01(amount));

        /// <summary>
        /// 屏幕空间的光照贴图（和主相机画面对齐，RGB = 灯光）。设置后水面会出现灯光倒影。
        /// 传 null 关闭。flipY：贴图上下颠倒时为 true。
        /// </summary>
        public static void SetLightTexture(Texture texture, bool flipY)
        {
            Shader.SetGlobalTexture(LightTexId, texture != null ? texture : Texture2D.blackTexture);
            Shader.SetGlobalFloat(HasLightId, texture != null ? 1f : 0f);
            Shader.SetGlobalFloat(LightFlipId, flipY ? 1f : 0f);
        }

        /// <summary>当前水面遮罩及其世界矩形（角色倒影用它判断脚下是不是水）。</summary>
        public static void SetActiveMask(Texture mask, Rect worldRect)
        {
            Shader.SetGlobalTexture(MaskTexId, mask != null ? mask : Texture2D.blackTexture);
            Shader.SetGlobalVector(MaskRectId, new Vector4(worldRect.xMin, worldRect.yMin, Mathf.Max(0.001f, worldRect.width), Mathf.Max(0.001f, worldRect.height)));
            Shader.SetGlobalFloat(HasMaskId, mask != null ? 1f : 0f);
        }

        public static void ClearActiveMask() => Shader.SetGlobalFloat(HasMaskId, 0f);

        /// <summary>每帧推进一次波浪时间（多个水面同一帧调用也只走一次）。</summary>
        public static void Tick()
        {
            if (_timeFrame == Time.frameCount) return;
            _timeFrame = Time.frameCount;
            _time += Time.deltaTime * TimeScale;
            Shader.SetGlobalFloat(TimeId, _time);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetDefaults()
        {
            _time = 0f;
            _timeFrame = -1;
            TimeScale = 1f;
            SetSky(new Color(0.75f, 0.85f, 1f), 1f);
            SetRain(0f);
            SetLightTexture(null, false);
            ClearActiveMask();
        }
    }
}
