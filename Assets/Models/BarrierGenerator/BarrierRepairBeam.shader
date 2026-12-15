Shader "AlphaStriker/Barrier Repair Beam"
{
    Properties
    {
        [HideInInspector] _Phase ("Pulse Age", Float) = 0
        [HideInInspector] _BeamLength ("Length", Float) = 1
        [HideInInspector] _BeamStrength ("Strength", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Phase, _BeamLength, _BeamStrength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float across = abs(i.uv.y * 2 - 1);
                float distance = i.uv.x * _BeamLength;
                float front = smoothstep(-.23, 0, _Phase * 48 - distance);
                float flow = saturate(1 - 5 * abs(frac(distance * .95 - _Phase * 7) - .5));
                float glow = 1 - smoothstep(.06, 1, across);
                float core = 1 - smoothstep(.07, .32, across);
                float ends = exp2(-12 * min(distance, _BeamLength - distance));
                half3 color = half3(.026, .56, .097) * glow * (.26 + .35 * flow + .6 * ends)
                    + half3(.20, 1.22, .35) * core * (.61 + .62 * flow);
                return half4(color * front * _BeamStrength, 0);
            }
            ENDHLSL
        }
    }
}
