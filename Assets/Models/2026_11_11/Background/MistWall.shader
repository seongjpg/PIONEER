Shader "Pioneer/AnimalsFactory/NearestMistWall"
{
    Properties { _MainTex ("Wall fade", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Back

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _MainTex_ST;
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
        Varyings WallVertex(appdata_base vertex)
        {
            Varyings result;
            result.position = UnityObjectToClipPos(vertex.vertex);
            result.uv = TRANSFORM_TEX(vertex.texcoord, _MainTex);
            return result;
        }
        fixed4 DepthFragment(Varyings input) : SV_Target { return 0; }
        fixed4 WallFragment(Varyings input) : SV_Target { return tex2D(_MainTex, input.uv); }
        ENDCG

        // The wall is a solid perimeter. Fade its nearest surface after selecting it.
        Pass
        {
            Name "NEAREST_DEPTH"
            ColorMask 0
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex WallVertex
            #pragma fragment DepthFragment
            ENDCG
        }
        Pass
        {
            Name "FOG_FADE"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Equal
            CGPROGRAM
            #pragma vertex WallVertex
            #pragma fragment WallFragment
            ENDCG
        }
    }
}
