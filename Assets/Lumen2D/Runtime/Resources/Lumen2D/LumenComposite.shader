Shader "Lumen2D/Composite"
{
    // 全屏乘法合成：画面 × (环境光 + 光照贴图)。
    Properties
    {
        _LightTex ("Light Map", 2D) = "black" {}
        _Ambient ("Ambient", Color) = (1,1,1,1)
        _FlipY ("Flip Y", Float) = 0
        _MaxBright ("Max", Float) = 1.25
    }
    SubShader
    {
        Tags { "Queue"="Transparent+500" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest Always Cull Off Lighting Off
        Blend DstColor Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _LightTex;
            float4 _Ambient;
            float _FlipY;
            float _MaxBright;
            struct v2f { float4 pos : SV_POSITION; float4 sp : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.sp = ComputeScreenPos(o.pos); return o; }
            float4 frag (v2f i) : SV_Target
            {
                float2 uv = i.sp.xy / i.sp.w;
                if (_FlipY > 0.5) uv.y = 1 - uv.y;
                float3 c = _Ambient.rgb + tex2D(_LightTex, uv).rgb;
                // 柔和地压住过曝，灯下比白天稍亮但不会一片白
                c = min(c, _MaxBright.xxx);
                c = c / (1 + max(c - 1, 0) * 0.6);
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
