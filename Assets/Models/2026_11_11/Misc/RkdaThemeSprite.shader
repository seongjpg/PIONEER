Shader "Pioneer/RkdaTest/Theme Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Theme Color", Color) = (1,1,1,1)
        [MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex ThemeSpriteVert
            #pragma fragment ThemeSpriteFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ PIXELSNAP_ON
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            v2f ThemeSpriteVert(appdata_t input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                v2f output = SpriteVert(input);
                output.color = input.color * _RendererColor;
                return output;
            }

            fixed4 ThemeSpriteFrag(v2f input) : SV_Target
            {
                fixed4 source = SampleSpriteTexture(input.texcoord);
                fixed lightness = dot(source.rgb, fixed3(0.2126, 0.7152, 0.0722));
                fixed3 baseColor = _Color.rgb * saturate(0.12 + 1.07 * lightness);

                // Keep warm markings such as the laser nozzle separate from the theme tint.
                fixed warmMark = smoothstep(0.06, 0.22, source.r - max(source.g, source.b));
                fixed alpha = source.a * input.color.a;
                fixed3 color = lerp(baseColor, source.rgb, warmMark) * input.color.rgb;
                return fixed4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
