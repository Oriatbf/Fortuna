// 맵 아래 깊은 곳에 까는 심연 배경 (URP, 조명 없음). 큰 판 하나에 씀
//  - 판 하나지만 카메라 시선을 따라 더 깊은/높은 곳의 점을 계산해서, 층마다 시차가 생김 (용암 강은 판보다 깊이, 불씨는 판보다 위)
//  - 안개: 도메인 워프 노이즈 두 겹이 천천히 흐름. 깊은 안개는 아래 용암 빛을 받아 붉게 물듦
//  - 용암 강: 셀 노이즈 경계가 깊은 곳에서 희미하게 빛나고(HDR → 블룸) 천천히 맥동, 안개가 가림
//  - 불씨: 높이가 다른 세 층에 흩어진 작은 불꽃이 떠다니며 깜빡임
// 노이즈는 전부 절차적 (텍스처 없음), 월드 좌표라 판을 키우거나 옮겨도 무늬가 이어짐
Shader "Fortuna/Abyss"
{
    Properties
    {
        [Header(Void)]
        _VoidColor ("Void (deepest)", Color) = (0.012, 0.005, 0.012, 1)
        _MistColor ("Deep Mist", Color) = (0.10, 0.03, 0.05, 1)
        _MistLight ("Near Mist", Color) = (0.20, 0.07, 0.09, 1)
        _MistScale ("Mist Scale", Float) = 0.05
        _MistSpeed ("Mist Drift Speed", Float) = 1
        _MistAmount ("Mist Amount", Range(0, 1)) = 0.7
        _MistDepth ("Deep Mist Depth (below plane)", Float) = 12

        [Header(Lava Rivers)]
        _LavaDepth ("Lava Depth (below plane)", Float) = 30
        _LavaScale ("Lava Crack Scale", Float) = 0.06
        _LavaWidth ("Lava Glow Width", Range(0.01, 0.5)) = 0.12
        _LavaAmount ("Lava Amount", Range(0, 1)) = 0.3
        [HDR] _LavaColor ("Lava Glow", Color) = (1.8, 0.3, 0.05, 1)
        _LavaPulse ("Lava Pulse Speed", Float) = 0.6
        _LavaMistLight ("Lava Lights Mist", Range(0, 1)) = 0.35

        [Header(Embers)]
        [HDR] _EmberColor ("Ember", Color) = (4.0, 1.1, 0.25, 1)
        _EmberCell ("Ember Spacing", Float) = 3
        _EmberDensity ("Ember Density", Range(0, 1)) = 0.22
        _EmberSize ("Ember Size", Float) = 0.09
        _EmberHeight ("Ember Max Height (above plane)", Float) = 20
        _EmberSpeed ("Ember Speed", Float) = 1
    }

    SubShader
    {
        // 불투명 중 맨 마지막: 바닥에 가려진 부분은 깊이 테스트로 바로 버려짐
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest+49" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _VoidColor, _MistColor, _MistLight;
            float _MistScale, _MistSpeed, _MistDepth;
            half _MistAmount;
            float _LavaDepth, _LavaScale, _LavaPulse;
            half _LavaWidth, _LavaAmount, _LavaMistLight;
            half4 _LavaColor;
            half4 _EmberColor;
            float _EmberCell, _EmberSize, _EmberHeight, _EmberSpeed;
            half _EmberDensity;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_TRANSFER_INSTANCE_ID(v, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            return o;
        }
        ENDHLSL

        // ─────────────────────────────── 색 ───────────────────────────────
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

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

            // x = 가장 가까운 점까지, y = 두 번째. y - x가 작으면 셀 경계
            float2 Voronoi(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float f1 = 8.0, f2 = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float d = length(g + Hash33(float3(i + g, 0.0)).xy - f);
                    if (d < f1) { f2 = f1; f1 = d; }
                    else if (d < f2) f2 = d;
                }
                return float2(f1, f2);
            }

            // 흐르는 안개 (0~1). 노이즈로 좌표를 한 번 비틀어서 연기처럼 휘어짐
            float Mist(float2 p, float seed, float t)
            {
                float2 q = p * _MistScale;
                float z = t * 0.04 * _MistSpeed + seed;
                float2 w = float2(Fbm3(float3(q, z)), Fbm3(float3(q + 5.2, z + 1.3)));
                return Fbm3(float3(q * 1.7 + w * 2.2 + float2(t * 0.03 * _MistSpeed, 0.0), seed * 1.7));
            }

            // 불씨 한 층: 칸마다 확률로 하나씩, 정해진 방향으로 떠가며 생겨났다 사라짐
            float Embers(float2 p, float seed, float t)
            {
                float2 cell = floor(p / _EmberCell);
                float aa = length(fwidth(p)) + 1e-4; // 반복문 밖에서: 분기 안의 fwidth는 값이 깨져서 줄무늬가 생김
                float acc = 0.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 c = cell + float2(x, y);
                    float3 h = Hash33(float3(c, seed));
                    if (h.z > _EmberDensity) continue;

                    float life = frac(t * _EmberSpeed * (0.08 + 0.06 * h.x) + h.y); // 0 → 1 한 번의 생애
                    float ang = h.x * 6.2832;
                    float2 center = (c + 0.2 + 0.6 * h.xy) * _EmberCell
                                  + float2(cos(ang), sin(ang)) * (life * _EmberCell * 0.8)        // 떠가기 (이웃 칸까지만)
                                  + sin(float2(t * 1.3 + h.y * 9.0, t * 1.7 + h.x * 7.0)) * 0.12; // 흔들림
                    float d = length(p - center);

                    float fade = sin(life * 3.14159);
                    fade *= fade;
                    float flicker = 0.65 + 0.35 * sin(t * 11.0 + h.y * 40.0);
                    float size = _EmberSize * (0.6 + 0.8 * h.y);
                    float core = 1.0 - smoothstep(size - aa, size + aa, d);
                    float halo = exp(-d * d / (size * size * 9.0)) * 0.3;
                    acc += (core + halo) * fade * flicker;
                }
                return acc;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y;

                // 카메라 시선이 판에 닿은 점에서, 시선을 따라 depth만큼 더 내려간(음수면 올라온) 점의 바닥 좌표
                float3 ray = normalize(i.positionWS - _WorldSpaceCameraPos);
                float k = 1.0 / max(-ray.y, 0.05);
                float2 P = i.positionWS.xz;
                #define LAYER(depth) (P + ray.xz * (k * (depth)))

                // ── 용암 강 (가장 깊은 곳) ──
                float2 lp = LAYER(_LavaDepth);
                float2 lq = lp * _LavaScale;
                lq += (float2(Fbm3(float3(lq * 0.7, t * 0.02)), Fbm3(float3(lq * 0.7 + 3.7, t * 0.02))) - 0.5) * 1.6;
                float2 vor = Voronoi(lq);
                float edge = vor.y - vor.x;
                float region = smoothstep(0.62 - _LavaAmount * 0.5, 0.78 - _LavaAmount * 0.5, Fbm3(float3(lp * 0.015, 3.1)));
                float pulse = 0.7 + 0.3 * sin(t * _LavaPulse + Fbm3(float3(lp * 0.03, 7.0)) * 12.0);
                float lavaWide = (1.0 - smoothstep(0.0, _LavaWidth * 1.5, edge)) * region;
                float lavaCore = (1.0 - smoothstep(0.0, _LavaWidth * 0.25, edge)) * region;
                float lava = (lavaWide * 0.1 + lavaCore * 0.9) * pulse;

                // ── 안개 두 겹 ──
                float mDeep = smoothstep(0.35, 0.85, Mist(LAYER(_MistDepth), 0.0, t)) * _MistAmount;
                float mNear = smoothstep(0.5, 0.95, Mist(P, 7.0, t)) * _MistAmount;

                half3 col = _VoidColor.rgb;
                col += _LavaColor.rgb * lava * (1.0 - mDeep * 0.9) * (1.0 - mNear * 0.7);   // 안개가 용암 빛을 가림
                col = lerp(col, _MistColor.rgb + _LavaColor.rgb * lavaWide * pulse * _LavaMistLight * 0.25, mDeep * 0.85); // 아래서 비친 안개
                col = lerp(col, _MistLight.rgb, mNear * 0.5);

                // ── 불씨 세 층 (판보다 위, 높을수록 카메라에 가까워 시차가 큼) ──
                float e = Embers(LAYER(-_EmberHeight * 0.25), 1.0, t)
                        + Embers(LAYER(-_EmberHeight * 0.6), 2.0, t)
                        + Embers(LAYER(-_EmberHeight), 3.0, t);
                col += _EmberColor.rgb * e;

                return half4(col, 1.0);
                #undef LAYER
            }
            ENDHLSL
        }

        // ─────────────────────────────── 깊이 (깊이 프리패스/프라이밍용) ───────────────────────────────
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            half DepthFrag(Varyings i) : SV_Target
            {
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

            half4 NormalsFrag(Varyings i) : SV_Target
            {
                return half4(PackNormalWSToTexture(normalize(i.normalWS)), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
