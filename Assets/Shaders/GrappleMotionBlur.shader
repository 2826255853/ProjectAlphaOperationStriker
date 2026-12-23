// Radial speed blur for the grapple, driven by GrappleMotionBlurFeature.
// Streaks converge on the motion vanishing point. The centre stays perfectly sharp,
// so the grapple anchor, the crosshair and the landing spot remain readable.
Shader "Hidden/GrappleMotionBlur"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "GrappleMotionBlur"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            // The sample count is a keyword so the loop always unrolls to a fixed cost.
            // No keyword: 16 samples. The jitter never depends on time, so the look is
            // identical at any frame rate.
            #pragma multi_compile_local_fragment _ GRAPPLE_BLUR_SAMPLES_8 GRAPPLE_BLUR_SAMPLES_24

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #if defined(GRAPPLE_BLUR_SAMPLES_8)
                #define GRAPPLE_BLUR_SAMPLES 8
            #elif defined(GRAPPLE_BLUR_SAMPLES_24)
                #define GRAPPLE_BLUR_SAMPLES 24
            #else
                #define GRAPPLE_BLUR_SAMPLES 16
            #endif

            // xy = vanishing point in UV space, z = aspect ratio, w = +1 streaks outward / -1 inward.
            float4 _GrappleBlurCenter;
            // x = strength, y = clear radius, z = clear falloff, w = maximum sample spread in UV units.
            float4 _GrappleBlurParams;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = (input.texcoord - _BlitScaleBias.zw) / _BlitScaleBias.xy;
                float aspect = _GrappleBlurCenter.z;
                float2 screenAspect = float2(aspect, 1.0);
                float2 toCenter = (uv - _GrappleBlurCenter.xy) * screenAspect;
                float radius = length(toCenter);
                float2 dir = toCenter / max(radius, 1e-5);

                // Preserve both the motion focus and the screen-center aim region.
                float mask = smoothstep(_GrappleBlurParams.y, _GrappleBlurParams.y + _GrappleBlurParams.z, radius);
                mask *= smoothstep(0.08, 0.18, length((uv - 0.5) * screenAspect));
                // Streaks fan out with distance and never reach across the vanishing point.
                float spread = min(_GrappleBlurParams.x, 1.0) * _GrappleBlurParams.w
                    * mask * min(radius, 1.0) * _GrappleBlurCenter.w;
                if (abs(spread) < 1e-5)
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord);
                float2 stepUv = dir * spread / screenAspect;

                // Screen-stable jitter hides banding without any frame-to-frame noise.
                float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));

                float4 sum = 0.0;
                half weightSum = 0.0;
                UNITY_UNROLL
                for (int i = 1; i <= GRAPPLE_BLUR_SAMPLES; ++i)
                {
                    float t = (i - jitter) * rcp((float)GRAPPLE_BLUR_SAMPLES);
                    // Copies nearest to the pixel weigh a little more; that hides banding on edges.
                    half weight = 1.5 - 0.5 * t;
                    float2 sampleUv = saturate(uv - stepUv * t) * _BlitScaleBias.xy + _BlitScaleBias.zw;
                    sum += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, sampleUv) * weight;
                    weightSum += weight;
                }
                return sum / weightSum;
            }
            ENDHLSL
        }

    }
    Fallback Off
}
