Shader "Water2D/Reflection"
{
    // 角色 / 物体的水中倒影：上下翻转的 Sprite，只在水面遮罩里显示，
    // 离脚越远越淡，左右随波轻轻摆动，颜色往水色靠。
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Strength ("Strength", Float) = 0.42
        _Tint ("Water Tint (a = amount)", Color) = (0.35,0.55,0.7,0.35)
        _WobbleAmp ("Wobble (uv)", Float) = 0.012
        _WobbleFreq ("Wobble Frequency", Float) = 9
        _FadeLength ("Fade Length (world)", Float) = 1.4
        _FeetY ("Feet Y (world)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        ZWrite Off Cull Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Strength, _WobbleAmp, _WobbleFreq, _FadeLength, _FeetY;
            float4 _Tint;
            sampler2D _Water2DMaskTex;
            float4 _Water2DMaskRect;   // xy = 左下角世界坐标，zw = 宽高
            float _Water2DHasMask, _Water2DTime;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                o.pos = mul(UNITY_MATRIX_VP, wp);
                o.uv = v.uv;
                o.world = wp.xy;
                o.color = v.color;
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                if (_Water2DHasMask < 0.5) return 0;
                float2 muv = (i.world - _Water2DMaskRect.xy) / _Water2DMaskRect.zw;
                if (any(muv < 0) || any(muv > 1)) return 0;
                float m = tex2D(_Water2DMaskTex, muv).r;
                float depth = saturate((_FeetY - i.world.y) / max(0.01, _FadeLength));
                float2 uv = i.uv;
                uv.x += sin(i.world.y * _WobbleFreq + _Water2DTime * 3.0) * _WobbleAmp * depth;
                float4 c = tex2D(_MainTex, uv) * i.color;
                float fade = 1.0 - saturate((_FeetY - i.world.y) / max(0.01, _FadeLength));
                float3 rgb = lerp(c.rgb, _Tint.rgb, _Tint.a);
                float a = c.a * smoothstep(0.3, 0.7, m) * _Strength * fade;
                return float4(rgb, a);
            }
            ENDCG
        }
    }
}
