// 스프라이트용 빛나는 쉐이더 (URP / 2D Renderer 둘 다)
//  - 기본 모드: 스프라이트 테두리에 빛 + 전체가 두근두근 밝아졌다 어두워짐
//  - 후광 모드(Halo Only 체크): 스프라이트 모양을 부드럽게 번진 빛 덩어리로만 그림.
//    원본보다 크게 뒤에 깔면 빛이 퍼지는 것처럼 보임 (Blend Dst를 One으로 두면 더해져서 더 밝게)
// Glow Color는 HDR이라 1보다 크게 주면, 카메라 Post Processing + Bloom을 켰을 때 실제로 번져 보임
Shader "Fortuna/SpriteGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Glow)]
        [HDR] _GlowColor ("Glow Color", Color) = (1.5, 1.2, 0.4, 1)
        _GlowStrength ("Glow Strength", Range(0, 5)) = 1.5
        _RimWidth ("Rim Width (texel)", Range(0, 128)) = 40

        [Header(Pulse)]
        _PulseSpeed ("Pulse Speed", Float) = 5
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0.35

        [Header(Halo)]
        [Toggle(_HALO_ONLY)] _HaloOnly ("Halo Only", Float) = 0
        _HaloSoftness ("Halo Softness (UV)", Range(0, 0.5)) = 0.15

        [Header(Blend)]
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5  // SrcAlpha
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10 // OneMinusSrcAlpha (후광은 One 추천)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }
        Blend [_SrcBlend] [_DstBlend]
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize;
            half4 _Color;
            half4 _GlowColor;
            half _GlowStrength;
            half _RimWidth;
            half _PulseSpeed;
            half _PulseAmount;
            half _HaloSoftness;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            half4 color : COLOR;       // SpriteRenderer의 Color
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            half4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        Varyings vert(Attributes v)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
            o.uv = v.uv;
            o.color = v.color * _Color;
            return o;
        }

        // 텍스처 밖은 투명으로 (가장자리 픽셀이 Clamp로 늘어나 테두리가 끊기는 것 방지)
        half AlphaAt(float2 uv)
        {
            if (any(uv < 0.0) || any(uv > 1.0)) return 0;
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
        }

        half4 frag(Varyings i) : SV_Target
        {
            half pulse = 1 + sin(_Time.y * _PulseSpeed) * _PulseAmount; // 1 ± PulseAmount

        #if defined(_HALO_ONLY)
            // 12방향 평균 알파 → 모양을 따라 부드럽게 번진 빛
            half a = AlphaAt(i.uv);
            [unroll] for (int k = 0; k < 12; k++)
            {
                float ang = k * (6.2831853 / 12.0);
                a += AlphaAt(i.uv + float2(cos(ang), sin(ang)) * _HaloSoftness);
            }
            a /= 13.0;
            return half4(_GlowColor.rgb * _GlowStrength * pulse, saturate(a * i.color.a));
        #else
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
            // 상하좌우 RimWidth 텍셀 안에 투명한 곳이 있으면 테두리 → 빛 추가
            float2 o = _MainTex_TexelSize.xy * _RimWidth;
            half minA = min(min(AlphaAt(i.uv + float2(o.x, 0)), AlphaAt(i.uv - float2(o.x, 0))),
                            min(AlphaAt(i.uv + float2(0, o.y)), AlphaAt(i.uv - float2(0, o.y))));
            half rim = saturate(c.a - minA);
            c.rgb += _GlowColor.rgb * rim * _GlowStrength * pulse;
            c.rgb *= lerp(1.0, pulse, 0.5); // 전체도 살짝 두근두근
            return c;
        #endif
        }
        ENDHLSL

        // 2D Renderer는 Universal2D, 일반 URP(Forward)는 UniversalForward 패스를 그림
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _HALO_ONLY
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _HALO_ONLY
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
