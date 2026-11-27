// 역할: 화면 전체를 덮는 UI 이미지에 가운데가 뚫린 원(아이리스)을 그린다. 원 바깥은 이미지 색(검정), 안쪽은 투명하다.
// 의존: IrisTransitionView가 _Radius(원 반지름, 이미지 높이 기준)와 _Aspect(가로/세로 비)를 매 프레임 넣는다.
// 비고: UI(Canvas)용이다. Image의 Source Image는 비워 두어 uv가 이미지 전체 0~1이 되게 한다. _Radius가 0보다 작으면 전부 덮는다.
Shader "Pioneer/UI/IrisWipe"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Radius ("Radius", Float) = 1
        _Aspect ("Aspect", Float) = 1
        _Softness ("Softness", Float) = 0.004

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            fixed4 _Color;
            float _Radius;
            float _Aspect;
            float _Softness;

            // 정점 위치와 색을 넘긴다
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            // 가운데에서의 거리(높이 기준, 가로는 화면 비로 늘림)가 반지름보다 멀면 덮는다
            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(_Aspect, 1.0);
                float cover = smoothstep(_Radius - _Softness, _Radius + _Softness, length(p));
                fixed4 color = i.color;
                color.a *= cover;
                return color;
            }
            ENDCG
        }
    }
}
