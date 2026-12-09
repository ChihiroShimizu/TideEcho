Shader "Water2D/Surface"
{
    // 水面底层：在地图原画上做折射扰动、焦散明暗、岸边泡沫、阳光碎闪和雨点涟漪。
    // 只画遮罩（_MaskTex 的 R 通道）里的部分，边缘按遮罩的软边和原画融合。
    // 画在地图之上、角色之下；之后的全屏光照（如 Lumen2D）会照常把它压暗或照亮。
    Properties
    {
        _MainTex ("Map", 2D) = "white" {}
        _MaskTex ("Water Mask (R)", 2D) = "black" {}
        _NoiseTex ("Noise", 2D) = "gray" {}
        _MapRect ("Map UV Rect (xy offset, zw scale)", Vector) = (0,0,1,1)
        _WaveScale ("Wave Scale (per world unit)", Float) = 0.35
        _WaveSpeed ("Wave Speed", Float) = 1
        _Distortion ("Refraction", Float) = 0.004
        _Caustics ("Caustics", Float) = 0.12
        _DeepTint ("Deep Tint (a = strength)", Color) = (0.55,0.75,0.9,0.25)
        _SkyReflect ("Sky Reflection", Float) = 0.12
        _GlintStrength ("Sun Glint", Float) = 0.55
        _GlintThreshold ("Glint Threshold", Range(0,1)) = 0.82
        _FoamColor ("Foam Color", Color) = (0.92,0.97,1,1)
        _FoamStrength ("Foam", Float) = 0.55
        _FoamWidth ("Foam Width", Range(0.05,0.9)) = 0.45
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off Cull Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _MaskTex, _NoiseTex;
            float4 _MapRect;
            float _WaveScale, _WaveSpeed, _Distortion, _Caustics, _SkyReflect;
            float _GlintStrength, _GlintThreshold, _FoamStrength, _FoamWidth;
            float4 _DeepTint, _FoamColor;
            // 全局（Water2DGlobals）
            float4 _Water2DSkyColor;   // 天空颜色，a = 天空亮度 0–1
            float _Water2DRain;        // 雨量 0–1
            float _Water2DTime;        // 时间（秒），暂停时不走

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            // 雨点涟漪：xy = 推开方向 × 强度，z = 环亮度
            // 每个格子每一轮只落一滴：落点每轮重新随机，环只在一轮的前 35% 里扩散并淡出，
            // 其余时间这一格是平静的——这样看起来是零星落雨，而不是满海静止的气泡。
            float3 ripples(float2 p, float t, float amount)
            {
                float3 acc = 0;
                [unroll] for (int layer = 0; layer < 3; layer++)
                {
                    float2 q = p * (2.6 + layer * 1.3) + layer * 17.3;
                    float2 cell = floor(q);
                    float2 f = frac(q) - 0.5;
                    float h = hash21(cell);
                    float speed = 0.55 + h * 0.5;
                    float cyc = t * speed + h * 9.0;
                    float round_ = floor(cyc);
                    float ph = frac(cyc) / 0.35;
                    if (ph > 1.0) continue;
                    float2 seed = cell + round_ * 1.37;
                    if (hash21(seed + 11.1) > amount * 0.7) continue;
                    float2 c = (float2(hash21(seed + 3.1), hash21(seed + 7.7)) - 0.5) * 0.6;
                    float r = length(f - c);
                    float rad = ph * 0.38;
                    float width = 0.018 + ph * 0.02;
                    float fade = (1.0 - ph) * (1.0 - ph);
                    float ring = smoothstep(width, 0.0, abs(r - rad)) * fade;
                    // 第二道更淡的内环
                    ring += smoothstep(width, 0.0, abs(r - rad * 0.55)) * fade * 0.35 * step(0.25, ph);
                    float2 dir = (f - c) / max(r, 1e-3);
                    acc += float3(dir * ring, ring);
                }
                return acc;
            }

            float4 frag (v2f i) : SV_Target
            {
                float m = tex2D(_MaskTex, i.uv).r;
                clip(m - 0.01);

                float t = _Water2DTime * _WaveSpeed;
                float2 w = i.world * _WaveScale;
                float4 n1 = tex2D(_NoiseTex, w * 0.5 + t * float2(0.031, 0.017));
                float4 n2 = tex2D(_NoiseTex, w * 0.83 + float2(0.37, 0.61) - t * float2(0.023, 0.029));

                float3 rip = ripples(i.world, _Water2DTime, saturate(_Water2DRain));
                float deep = smoothstep(0.25, 0.75, m);
                float2 flow = (n1.rg + n2.gr - 1.0);
                float open_ = smoothstep(0.45, 0.85, m); // 雨环只落在开阔水面，岸边石头上不画
                float2 duv = (flow * _Distortion + rip.xy * 0.004 * open_) * deep;

                float2 mapUV = _MapRect.xy + i.uv * _MapRect.zw;
                float4 col = tex2D(_MainTex, mapUV + duv);

                // 焦散：两层噪声交错出的细亮纹
                float caust = pow(saturate(1.0 - abs(n1.b + n2.b - 1.0) * 2.4), 3.0);
                col.rgb *= 1.0 + caust * _Caustics * deep;

                // 深处更冷一点
                col.rgb = lerp(col.rgb, col.rgb * _DeepTint.rgb * 1.25, _DeepTint.a * smoothstep(0.6, 1.0, m));

                // 天空反光（随天色）
                float sky = _Water2DSkyColor.a;
                col.rgb += _Water2DSkyColor.rgb * _SkyReflect * deep * (0.55 + 0.45 * n2.r);

                // 阳光碎闪：白天才明显
                float ga = tex2D(_NoiseTex, w * 2.7 + t * float2(0.05, 0.03)).a;
                float gb = tex2D(_NoiseTex, w * 3.9 + float2(0.13, 0.71) - t * float2(0.04, 0.06)).a;
                float g = saturate((ga * gb * 2.0 - _GlintThreshold) / max(1e-3, 1.0 - _GlintThreshold));
                g = g * g * g * g;
                // 碎闪成片出现（大尺度噪声控制），不是满海均匀的白点
                float patch = smoothstep(0.58, 0.78, n2.r * 0.6 + n1.g * 0.6 - 0.1);
                col.rgb += g * patch * _GlintStrength * sky * deep;

                // 岸边泡沫：遮罩软边那一圈，随浪起伏
                float edge = 1.0 - smoothstep(0.08, 0.08 + _FoamWidth, m);
                float surge = sin(t * 1.6 + m * 14.0 + n1.r * 4.0) * 0.5 + 0.5;
                float foamN = smoothstep(0.5, 0.78, n1.r * 0.55 + n2.g * 0.55 + surge * 0.25);
                float foam = edge * foamN * _FoamStrength;
                col.rgb = lerp(col.rgb, _FoamColor.rgb, saturate(foam));

                // 雨点的环
                col.rgb += rip.z * 0.24 * open_ * (0.6 + 0.4 * sky);

                float alpha = smoothstep(0.01, 0.3, m) * col.a;
                return float4(col.rgb, alpha);
            }
            ENDCG
        }
    }
}
