Shader "Alpha Striker/Facility/Light shaft"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _Tint;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float depth : TEXCOORD2;
            };
            Varyings Vert(float3 vertex : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(vertex);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.depth = vertex.z;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 ray = _WorldSpaceCameraPos - i.world;
                float distanceToEye = length(ray);
                float edge = abs(dot(normalize(i.normal), normalize(ray)));
                float falloff = pow(saturate(1 - i.depth), 1.55);
                float fade = smoothstep(.3, 3, distanceToEye) * exp(-.00005 * distanceToEye * distanceToEye);
                return half4(_Tint * (edge * edge * falloff * fade), 0);
            }
            ENDHLSL
        }
    }
}
