// 조각을 먹을 때 터지는 빛 (FragmentPickupFx가 카메라를 향한 사각형에 그림). 그림 없이 UV로 직접 그림
//  - 가운데 번쩍임 → 퍼지는 빛 고리 → 바깥으로 뻗었다 사라지는 빛줄기
//  - 더하기 블렌드: 어두운 곳에서 빛나 보이고, Color를 1보다 크게(HDR) 주면 Bloom으로 번짐
// _Progress: 0(시작) ~ 1(끝)을 스크립트가 넣어 줌
Shader "Fortuna/PickupBurst"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (2, 1.6, 0.6, 1)
        _Progress ("Progress", Range(0, 1)) = 0
        _Rays ("Ray Count", Float) = 9
        _Seed ("Seed (빛줄기 각도)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Progress;
                half _Rays;
                half _Seed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.p = i.uv * 2 - 1; // 가운데가 (0, 0), 가장자리가 1
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.p);
                float angle = atan2(i.p.y, i.p.x);
                float t = _Progress;
                float fade = 1 - t;

                // 퍼지는 고리: 처음에 빨리 커지고 끝으로 갈수록 느려짐, 점점 가늘어짐
                float ringR = lerp(0.05, 0.92, 1 - pow(1 - t, 3));
                float ringW = lerp(0.14, 0.02, t);
                float ring = saturate(1 - abs(r - ringR) / ringW) * fade;

                // 빛줄기: 각도로 반복되는 가는 빛, 바깥으로 뻗었다가 사라짐
                float rays = pow(saturate(cos(angle * _Rays + _Seed) * 0.5 + 0.5), 14);
                float rayLen = lerp(0.25, 1.0, saturate(t * 3));
                rays *= saturate(1 - r / rayLen) * smoothstep(0.0, 0.12, r) * fade * fade;

                // 가운데 번쩍임: 시작할 때만 강하게
                float core = exp(-r * r * 25) * saturate(1 - t * 2.5) * 2;

                float v = (ring * 1.3 + rays + core) * saturate((1 - r) * 5); // 사각형 가장자리에서 잘리지 않게
                return half4(_Color.rgb * v, 0);
            }
            ENDHLSL
        }
    }
}
