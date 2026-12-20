Shader "LumenTrail/GlowAura"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 0.85, 0.5, 0.5)
        _Falloff ("Falloff", Float) = 2.2
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha One   // 加色混合：在深色背景上发光

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Falloff;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 径向衰减（不需要贴图）：中心亮，边缘 0
                float2 c = i.uv * 2.0 - 1.0;
                float r = saturate(1.0 - length(c));
                float a = pow(r, _Falloff);
                return fixed4(i.color.rgb, i.color.a * a);
            }
            ENDCG
        }
    }

    Fallback Off
}
