Shader "Hidden/Pioneer/Environment Backdrop"
{
    Properties
    {
        _BackgroundBase ("Background Base", Color) = (0.25, 0.22, 0.31, 1)
        _BackgroundLight ("Background Light", Color) = (0.25, 0.22, 0.31, 1)
        _GroundTint ("Ground Tint", Color) = (0.38, 0.27, 0.34, 1)
        _StageGlow ("Stage Glow", Vector) = (0.5, 0.4, 0.5, 0.7)
    }
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _BackgroundBase;
            float4 _BackgroundLight;
            float4 _GroundTint;
            float4 _StageGlow;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint id : SV_VertexID)
            {
                float2 uv = float2((id << 1) & 2, id & 2);
                float2 clip = uv * 2.0 - 1.0;
                #if defined(UNITY_REVERSED_Z)
                    float farDepth = 0.0;
                #else
                    float farDepth = 1.0;
                #endif
                Varyings output;
                output.position = float4(clip.x, clip.y * _ProjectionParams.x, farDepth, 1.0);
                output.uv = uv;
                return output;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float3 WithLuminanceLimit(float3 color, float limit)
            {
                float luminance = LinearRgbToLuminance(color);
                return color * min(1.0, limit / max(luminance, 0.001));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 baseColor = _BackgroundBase.rgb;
                float3 lightColor = _BackgroundLight.rgb;
                float3 groundColor = _GroundTint.rgb;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    baseColor = GammaToLinearSpace(baseColor);
                    lightColor = GammaToLinearSpace(lightColor);
                    groundColor = GammaToLinearSpace(groundColor);
                #endif

                // Limit brightness while preserving the tint behind the light HUD.
                baseColor = WithLuminanceLimit(baseColor, 0.058);
                lightColor = WithLuminanceLimit(lightColor, 0.29);
                groundColor = WithLuminanceLimit(groundColor, 0.072);

                float vividness = max(lightColor.r, max(lightColor.g, lightColor.b)) -
                    min(lightColor.r, min(lightColor.g, lightColor.b));
                float neutral = LinearRgbToLuminance(lightColor);
                lightColor = lerp(lightColor, neutral.xxx, smoothstep(0.06, 0.38, vividness) * 0.55);

                float2 offset = (input.uv - _StageGlow.xy) / _StageGlow.zw;
                float glow = saturate(1.0 - dot(offset, offset));
                float3 shade = lerp(baseColor, groundColor, 0.14) * 0.93;
                float3 color = lerp(shade, lightColor, glow * glow * 0.58);

                // Dither the smooth falloff to reduce bands in the dark tones.
                float grain = Hash(input.position.xy) - 0.5;
                color = max(0.0, color + grain * 0.0012);
                #if defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToGammaSpace(color);
                #endif
                return float4(color, 1.0);
            }
            ENDCG
        }
    }
}
