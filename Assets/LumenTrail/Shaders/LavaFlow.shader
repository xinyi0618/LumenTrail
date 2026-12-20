Shader "LumenTrail/LavaFlow"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.45, 0.06, 0.02, 1)
        _HotColor ("Hot Color", Color) = (1.0, 0.62, 0.18, 1)
        _FlowSpeed ("Flow Speed", Float) = 1.15
        _Scale ("Pattern Scale", Float) = 1.35
        _EmberColor ("Ember Color", Color) = (1.0, 0.90, 0.55, 1)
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
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _DeepColor;
            fixed4 _HotColor;
            fixed4 _EmberColor;
            float _FlowSpeed;
            float _Scale;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 world : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 用世界坐标做流动噪声，整块熔岩（Tiled 大矩形）上纹理连贯
                float2 p = i.world * _Scale;
                float t = _Time.y * _FlowSpeed;

                float w1 = sin(p.x * 0.90 + t * 1.30 + sin(p.y * 1.70 - t * 0.80) * 1.40);
                float w2 = sin(p.x * 1.90 - p.y * 1.30 + t * 0.70);
                float w3 = sin(p.y * 2.70 + p.x * 0.40 + t * 1.90);

                float vein = saturate((w1 * 0.55 + w2 * 0.30 + w3 * 0.15) * 0.5 + 0.5);
                vein = pow(vein, 3.2);

                fixed3 col = lerp(_DeepColor.rgb, _HotColor.rgb, vein);
                col += vein * _EmberColor.rgb * 0.55;

                return fixed4(col, i.color.a);
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
