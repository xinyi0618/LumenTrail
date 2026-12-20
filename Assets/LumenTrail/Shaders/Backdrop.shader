Shader "LumenTrail/Backdrop"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.055, 0.068, 0.165, 1)
        _BottomColor ("Bottom Color", Color) = (0.085, 0.105, 0.235, 1)
        _NebulaColor ("Nebula Color", Color) = (0.20, 0.24, 0.52, 1)
        _NebulaAmount ("Nebula Amount", Range(0, 1)) = 0.35
        _StarAmount ("Star Amount", Range(0, 1)) = 0.55
        _Twinkle ("Twinkle Speed", Float) = 1.2
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _BottomColor;
            fixed4 _NebulaColor;
            float _NebulaAmount;
            float _StarAmount;
            float _Twinkle;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash21 (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 垂直渐变：底部略亮，顶部更深（夜空深度感）
                fixed3 col = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, uv.y));

                // 两团缓慢流动的星云（低频正弦波叠加）
                float n1 = sin(uv.x * 3.1 + _Time.y * 0.05) * sin(uv.y * 2.3 - _Time.y * 0.04);
                float n2 = sin((uv.x + uv.y) * 2.1 - _Time.y * 0.03);
                float neb = saturate(n1 * 0.5 + n2 * 0.5);
                col += _NebulaColor.rgb * neb * _NebulaAmount;

                // 星点：网格哈希，每格至多一颗，位置抖动
                float2 g = uv * float2(64.0, 36.0);
                float2 cell = floor(g);
                float2 f = frac(g) - 0.5;
                float h = hash21(cell);
                float h2 = hash21(cell + 17.3);
                float2 jitter = (float2(h2, frac(h * 13.7)) - 0.5) * 0.6;
                float d = length(f - jitter);
                float star = step(0.90, h) * smoothstep(0.11, 0.0, d);
                float tw = 0.55 + 0.45 * sin(_Time.y * _Twinkle * (1.0 + h * 2.5) + h * 37.0);
                col += star * tw * _StarAmount * float3(0.85, 0.92, 1.0);

                // 顶部暗角，让上方 UI 更清楚
                col *= 1.0 - smoothstep(0.82, 1.0, uv.y) * 0.18;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}
