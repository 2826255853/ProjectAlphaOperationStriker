Shader "Alpha Striker/Facility/Glow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "DisableBatching"="True" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Power;
            float _Pulse;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : COLOR;
            };

            Varyings Vert(float3 center : POSITION, float2 uv : TEXCOORD0, float2 size : TEXCOORD1,
                          float4 channel : COLOR)
            {
                Varyings o;
                float3 view = TransformWorldToView(TransformObjectToWorld(center));
                float distanceToEye = length(view);
                view *= 1 - min(.8, size.y / max(.01, distanceToEye));
                view.xy += uv * size.x;
                o.position = mul(UNITY_MATRIX_P, float4(view, 1));
                o.uv = uv;
                float3 color = channel.x * float3(1, .62, .28) + channel.y * float3(1, .08, .02)
                    + channel.z * float3(.018, .68, 1) + channel.w * float3(1, .008, .002) * _Pulse;
                o.color = color * dot(_Power, channel) * exp(-.000042 * distanceToEye * distanceToEye)
                    * smoothstep(.4, 3, distanceToEye);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r = length(i.uv);
                float haze = pow(saturate(1 - r), 3);
                return half4(i.color * haze * (.42 + .82 * exp(-r * 12)), 0);
            }
            ENDHLSL
        }
    }
}
