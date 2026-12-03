// 상태이상에 걸린 적 몸 위에 겹쳐 그리는 효과 (StatusVisuals가 몸 그림을 그대로 따라 그리는 겹침 스프라이트에 씀)
//  - 몸 그림의 알파를 모양 틀로 써서 몸 안에만 그림
//  - _Mode 0 화상: 위로 일렁이는 불꽃 / 1 독: 몸 안에서 떠오르는 녹색 거품 / 2 빙결: 얼음 결정 무늬 + 반짝임
//  - 무늬는 그림 좌표(스프라이트 단위)로 계산해서 적 크기가 달라도 무늬 크기가 같음. 색은 HDR이라 Bloom이 켜져 있으면 번짐
Shader "Fortuna/StatusOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Mode ("Mode (0 화상, 1 독, 2 빙결)", Float) = 0
        _Strength ("Strength", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half _Mode;
                half _Strength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; half4 color : COLOR; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                // SpriteRenderer.flipX/Y는 셰이더가 직접 뒤집어야 적용됨 (URP가 unity_SpriteProps.xy에 ±1로 넘겨 줌). 스프라이트가 아니면 0이라 뒤집지 않음
                float2 flip = abs(unity_SpriteProps.xy) > 0.5 ? sign(unity_SpriteProps.xy) : float2(1, 1);
                float3 pos = float3(i.positionOS.xy * flip, i.positionOS.z);
                o.positionCS = TransformObjectToHClip(pos);
                o.uv = i.uv;
                o.p = pos.xy; // 그림 좌표 (스프라이트 단위)
                o.color = i.color;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * Noise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            // 화상: 위로 흐르는 노이즈를 불꽃처럼 깜빡이게
            half4 Burn(float2 p, float t)
            {
                float n = Fbm(p * float2(3.0, 2.2) + float2(0, -t * 2.4));
                float flame = saturate(n * 1.7 - 0.45);
                float flicker = 0.75 + 0.25 * sin(t * 17 + p.x * 5);
                half3 col = lerp(half3(1.2, 0.25, 0.03), half3(1.8, 1.2, 0.35), flame);
                return half4(col, saturate(flame * flicker + 0.18));
            }

            // 독: 칸마다 하나씩 떠오르는 거품 + 숨 쉬듯 밝아지는 녹색 빛
            half4 Poison(float2 p, float t)
            {
                float2 q = p * 5 + float2(0, -t * 1.3);
                float2 id = floor(q);
                float2 f = frac(q) - 0.5;
                float rnd = Hash(id);
                float2 c = float2(Hash(id + 7.1), Hash(id + 3.7)) - 0.5;
                float rad = 0.12 + rnd * 0.16;
                float d = length(f - c * 0.5);
                float bubble = rnd > 0.45 ? saturate(1 - abs(d - rad) / 0.05) + smoothstep(rad * 0.5, 0, length(f - c * 0.5 - rad * 0.35)) * 0.8 : 0;
                float pulse = 0.3 + 0.12 * sin(t * 4);
                half3 col = lerp(half3(0.25, 0.85, 0.12), half3(0.9, 1.6, 0.5), saturate(bubble));
                return half4(col, saturate(pulse + bubble));
            }

            // 빙결: 보로노이 경계로 얼음 결정 무늬, 군데군데 반짝임
            half4 Freeze(float2 p, float t)
            {
                float2 g = p * 6;
                float2 i = floor(g), f = frac(g);
                float d1 = 8, d2 = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 pt = float2(Hash(i + o), Hash(i + o + 11.3));
                    float dist = length(o + pt - f);
                    if (dist < d1) { d2 = d1; d1 = dist; }
                    else if (dist < d2) d2 = dist;
                }
                float edge = 1 - smoothstep(0, 0.08, d2 - d1);
                float2 s = floor(p * 12);
                float sparkle = step(0.93, Hash(s)) * pow(saturate(sin(t * 5 + Hash(s + 1.7) * 40)), 8);
                half3 col = lerp(half3(0.45, 0.8, 1.2), half3(1.7, 2.0, 2.3), saturate(edge + sparkle));
                return half4(col, saturate(0.42 + edge * 0.5 + sparkle));
            }

            half4 frag(Varyings i) : SV_Target
            {
                half mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.color.a;
                float t = _Time.y;
                half4 fx = _Mode < 0.5 ? Burn(i.p, t) : _Mode < 1.5 ? Poison(i.p, t) : Freeze(i.p, t);
                return half4(fx.rgb, fx.a * mask * _Strength);
            }
            ENDHLSL
        }
    }
}
