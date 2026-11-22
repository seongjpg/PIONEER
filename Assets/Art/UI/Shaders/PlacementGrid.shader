// 역할: 배치 모드의 바닥 그리드 선과 바닥 채움을 그린다. 손가락·커서(_Pointer) 주변은 원형으로 강조색에 가까워진다.
// 비고: Built-in RP 전용. 투명, ZWrite Off, ZTest LEqual이라 바닥(z = 0) 바로 위에 그리면 솟은 3D 오브젝트 뒤쪽은 가려진다.
//       선이 겹치는 교차점이 두 번 섞여 진해지지 않도록, 스텐실(_StencilComp NotEqual + Replace)로 한 픽셀을 한 번만 그린다.
//       채움 재질은 _StencilComp Always, _StencilPass Keep으로 스텐실을 쓰지 않는다.
Shader "Pioneer/PlacementGrid"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.435, 0.553, 0.639, 0.28)
        _AccentColor ("Accent Color", Color) = (0.910, 0.439, 0.251, 1)
        _Pointer ("Pointer (world)", Vector) = (0, 0, 0, 0)
        _PointerOn ("Pointer On", Range(0, 1)) = 0
        _InnerRadius ("Inner Radius", Float) = 0.6
        _OuterRadius ("Outer Radius", Float) = 1.6
        [IntRange] _StencilRef ("Stencil Ref", Range(0, 255)) = 128
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil Pass", Float) = 2
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Stencil
        {
            Ref [_StencilRef]
            ReadMask 128
            WriteMask 128
            Comp [_StencilComp]
            Pass [_StencilPass]
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            fixed4 _AccentColor;
            float4 _Pointer;
            float _PointerOn;
            float _InnerRadius;
            float _OuterRadius;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float distanceToPointer = distance(i.world, _Pointer.xyz);
                float t = _PointerOn * (1 - smoothstep(_InnerRadius, _OuterRadius, distanceToPointer));
                return lerp(_BaseColor, _AccentColor, t);
            }
            ENDCG
        }
    }
}
