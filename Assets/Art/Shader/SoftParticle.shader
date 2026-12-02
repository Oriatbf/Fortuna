// 그림 없이 부드러운 빛 알갱이를 그리는 파티클 셰이더 (상태이상 불티/거품/냉기). 파티클 색(정점 색)을 그대로 씀, 더하기 블렌드
Shader "Fortuna/SoftParticle"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1.8
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv * 2 - 1);
                float glow = saturate(1 - r);
                glow *= glow;
                return half4(i.color.rgb * _Intensity, i.color.a * glow);
            }
            ENDHLSL
        }
    }
}
