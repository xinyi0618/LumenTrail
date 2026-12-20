Shader "LumenTrail/PulseGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _PulseSpeed ("Pulse Speed", Float) = 2.4
        _PulseMin ("Pulse Min", Float) = 0.78
        _PulseMax ("Pulse Max", Float) = 1.35
        _Boost ("Glow Boost", Float) = 0.65
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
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

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _PulseSpeed;
            float _PulseMin;
            float _PulseMax;
            float _Boost;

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
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * i.color;
                // 呼吸式发光：亮度按正弦脉动（拾取物/光屑/灯芯被"点亮"的感觉）
                float k = lerp(_PulseMin, _PulseMax, 0.5 + 0.5 * sin(_Time.y * _PulseSpeed));
                tex.rgb *= 1.0 + _Boost * k;
                return tex;
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
}
