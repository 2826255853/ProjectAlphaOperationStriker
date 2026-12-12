Shader "Alpha Striker/TF04 Rail Arc"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half edge = abs(input.uv.y * 2.0h - 1.0h);
                half halo = 0.43h * pow(saturate(1.0h - edge), 2.4h);
                half core = 1.9h * exp2(-52.0h * edge * edge);
                half3 emission = input.color.rgb * (halo * 1.85h + core) + half3(.21h, .24h, .33h) * core;
                return half4(emission * input.color.a, 0);
            }
            ENDHLSL
        }
    }
}

