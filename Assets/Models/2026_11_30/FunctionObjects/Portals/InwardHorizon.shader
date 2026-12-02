Shader "PIONEER/Review31/Inward Horizon"
{
    Properties
    {
        _Tint ("Pair light", Color) = (.408, .737, 1, 1)
        _Phase ("Cycle", Range(0, 1)) = 0
        _Rhythm ("Beats per cycle", Range(1, 3)) = 1
        _RefractionStrength ("Background refraction", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "InwardLight"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #if UNITY_VERSION < 600000
            float4 _CameraOpaqueTexture_TexelSize, _CameraDepthTexture_TexelSize;
            #endif
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;float _Phase,_Rhythm,_RefractionStrength;
            CBUFFER_END
            struct Attributes { float3 positionOS:POSITION; };
            struct Interpolators { float4 position:SV_POSITION;float3 worldRadius:TEXCOORD0;float2 centre:TEXCOORD1;float eyeDepth:TEXCOORD2; };
            Interpolators vert(Attributes v)
            {
                Interpolators o;float3 ws=TransformObjectToWorld(v.positionOS);
                o.position=TransformWorldToHClip(ws);
                o.worldRadius=mul((float3x3)GetObjectToWorldMatrix(),v.positionOS);
                float4 centre=ComputeScreenPos(TransformObjectToHClip(float3(0,0,0)));
                o.centre=centre.xy/centre.w;o.eyeDepth=-TransformWorldToView(ws).z;return o;
            }
            float depthInMetres(float raw)
            {
                if(unity_OrthoParams.w<.5)return LinearEyeDepth(raw,_ZBufferParams);
                #if UNITY_REVERSED_Z
                raw=1-raw;
                #endif
                return lerp(_ProjectionParams.y,_ProjectionParams.z,raw);
            }
            // The four sources occupy directions on a tetrahedron. A camera orbit reveals
            // different sources, while the circular horizon depends only on ray impact.
            float infall(float3 tangent, float3 eye, float radius, float pixel, float3 source, float phase)
            {
                float p = frac(phase);
                float life = smoothstep(0, .15, p) * (1.0 - smoothstep(.78, 1, p));
                float3 bend = cross(source, float3(.13, .90, -.41));
                float3 direction = normalize(source + bend * ((.93 - radius) * 2.55 + .22 * p));
                float facing = dot(direction, eye);
                float3 projected = direction - facing * eye;
                float projectedLength = length(projected);
                float twist = .91 * (.92 - radius);
                float3 arc = projected * cos(twist) + cross(eye, projected) * sin(twist);
                float angularDistance = length(tangent - arc / max(projectedLength, .001));
                float headRadius = lerp(.98, .225, p * (.65 + .35 * p));
                float behindHead = radius - headRadius;
                float tail = smoothstep(-.032 - .48 * pixel, .012, behindHead) * (1.0 - smoothstep(.018, .25, behindHead));
                float width = lerp(.066, .026, saturate(behindHead/.24)) + .60 * pixel;
                float needle = exp2(-2.20 * angularDistance * angularDistance / (width*width));
                float head = 1.0 - smoothstep(.010, .037 + .45 * pixel, abs(behindHead));
                float intensity = (.59 * tail + .53 * head) * needle;
                return intensity * life * smoothstep(.24, .34, radius)
                    * smoothstep(.12, .54, projectedLength) * (.84 + .16 * facing);
            }

            half4 frag(Interpolators i) : SV_Target
            {
                float3 eye = unity_OrthoParams.w > .5 ? normalize(UNITY_MATRIX_V[2].xyz)
                    : normalize(_WorldSpaceCameraPos.xyz - TransformObjectToWorld(float3(0,0,0)) - i.worldRadius);
                float3 normal = normalize(i.worldRadius);
                float3 projected = normal - dot(normal, eye) * eye;
                float radius = length(projected);
                float3 tangent = projected / max(radius, .0001);
                float pixel = min(.115, fwidth(radius));

                float3 first = float3(.57735, .57735, .57735);
                float3 second = float3(-.57735, .57735, -.57735);
                float3 third = float3(.57735, -.57735, -.57735);
                float3 fourth = float3(-.57735, -.57735, .57735);
                float tide = .5 + .5 * dot(tangent, float3(-.52, .71, -.475));
                float edge = .769 + .008 * (tide - .5);
                float distanceToEdge = abs(radius - edge);
                float cone = 1.0 - smoothstep(edge + .003, edge + .051, radius);
                float lens = smoothstep(edge, edge + .054, radius) * (1.0 - smoothstep(.858, .994, radius));

                // Only displace an opaque-background sample when it is behind this
                // fragment. The uncovered edge blends with the live frame behind it.
                float refraction = 0;
                half3 warpedScene = 0;
                if (lens > .001 && _CameraOpaqueTexture_TexelSize.z > 4 && _CameraDepthTexture_TexelSize.z > 4)
                {
                    float2 depthUV = GetNormalizedScreenSpaceUV(i.position);
                    float2 grabUV = depthUV;
                    float stretch = .24 * lens;
                    float2 warpedDepth = depthUV + (depthUV - i.centre) * stretch;
                    float2 warpedGrab = grabUV + (grabUV - i.centre) * stretch;
                    float depth = depthInMetres(SampleSceneDepth(saturate(warpedDepth)));
                    float insideFrame = step(0, min(min(warpedGrab.x, warpedGrab.y), min(1 - warpedGrab.x, 1 - warpedGrab.y)));
                    refraction = .67 * lens * insideFrame * smoothstep(.005, .07, depth - i.eyeDepth);
                    warpedScene = SampleSceneColor(saturate(warpedGrab));
                    if (_RefractionStrength < 1)
                    {
                        half3 originalScene = SampleSceneColor(grabUV);
                        warpedScene = lerp(originalScene, warpedScene, saturate(_RefractionStrength));
                    }
                }

                half3 channel = _Tint.rgb;
                float depthFalloff = smoothstep(.06, edge, radius);
                float lip = smoothstep(.49, edge, radius);
                half3 ink = half3(.0015, .0025, .0062) + half3(.003, .008, .017) * depthFalloff
                    + channel * (.0015 + .027 * lip * lip * (.78 + .22 * tide));
                float veil = .072 * lens * (.40 + .60 * tide);
                float ringWidth = .015 + .51 * pixel;
                float photon = 1.0 - smoothstep(.20 * ringWidth, 1.70 * ringWidth, distanceToEdge);
                float glow = 1.0 - smoothstep(.008, .092 + .33 * pixel, distanceToEdge);
                float beat = .5 + .5 * cos(6.2831853 * _Rhythm * _Phase);
                beat *= beat;
                float phase = _Phase * 2;
                float light = max(max(infall(tangent, eye, radius, pixel, first, phase + .03),
                                      infall(tangent, eye, radius, pixel, second, phase + .30)),
                                  max(infall(tangent, eye, radius, pixel, third, phase + .54),
                                      infall(tangent, eye, radius, pixel, fourth, phase + .77)));

                float extra = max(infall(tangent, eye, radius, pixel, normalize(float3(.18,-.95,.28)), phase + .14),
                                  infall(tangent, eye, radius, pixel, normalize(float3(-.24,.96,-.19)), phase + .65));
                light = max(light,.76 * extra);
                float alpha = refraction;
                half3 color = refraction * warpedScene;
                color = lerp(color, channel * .23, veil);
                alpha = lerp(alpha, 1, veil);
                color = lerp(color, ink, cone);
                alpha = lerp(alpha, 1, cone);
                half3 edgeColor = lerp(channel, half3(.86, .94, 1), .14);
                float rim = saturate(photon * (.64 + .19 * tide + .15 * beat));
                color += channel * (.095 * glow * glow);
                color = lerp(color, edgeColor, rim);
                alpha = max(alpha, rim);
                float stroke = saturate(1.13 * light);
                color = lerp(color, lerp(edgeColor,half3(.85,.91,.94),.10), stroke);
                alpha = lerp(alpha, 1, stroke);
                return half4(color, alpha);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        GrabPass { "_PioneerStillHorizonScene" }
        Pass
        {
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _PioneerStillHorizonScene;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _CameraDepthTexture_TexelSize;
            half4 _Tint;
            float _Phase, _Rhythm, _RefractionStrength;

            struct Interpolators
            {
                float4 position : SV_POSITION;
                float3 worldRadius : TEXCOORD0;
                float4 grab : TEXCOORD1;
                float4 screen : TEXCOORD2;
                float4 projectedCentre : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
            };

            Interpolators vert(appdata_base v)
            {
                Interpolators o;
                float4 centreClip = UnityObjectToClipPos(float3(0, 0, 0));
                o.position = UnityObjectToClipPos(v.vertex);
                o.grab = ComputeGrabScreenPos(o.position);
                o.screen = ComputeScreenPos(o.position);
                o.projectedCentre = float4(ComputeGrabScreenPos(centreClip).xy, ComputeScreenPos(centreClip).xy) / max(centreClip.w, .001);
                o.worldRadius = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                o.eyeDepth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            float depthInMetres(float raw)
            {
                float linearPerspective = LinearEyeDepth(raw);
                #if defined(UNITY_REVERSED_Z)
                    raw = 1.0 - raw;
                #endif
                return lerp(linearPerspective, lerp(_ProjectionParams.y, _ProjectionParams.z, raw), unity_OrthoParams.w);
            }

            // The four sources occupy directions on a tetrahedron. A camera orbit reveals
            // different sources, while the circular horizon depends only on ray impact.
            float infall(float3 tangent, float3 eye, float radius, float pixel, float3 source, float phase)
            {
                float p = frac(phase);
                float life = smoothstep(0, .15, p) * (1.0 - smoothstep(.78, 1, p));
                float3 bend = cross(source, float3(.13, .90, -.41));
                float3 direction = normalize(source + bend * ((.93 - radius) * 2.55 + .22 * p));
                float facing = dot(direction, eye);
                float3 projected = direction - facing * eye;
                float projectedLength = length(projected);
                float twist = .91 * (.92 - radius);
                float3 arc = projected * cos(twist) + cross(eye, projected) * sin(twist);
                float angularDistance = length(tangent - arc / max(projectedLength, .001));
                float headRadius = lerp(.98, .225, p * (.65 + .35 * p));
                float behindHead = radius - headRadius;
                float tail = smoothstep(-.032 - .48 * pixel, .012, behindHead) * (1.0 - smoothstep(.018, .25, behindHead));
                float width = lerp(.066, .026, saturate(behindHead/.24)) + .60 * pixel;
                float needle = exp2(-2.20 * angularDistance * angularDistance / (width*width));
                float head = 1.0 - smoothstep(.010, .037 + .45 * pixel, abs(behindHead));
                float intensity = (.59 * tail + .53 * head) * needle;
                return intensity * life * smoothstep(.24, .34, radius)
                    * smoothstep(.12, .54, projectedLength) * (.84 + .16 * facing);
            }

            half4 frag(Interpolators i) : SV_Target
            {
                float3 eye = unity_OrthoParams.w > .5 ? normalize(UNITY_MATRIX_V[2].xyz)
                    : normalize(_WorldSpaceCameraPos.xyz - unity_ObjectToWorld._m03_m13_m23 - i.worldRadius);
                float3 normal = normalize(i.worldRadius);
                float3 projected = normal - dot(normal, eye) * eye;
                float radius = length(projected);
                float3 tangent = projected / max(radius, .0001);
                float pixel = min(.115, fwidth(radius));

                float3 first = float3(.57735, .57735, .57735);
                float3 second = float3(-.57735, .57735, -.57735);
                float3 third = float3(.57735, -.57735, -.57735);
                float3 fourth = float3(-.57735, -.57735, .57735);
                float tide = .5 + .5 * dot(tangent, float3(-.52, .71, -.475));
                float edge = .769 + .008 * (tide - .5);
                float distanceToEdge = abs(radius - edge);
                float cone = 1.0 - smoothstep(edge + .003, edge + .051, radius);
                float lens = smoothstep(edge, edge + .054, radius) * (1.0 - smoothstep(.858, .994, radius));

                // Only displace an opaque-background sample when it is behind this
                // fragment. The uncovered edge blends with the live frame behind it.
                float refraction = 0;
                half3 warpedScene = 0;
                UNITY_BRANCH if (lens > .001 && _CameraDepthTexture_TexelSize.z > 4)
                {
                    float2 depthUV = i.screen.xy / i.screen.w;
                    float2 grabUV = i.grab.xy / i.grab.w;
                    float stretch = .24 * lens;
                    float2 warpedDepth = depthUV + (depthUV - i.projectedCentre.zw) * stretch;
                    float2 warpedGrab = grabUV + (grabUV - i.projectedCentre.xy) * stretch;
                    float depth = depthInMetres(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, saturate(warpedDepth)));
                    float insideFrame = step(0, min(min(warpedGrab.x, warpedGrab.y), min(1 - warpedGrab.x, 1 - warpedGrab.y)));
                    refraction = .67 * lens * insideFrame * smoothstep(.005, .07, depth - i.eyeDepth);
                    warpedScene = tex2D(_PioneerStillHorizonScene, saturate(warpedGrab)).rgb;
                    UNITY_BRANCH if (_RefractionStrength < 1)
                    {
                        half3 originalScene = tex2D(_PioneerStillHorizonScene, grabUV).rgb;
                        warpedScene = lerp(originalScene, warpedScene, saturate(_RefractionStrength));
                    }
                }

                half3 channel = _Tint.rgb;
                float depthFalloff = smoothstep(.06, edge, radius);
                float lip = smoothstep(.49, edge, radius);
                half3 ink = half3(.0015, .0025, .0062) + half3(.003, .008, .017) * depthFalloff
                    + channel * (.0015 + .027 * lip * lip * (.78 + .22 * tide));
                float veil = .072 * lens * (.40 + .60 * tide);
                float ringWidth = .015 + .51 * pixel;
                float photon = 1.0 - smoothstep(.20 * ringWidth, 1.70 * ringWidth, distanceToEdge);
                float glow = 1.0 - smoothstep(.008, .092 + .33 * pixel, distanceToEdge);
                float beat = .5 + .5 * cos(6.2831853 * _Rhythm * _Phase);
                beat *= beat;
                float phase = _Phase * 2;
                float light = max(max(infall(tangent, eye, radius, pixel, first, phase + .03),
                                      infall(tangent, eye, radius, pixel, second, phase + .30)),
                                  max(infall(tangent, eye, radius, pixel, third, phase + .54),
                                      infall(tangent, eye, radius, pixel, fourth, phase + .77)));

                float extra = max(infall(tangent, eye, radius, pixel, normalize(float3(.18,-.95,.28)), phase + .14),
                                  infall(tangent, eye, radius, pixel, normalize(float3(-.24,.96,-.19)), phase + .65));
                light = max(light,.76 * extra);
                float alpha = refraction;
                half3 color = refraction * warpedScene;
                color = lerp(color, channel * .23, veil);
                alpha = lerp(alpha, 1, veil);
                color = lerp(color, ink, cone);
                alpha = lerp(alpha, 1, cone);
                half3 edgeColor = lerp(channel, half3(.86, .94, 1), .14);
                float rim = saturate(photon * (.64 + .19 * tide + .15 * beat));
                color += channel * (.095 * glow * glow);
                color = lerp(color, edgeColor, rim);
                alpha = max(alpha, rim);
                float stroke = saturate(1.13 * light);
                color = lerp(color, lerp(edgeColor,half3(.85,.91,.94),.10), stroke);
                alpha = lerp(alpha, 1, stroke);
                return half4(color, alpha);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma vertex castVert
            #pragma fragment castFrag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct Caster
            {
                V2F_SHADOW_CASTER;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };
            Caster castVert(appdata_base v)
            {
                Caster o;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 castFrag(Caster i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 l = normalize(UnityWorldSpaceLightDir(i.world));
                float r = length(n - dot(n,l) * l);
                float coverage = .44 * (1 - smoothstep(.37,.84,r));
                float noise = frac(dot(floor(i.pos.xy),float2(.7548777,.5698403)));
                clip(coverage - max(.001,noise));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback Off
}
