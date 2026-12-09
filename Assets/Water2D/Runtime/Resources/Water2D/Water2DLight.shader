Shader "Water2D/LightReflection"
{
    // 灯光倒影：画在全屏光照合成之后（加法）。
    // 读全局光照贴图（Water2DGlobals.SetLightTexture），在水面上取「上方」的光，
    // 拉成一条被波浪打碎的竖直光带；灯旁的水面再加一层随波闪动的高光。
    Properties
    {
        _MaskTex ("Water Mask (R)", 2D) = "black" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _WaveScale ("Wave Scale", Float) = 0.35
        _WaveSpeed ("Wave Speed", Float) = 1
        _StreakStrength ("Streak", Float) = 0.55
        _StreakLength ("Streak Length (screen)", Float) = 0.09
        _StreakWobble ("Streak Wobble", Float) = 0.012
        _LightGlint ("Light Glint", Float) = 0.9
    }
    SubShader
    {
        Tags { "Queue"="Transparent+510" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off ZTest Always Cull Off Lighting Off
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MaskTex, _NoiseTex;
            float _WaveScale, _WaveSpeed, _StreakStrength, _StreakLength, _StreakWobble, _LightGlint;
            sampler2D _Water2DLightTex;
            float _Water2DHasLight, _Water2DLightFlipY, _Water2DTime;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; float4 sp : TEXCOORD2; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.sp = ComputeScreenPos(o.pos);
                return o;
            }

            float3 light(float2 suv)
            {
                if (_Water2DLightFlipY > 0.5) suv.y = 1 - suv.y;
                return tex2D(_Water2DLightTex, suv).rgb;
            }

            float4 frag (v2f i) : SV_Target
            {
                if (_Water2DHasLight < 0.5) return 0;
                float m = tex2D(_MaskTex, i.uv).r;
                clip(m - 0.02);
                float deep = smoothstep(0.2, 0.7, m);

                float t = _Water2DTime * _WaveSpeed;
                float2 w = i.world * _WaveScale;
                float4 n1 = tex2D(_NoiseTex, w * 0.5 + t * float2(0.031, 0.017));
                float4 n2 = tex2D(_NoiseTex, w * 0.83 + float2(0.37, 0.61) - t * float2(0.023, 0.029));
                float2 flow = n1.rg + n2.gr - 1.0;

                float2 suv = i.sp.xy / i.sp.w;

                // 竖直光带：取上方若干处的光，越远越弱，左右随波摆。
                // 减去水面本身受到的光，只留下「上方比这里亮」的部分 → 点光源的倒影，而不是整片泛光。
                float3 here = light(suv + flow * 0.004);
                float3 streak = 0;
                [unroll] for (int k = 1; k <= 7; k++)
                {
                    float fk = k / 7.0;
                    float2 o = float2(flow.x * _StreakWobble * (0.5 + fk), _StreakLength * fk);
                    streak += max(0, light(suv + o) - here * 0.6) * (1.0 - fk);
                }
                streak /= 2.0;

                // 横向碎纹：倒影被一道道小浪切开，宽窄不一、断断续续
                float bands = sin(i.world.y * 30.0 + n1.b * 14.0 + n2.r * 6.0 + t * 2.2) * 0.5 + 0.5;
                bands = smoothstep(0.35, 0.95, bands) * smoothstep(0.3, 0.7, n2.a + n1.g * 0.5);

                // 灯边的水面高光：小而稀
                float sparkle = pow(saturate(n1.a * n2.a * 2.0 - 0.55) * 2.2, 4.0);

                float3 c = streak * bands * _StreakStrength + here * sparkle * _LightGlint * 0.35;
                // 保留灯的颜色，避免叠成一团死白
                c = c / (1.0 + max(c.r, max(c.g, c.b)));
                return float4(c * deep, 1);
            }
            ENDCG
        }
    }
}
