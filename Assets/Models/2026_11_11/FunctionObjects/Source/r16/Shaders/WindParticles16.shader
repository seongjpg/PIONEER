Shader "PIONEER Review/Leaf and breeze"
{
    Properties {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input {
                float4 position : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Interpolated {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            sampler2D _MainTex;
            fixed4 _Color;
            Interpolated vert(Input v) {
                Interpolated o;
                o.position=UnityObjectToClipPos(v.position);
                o.uv=v.uv;
                o.color=v.color*_Color;
                return o;
            }
            fixed4 frag(Interpolated f) : SV_Target {
                return tex2D(_MainTex,f.uv)*f.color;
            }
            ENDCG
        }
    }
}
