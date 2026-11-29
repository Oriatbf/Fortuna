// 다크판타지 원화 느낌 3D 셰이더 (URP Forward / Forward+). 벽·바닥·기둥·종 같은 3D 메시용.
//  - 팔레트: 텍스처는 밝기(무늬)만 쓰고, 머티리얼마다 정한 4색(어둠 → 그림자 → 기본 → 밝음)으로 다시 칠함. 단계로 끊어서 평평한 면 색
//  - 셀 명암: 빛은 켜짐/꺼짐 두 단계 (+ 그림자, SSAO는 한 단계 어둡게)
//  - 모서리: 블록 모서리에 검붉은 이음새 선, 윗면 테두리에 밝은 테(베벨)
//  - 외곽선: 한 겹 크게 부풀린 뒷면을 검붉게 (블록은 모서리 점을 세 축으로 밀어 틈 없이)
//  - 균열: 월드 좌표 셀 노이즈의 경계를 금으로. 일부 구역의 금과 이음새는 용암처럼 빛나고(HDR → 블룸) 천천히 맥동
//  - 발광 맵: 텍스처로 그린 룬·눈 같은 부분을 조명과 상관없이 빛나게 (기본은 검정 = 없음)
// 노이즈는 전부 절차적 (텍스처 없음), 월드 좌표라 타일을 이어 붙여도 금이 이어짐
Shader "Fortuna/Dark Fantasy Toon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (brightness pattern)", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5

        [Header(Palette)]
        _PaletteDark ("Palette 0 Dark", Color) = (0.07, 0.02, 0.03, 1)
        _PaletteShadow ("Palette 1 Shadow", Color) = (0.30, 0.07, 0.07, 1)
        _PaletteBase ("Palette 2 Base", Color) = (0.55, 0.13, 0.12, 1)
        _PaletteLight ("Palette 3 Light", Color) = (0.74, 0.21, 0.18, 1)
        _Bands ("Tone Steps", Range(1, 6)) = 3
        _TexBlack ("Texture Black Point", Range(0, 1)) = 0.12
        _TexWhite ("Texture White Point", Range(0, 1)) = 0.7
        _TexWeight ("Texture Pattern vs Light", Range(0, 1)) = 0.55
        _TileVariation ("Per Object Tone Variation", Range(0, 0.5)) = 0.12
        _PaletteMix ("Palette Recolor (0 = keep texture colors)", Range(0, 1)) = 1
        _TexShadow ("Texture Mode Shadow Darkness", Range(0, 1)) = 0.55

        [Header(Cel Light)]
        _ShadowStep ("Shadow Step (N dot L)", Range(-1, 1)) = 0.1
        _AOStrength ("SSAO Darkening", Range(0, 1)) = 0.5
        _AdditionalLights ("Additional Light Glow", Range(0, 3)) = 1

        [Header(Block Edges)]
        _BoxCenter ("Block Center (object space)", Vector) = (0, 0.75, 0, 0)
        _BoxHalfSize ("Block Half Size (object space)", Vector) = (0.5, 0.75, 0.5, 0)
        _SeamWidth ("Dark Seam Width", Range(0, 0.2)) = 0.035
        _BevelWidth ("Top Bevel Width", Range(0, 0.3)) = 0.09
        _BevelColor ("Top Bevel Color", Color) = (0.88, 0.33, 0.27, 1)

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.05, 0.015, 0.025, 1)
        _OutlineWidth ("Outline Width (world units)", Range(0, 0.15)) = 0.035
        _OutlineBox ("Outline Block Mode (0 round, 1 block)", Range(0, 1)) = 1

        [Header(Cracks)]
        _CrackScale ("Crack Scale", Float) = 1.4
        _CrackAmount ("Crack Amount", Range(0, 1)) = 0.35
        _CrackWidth ("Crack Width", Range(0.005, 0.15)) = 0.03
        _CrackBreakup ("Crack Breakup (short pieces)", Range(0, 1)) = 0.55
        _CrackColor ("Crack Color", Color) = (0.04, 0.01, 0.02, 1)

        [Header(Lava)]
        _LavaAmount ("Glowing Crack Amount", Range(0, 1)) = 0.15
        [HDR] _LavaCore ("Lava Core", Color) = (3.2, 0.9, 0.2, 1)
        [HDR] _LavaGlow ("Lava Glow", Color) = (2.0, 0.18, 0.04, 1)
        _GlowWidth ("Glow Spread", Range(0, 0.4)) = 0.1
        _SeamLava ("Glowing Seams", Range(0, 1)) = 0.3
        _LavaPulse ("Pulse Speed", Range(0, 5)) = 1.2

        [Header(Emission)]
        _EmissionMap ("Emission Map (glowing runes, eyes)", 2D) = "black" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _PaletteDark, _PaletteShadow, _PaletteBase, _PaletteLight;
            half _Bands, _TexBlack, _TexWhite, _TexWeight, _TileVariation, _PaletteMix, _TexShadow;
            half _ShadowStep, _AOStrength, _AdditionalLights;
            float4 _BoxCenter, _BoxHalfSize;
            half _SeamWidth, _BevelWidth;
            half4 _BevelColor;
            half4 _OutlineColor;
            float _OutlineWidth;
            half _OutlineBox;
            float _CrackScale;
            half _CrackAmount, _CrackWidth, _CrackBreakup;
            half4 _CrackColor;
            half _LavaAmount;
            half4 _LavaCore, _LavaGlow;
            half _GlowWidth, _SeamLava, _LavaPulse;
            half4 _EmissionColor;
        CBUFFER_END

        void ClipAlpha(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
            #endif
        }
        ENDHLSL

        // ─────────────────────────────── 면 색 ───────────────────────────────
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

            // ── 절차적 노이즈 ──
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
                return lerp(lerp(lerp(Hash31(i), Hash31(i + float3(1, 0, 0)), u.x),
                                 lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), u.x), u.y),
                            lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), u.x),
                                 lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), u.x), u.y), u.z);
            }

            float Fbm3(float3 p) // 3옥타브, 0~1
            {
                return (ValueNoise(p) * 0.5 + ValueNoise(p * 2.03 + 11.7) * 0.25 + ValueNoise(p * 4.1 + 23.1) * 0.125) / 0.875;
            }

            // x = 가장 가까운 점까지, y = 두 번째. y - x가 작으면 셀 경계 = 금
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

            // 0~1 톤 → 단계로 끊은 4색 팔레트 (단계 경계는 1픽셀만 부드럽게)
            half3 Palette(half t)
            {
                half x = t * _Bands;
                half w = fwidth(x) * 0.75 + 1e-4;
                half q = saturate((floor(x) + smoothstep(0.5 - w, 0.5 + w, frac(x))) / _Bands);
                half s = q * 3.0;
                half3 c = lerp(_PaletteDark.rgb, _PaletteShadow.rgb, saturate(s));
                c = lerp(c, _PaletteBase.rgb, saturate(s - 1.0));
                return lerp(c, _PaletteLight.rgb, saturate(s - 2.0));
            }

            half Band(half value, half threshold, half aa) // 계단 (경계만 살짝 부드럽게)
            {
                return smoothstep(threshold - aa, threshold + aa, value);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                ClipAlpha(i.uv);

                float3 posWS = i.positionWS;
                half3 N = normalize(i.normalWS);

                // 톤 = 텍스처 무늬(밝기) + 셀 명암
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half texT = saturate((dot(tex, half3(0.299, 0.587, 0.114)) - _TexBlack) / max(_TexWhite - _TexBlack, 1e-3));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(posWS), posWS, half4(1, 1, 1, 1), true, false);
                half ndl = dot(N, mainLight.direction);
                half cel = Band(ndl, _ShadowStep, fwidth(ndl) + 1e-4) * smoothstep(0.35, 0.65, mainLight.shadowAttenuation);

                half t = texT * _TexWeight + cel * (1.0 - _TexWeight);
                float3 objPos = GetObjectToWorldMatrix()._m03_m13_m23;      // 오브젝트(타일, 블록)마다 톤이 조금씩 다름
                t += (Hash31(objPos * 1.37 + 0.5) - 0.5) * 2.0 * _TileVariation;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                    t -= (1.0 - ao.indirectAmbientOcclusion) * _AOStrength;
                #endif
                half3 col = Palette(saturate(t));
                // 텍스처 색 유지 (원화를 잘라 쓴 깔개 등): 색은 그대로, 셀 명암(+SSAO)만 두 단계로
                half texLight = lerp(_TexShadow, 1.0, cel);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    texLight *= lerp(1.0, ao.indirectAmbientOcclusion, _AOStrength);
                #endif
                col = lerp(tex * texLight, col, _PaletteMix);

                // 블록 모서리: 지금 면 위에서 가장 가까운 모서리까지 거리 (면까지 거리 3개 중 두 번째로 작은 값)
                float3 q = _BoxHalfSize.xyz - abs(i.positionOS - _BoxCenter.xyz);
                float qMin = min(q.x, min(q.y, q.z)), qMax = max(q.x, max(q.y, q.z));
                float edgeDist = q.x + q.y + q.z - qMin - qMax;
                float aaE = fwidth(edgeDist) + 1e-5;
                half seam = (1.0 - Band(edgeDist, _SeamWidth, aaE)) * step(1e-4, _SeamWidth);
                half bevel = (1.0 - Band(edgeDist, _SeamWidth + _BevelWidth, aaE)) * (1.0 - seam)
                           * step(0.5, N.y) * step(1e-4, _BevelWidth);       // 윗면 테두리만
                col = lerp(col, _BevelColor.rgb * lerp(0.55, 1.0, cel), bevel);
                col = lerp(col, _PaletteDark.rgb, seam);

                // 균열: 비튼 셀 노이즈의 경계. 일부 구역에만
                float3 warp = float3(Fbm3(posWS * 0.8), Fbm3(posWS * 0.8 + 7.3), Fbm3(posWS * 0.8 + 13.1)) - 0.5;
                float2 vor = Voronoi(posWS * _CrackScale + warp * 1.2);
                float edge = vor.y - vor.x;
                float aaC = fwidth(edge) + 1e-4;
                half region = Fbm3(posWS * 0.35 + 3.1);
                half presence = smoothstep(1.0 - _CrackAmount - 0.06, 1.0 - _CrackAmount + 0.06, region);
                presence *= smoothstep(_CrackBreakup - 0.08, _CrackBreakup + 0.08, Fbm3(posWS * 2.6 + 9.0) + 0.3); // 그물이 아니라 짧게 끊긴 금
                half crack = (1.0 - Band(edge, _CrackWidth, aaC)) * presence;

                // 용암: 빛나는 구역의 금 + 이음새 일부. 가운데는 노랗게 뜨겁고 주변 돌은 붉게 물듦
                half lava = smoothstep(1.0 - _LavaAmount - 0.04, 1.0 - _LavaAmount + 0.04, Fbm3(posWS * 0.5 + 17.0));
                half pulse = 0.75 + 0.25 * sin(_Time.y * _LavaPulse + region * 12.0);
                half core = (1.0 - Band(edge, _CrackWidth * 0.45, aaC)) * presence * lava;
                half halo = (1.0 - smoothstep(0.0, _GlowWidth, edge)) * presence * lava;
                half seamGlow = seam * smoothstep(1.0 - _SeamLava - 0.04, 1.0 - _SeamLava + 0.04, Fbm3(posWS * 0.9 + 41.0));

                col = lerp(col, _CrackColor.rgb, crack * (1.0 - 0.4 * lava));
                half3 emission = (_LavaCore.rgb * core + _LavaGlow.rgb * (halo * halo * 0.5 + seamGlow * 0.6)) * pulse;
                emission += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb; // 빛나는 룬, 눈 (조명과 상관없이)

                // 추가 라이트(공 빛, 횃불 등): 두 단계로 끊은 빛 웅덩이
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
                        half a = l.distanceAttenuation * l.shadowAttenuation * saturate(dot(N, l.direction));
                        glow += l.color * (Band(a, 0.06, 0.01) * 0.5 + Band(a, 0.3, 0.02) * 0.5);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light l = GetAdditionalLight(lightIndex, posWS, half4(1, 1, 1, 1), true);
                        half a = l.distanceAttenuation * l.shadowAttenuation * saturate(dot(N, l.direction));
                        glow += l.color * (Band(a, 0.06, 0.01) * 0.5 + Band(a, 0.3, 0.02) * 0.5);
                    LIGHT_LOOP_END
                    col += glow * _PaletteLight.rgb * _AdditionalLights;
                #endif

                return half4(col + emission, 1.0);
            }
            ENDHLSL
        }

        // ─────────────────────────────── 외곽선 (부풀린 뒷면) ───────────────────────────────
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OutlineVert
            #pragma fragment OutlineFrag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct OutlineAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct OutlineVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            OutlineVaryings OutlineVert(OutlineAttributes v)
            {
                OutlineVaryings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // 블록: 모서리 점을 세 축 모두 바깥으로 밀어 틈 없이 한 겹 큰 상자. 둥근 메시(기둥, 종): 법선 방향
                float3 dirOS = lerp(normalize(v.normalOS), sign(v.positionOS.xyz - _BoxCenter.xyz), _OutlineBox);
                float4x4 m = GetObjectToWorldMatrix();
                float3 scale = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22));
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz + dirOS * _OutlineWidth / max(scale, 1e-4)); // 두께는 월드 단위
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 OutlineFrag(OutlineVaryings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(i.uv);
                return half4(_OutlineColor.rgb, 1.0);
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

        // ─────────────────────────────── 깊이 ───────────────────────────────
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
