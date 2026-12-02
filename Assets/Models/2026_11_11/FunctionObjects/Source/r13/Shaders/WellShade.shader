Shader "PIONEER Review/Pipe foot shade" {
 SubShader {
  Tags {"Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   Blend DstColor Zero
   ZWrite Off
   Cull Off
   ColorMask RGB
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
   struct S {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
   S vert(V v){S o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   float4 frag(S i):SV_Target {
    float r=length(i.uv*2-1);
    return float4(lerp(float3(.040,.075,.095),float3(.17,.22,.26),smoothstep(.25,1,r)),1);
   }
   ENDCG
  }
 }
}
