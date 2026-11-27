// 수채화 느낌 3D 셰이더 (URP Forward / Forward+). 벽·바닥·기둥·종 같은 3D 메시용.
// 노이즈는 전부 월드 좌표 절차적 노이즈 (텍스처 없음) → 타일을 이어 붙여도 물감 얼룩이 끊기지 않고, 카메라가 움직여도 종이가 미끄러지지 않음.
//
// 한 픽셀에서 일어나는 일 (순서대로):
//  1. 젖은 물감 흐름: 월드 좌표를 fbm으로 비틂(도메인 워프). 아래 모든 효과가 이 비틀린 좌표를 씀
//  2. 그림: 텍스처를 흐름 방향으로 살짝 밀고(일렁임) 주변을 섞음(번짐). 안료마다 색조가 조금씩 다르고 채도 올림
//  3. 빛/그림자 물감: 빛이 닿는 곳은 물을 많이 탄 옅은 물감, 그림자는 차가운 색(ShadowTint)으로 진하게.
//     경계는 노이즈로 흐트러져 번지고, 경계선을 따라 물감이 고여 진한 테두리(wet edge)가 생김
//  4. 물감 농도(density): 고르지 않은 칠 + 실루엣/블록 모서리/구석(SSAO)에 고임 + 꽃무늬 번짐(backrun) + 안료 알갱이 + 마른 붓 자국
//  5. 종이에 칠하기: 종이색 × 물감색^농도 (농도가 높을수록 어둡고 진함, 낮으면 종이가 비침)
//  6. 추가 라이트(공 빛 등): 물을 떨어뜨린 듯 밝게 번지는 색
Shader "Fortuna/Watercolor Lit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5

        [Header(Paper)]
        _PaperColor ("Paper Color", Color) = (0.98, 0.96, 0.91, 1)
        _PaperScale ("Paper Grain Scale", Float) = 7
        _PaperStrength ("Paper Grain Strength", Range(0, 1)) = 0.45

        [Header(Wash and Light)]
        _ShadowTint ("Shadow Pigment Tint", Color) = (0.52, 0.56, 0.92, 1)
        _LitDilution ("Lit Dilution (paper shows through)", Range(0, 1)) = 0.5
        _Threshold ("Light Shadow Threshold", Range(0, 1)) = 0.42
        _Softness ("Wash Softness", Range(0.001, 0.5)) = 0.1
        _BleedNoise ("Wet Bleed Distortion", Range(0, 1)) = 0.3
        _WashScale ("Uneven Wash Scale", Float) = 0.55
        _WashStrength ("Uneven Wash Strength", Range(0, 1)) = 0.5
        _FlowScale ("Wet Flow Scale", Float) = 1.3
        _Flow ("Wet Flow Speed", Range(0, 1)) = 0.03

        [Header(Edges)]
        _WetEdge ("Wet Edge Darkening", Range(0, 2)) = 1.1
        _WetEdgeWidth ("Wet Edge Width", Range(0.005, 0.3)) = 0.06
        _RimDarken ("Silhouette Pooling", Range(0, 2)) = 0.6
        _BoxEdge ("Block Edge Pooling", Range(0, 2)) = 0.7
        _BoxCenter ("Block Center (object space)", Vector) = (0, 0.75, 0, 0)
        _BoxHalfSize ("Block Half Size (object space)", Vector) = (0.5, 0.75, 0.5, 0)
        _BoxEdgeWidth ("Block Edge Width", Range(0.01, 0.5)) = 0.1
        _AOPooling ("Pigment Pooling in Corners (SSAO)", Range(0, 2)) = 0.8

        [Header(Pigment)]
        _Saturation ("Saturation", Range(0, 2)) = 1.1
        _HueVariance ("Pigment Hue Variance", Range(0, 0.2)) = 0.08
        _TexWobble ("Texture Wobble (texels)", Range(0, 3)) = 0.6
        _TexBleed ("Texture Bleed", Range(0, 1)) = 0.4
        _Granulation ("Granulation", Range(0, 1)) = 0.55
        _GranScale ("Granulation Scale", Float) = 34
        _Blooms ("Backrun Blooms", Range(0, 1.5)) = 0.8
        _BloomScale ("Bloom Scale", Float) = 0.8
        _DryBrush ("Dry Brush Gaps", Range(0, 1)) = 0.35

        [Header(Additional Lights)]
        _AdditionalLights ("Additional Light Wash", Range(0, 3)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseMap_TexelSize;
            half4 _BaseColor;
            half _Cutoff;
            half4 _PaperColor;
            float _PaperScale;
            half _PaperStrength;
            half4 _ShadowTint;
            half _LitDilution, _Threshold, _Softness, _BleedNoise;
            float _WashScale;
            half _WashStrength;
            float _FlowScale, _Flow;
            half _WetEdge, _WetEdgeWidth, _RimDarken, _BoxEdge;
            float4 _BoxCenter, _BoxHalfSize;
            half _BoxEdgeWidth, _AOPooling;
            half _Saturation, _HueVariance, _TexWobble, _TexBleed, _Granulation;
            float _GranScale;
            half _Blooms;
            float _BloomScale;
            half _DryBrush, _AdditionalLights;
        CBUFFER_END

        void ClipAlpha(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
            #endif
        }
        ENDHLSL

        // ─────────────────────────────── 화면에 그리기 ───────────────────────────────
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            // ── 절차적 노이즈 (텍스처 없이) ──
            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i), n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0)), n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1)), n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1)), n111 = Hash31(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y),
                            lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y), u.z);
            }

            // 0~1 근처. 옥타브마다 좌표를 돌려서 격자 무늬가 안 보이게
            float Fbm(float3 p)
            {
                const float3x3 rot = float3x3(0.00, 0.80, 0.60, -0.80, 0.36, -0.48, -0.60, -0.48, 0.64);
                float a = 0.5, s = 0.0;
                [unroll] for (int o = 0; o < 5; o++)
                {
                    s += a * ValueNoise(p);
                    p = mul(rot, p) * 2.03 + 11.7;
                    a *= 0.5;
                }
                return s / 0.96875;
            }

            // 셀 노이즈: x = 가장 가까운 점까지, y = 두 번째. y - x가 작으면 셀 경계 (꽃무늬 번짐 테두리)
            float2 Voronoi(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                float f1 = 8.0, f2 = 8.0;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z);
                    float d = length(g + Hash33(i + g) - f);
                    if (d < f1) { f2 = f1; f1 = d; }
                    else if (d < f2) f2 = d;
                }
                return float2(f1, f2);
            }

            // 회색축 (1,1,1) 둘레로 색상 회전 (안료마다 색조가 조금씩 다름)
            half3 HueShift(half3 c, half angle)
            {
                const half3 k = half3(0.57735, 0.57735, 0.57735);
                half ca = cos(angle), sa = sin(angle);
                return c * ca + cross(k, c) * sa + k * dot(k, c) * (1.0 - ca);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                ClipAlpha(i.uv); // 모양은 일렁이지 않게 원래 UV로 자름 (그림자와 맞음)

                float3 posWS = i.positionWS;
                half3 N = normalize(i.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(posWS);
                float flowT = _Time.y * _Flow;

                // 1. 젖은 물감 흐름 (도메인 워프)
                float3 fp = posWS * _FlowScale;
                float3 warp = float3(Fbm(fp + float3(0.0, flowT, 0.0)),
                                     Fbm(fp + float3(5.2, 1.3 - flowT, 2.8)),
                                     Fbm(fp + float3(-3.1, 7.7, flowT))) * 2.0 - 1.0;
                float3 P = posWS + warp * 0.35;

                // 2. 그림: 흐름 방향으로 일렁이고 주변 텍셀과 번짐
                float2 texel = _BaseMap_TexelSize.xy;
                float2 uv = i.uv + warp.xy * texel * _TexWobble;
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                float2 bd = normalize(warp.xy + 1e-4) * texel * max(_TexWobble, 0.5);
                float2 bp = float2(-bd.y, bd.x);
                half3 bleed = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + bd).rgb + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - bd).rgb
                             + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + bp).rgb + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - bp).rgb) * 0.25;
                half3 albedo = lerp(baseCol, bleed, _TexBleed) * _BaseColor.rgb;

                float pigmentNoise = Fbm(P * 0.45 + 31.0);
                albedo = saturate(HueShift(albedo, (pigmentNoise - 0.5) * _HueVariance * TWO_PI));
                half luma = dot(albedo, half3(0.299, 0.587, 0.114));
                albedo = saturate(lerp(luma.xxx, albedo, _Saturation));

                // 3. 빛/그림자 물감
                float4 shadowCoord = TransformWorldToShadowCoord(posWS);
                Light mainLight = GetMainLight(shadowCoord, posWS, half4(1, 1, 1, 1), true, false);
                half ndl = dot(N, mainLight.direction);
                half lightAmt = saturate(ndl * 0.6 + 0.4) * mainLight.shadowAttenuation;
                float wash = Fbm(P * _WashScale + 3.7);
                lightAmt += (Fbm(P * _WashScale * 2.3 + warp) - 0.5) * _BleedNoise; // 경계가 번져서 흐트러짐
                half shade = 1.0 - smoothstep(_Threshold - _Softness, _Threshold + _Softness, lightAmt); // 1 = 그림자
                half edgeX = (lightAmt - _Threshold) / _WetEdgeWidth;
                half wetEdge = exp(-edgeX * edgeX) * (0.5 + 0.5 * shade); // 경계선에 물감이 고임 (그림자 쪽이 더)

                // 4. 물감 농도
                half density = lerp(1.0 - _LitDilution, 0.9, shade); // 그림자도 탁하지 않게 1 아래
                density *= 1.0 + (wash - 0.5) * 2.0 * _WashStrength;          // 고르지 않은 칠
                density += wetEdge * _WetEdge * 0.6;

                half fresnel = 1.0 - saturate(dot(N, V));
                density += smoothstep(0.55, 1.0, fresnel) * _RimDarken * 0.6;  // 실루엣에 고임

                // 블록 모서리: 지금 면 위에서 가장 가까운 모서리까지 거리 (면까지 거리 3개 중 두 번째로 작은 값)
                float3 q = _BoxHalfSize.xyz - abs(i.positionOS - _BoxCenter.xyz);
                float qMin = min(q.x, min(q.y, q.z)), qMax = max(q.x, max(q.y, q.z));
                float edgeDist = q.x + q.y + q.z - qMin - qMax;
                edgeDist += (Fbm(P * 4.0) - 0.5) * _BoxEdgeWidth;              // 자로 그은 듯 곧지 않게
                density += (1.0 - smoothstep(0.0, _BoxEdgeWidth, edgeDist)) * _BoxEdge * (0.5 + 0.8 * wash);

                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    density += (1.0 - ao.indirectAmbientOcclusion) * _AOPooling;  // 구석에 고임
                #endif

                float2 vor = Voronoi(P * _BloomScale + warp * 0.6);
                half ring = 1.0 - smoothstep(0.0, 0.09, vor.y - vor.x);
                density += ring * _Blooms * 0.35 * (0.4 + shade);              // 꽃무늬 번짐: 젖은(어두운) 곳일수록

                float gran = ValueNoise(P * _GranScale) * 0.6 + ValueNoise(P * _GranScale * 2.7 + 3.1) * 0.4;
                density *= 1.0 + (gran - 0.5) * 2.0 * _Granulation * saturate(density); // 안료 알갱이: 진한 곳일수록

                // 마른 붓: 붓이 마른 구역(큰 얼룩)에서만, x 방향으로 길쭉한 결을 따라 종이가 점점이 드러남 (밝은 곳일수록)
                half dryZone = smoothstep(0.55, 0.7, Fbm(P * 0.9 + 7.7));
                half streak = ValueNoise(P * float3(2.5, 16.0, 16.0)) * 0.65 + ValueNoise(P * float3(5.0, 40.0, 40.0)) * 0.35;
                half dry = dryZone * smoothstep(0.58, 0.66, streak) * (1.0 - shade) * _DryBrush;
                density *= 1.0 - dry;

                // 5. 종이에 칠하기
                half3 ambient = SampleSH(N);
                half3 pigLit = albedo * lerp(half3(1, 1, 1), mainLight.color, 0.35);
                half3 pigShadow = albedo * _ShadowTint.rgb * (0.85 + 0.4 * ambient); // 차가운 색을 한 겹 덧칠한(글레이즈) 느낌
                half3 pigment = lerp(pigLit, pigShadow, shade);

                float paper = Fbm(float3(posWS.x * _PaperScale, posWS.y * _PaperScale * 0.55, posWS.z * _PaperScale)); // 결이 한쪽으로 긴 종이
                half3 paperCol = _PaperColor.rgb * (1.0 + (paper - 0.6) * _PaperStrength * 0.5);
                half3 col = paperCol * pow(saturate(pigment) + 1e-3, max(density, 0.05));

                // 6. 추가 라이트: 물을 떨어뜨린 듯 밝게 번짐
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = posWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    half3 glow = 0;
                    uint lightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    {
                        Light l = GetAdditionalLight(li, posWS, half4(1, 1, 1, 1), true);
                        glow += l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(N, l.direction) * 0.5 + 0.5));
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light l = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1), true);
                        glow += l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(N, l.direction) * 0.5 + 0.5));
                    LIGHT_LOOP_END
                    col += glow * (albedo + 0.12) * _AdditionalLights * (0.7 + 0.6 * wash);
                #endif

                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // ─────────────────────────────── 그림자 ───────────────────────────────
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVaryings ShadowVert(ShadowAttributes v)
            {
                ShadowVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(ShadowVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(i.uv);
                return 0;
            }
            ENDHLSL
        }

        // ─────────────────────────────── 깊이 (깊이 프리패스) ───────────────────────────────
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(DepthAttributes v)
            {
                DepthVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half DepthFrag(DepthVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // ─────────────────────────────── 깊이 + 법선 (SSAO가 씀) ───────────────────────────────
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            NormalsVaryings NormalsVert(NormalsAttributes v)
            {
                NormalsVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 NormalsFrag(NormalsVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(i.uv);
                return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
