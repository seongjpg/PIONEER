Shader "Pioneer/Laser Beam Fade"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [HideInInspector] _FadeRange ("Local Start and Inverse Width", Vector) = (-0.5, 1, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "DisableBatching" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex FadeVert
            #pragma fragment FadeFrag
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            float4 _FadeRange;

            struct FadeVaryings
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float progress : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            FadeVaryings FadeVert(appdata_t input)
            {
                FadeVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(UnityFlipSprite(input.vertex.xyz, _Flip));
                output.color = input.color * _Color * _RendererColor;
                output.uv = input.texcoord;
                output.progress = (input.vertex.x - _FadeRange.x) * _FadeRange.y;
                return output;
            }

            fixed4 FadeFrag(FadeVaryings input) : SV_Target
            {
                fixed4 color = SampleSpriteTexture(input.uv) * input.color;
                color.a *= 1 - smoothstep(0, 1, input.progress);
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
