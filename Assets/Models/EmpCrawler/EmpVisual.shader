Shader "AlphaStriker/EMP Visual"
{
    Properties
    {
        _EmpColor ("Color", Color) = (0.04, 0.36, 1, 0.25)
        _Field ("Field Surface", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 10
        [Enum(Off, 0, On, 1)] _ZWrite ("Depth Write", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }

        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _EmpColor;
                half _Field;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.11, 0.37, 0.73)) * 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float low = lerp(lerp(Hash(cell), Hash(cell + float3(1, 0, 0)), t.x),
                                 lerp(Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)), t.x), t.y);
                float high = lerp(lerp(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), t.x),
                                  lerp(Hash(cell + float3(0, 1, 1)), Hash(cell + 1.0), t.x), t.y);
                return lerp(low, high, t.z);
            }

            float Arc(float phase, float width)
            {
                float distanceToArc = abs(frac(phase) - 0.5);
                return 1.0 - smoothstep(width, width + max(fwidth(phase), 0.015), distanceToArc);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                if (_Field < 0.5)
                {
                    half light = 0.55 + 0.45 * saturate(dot(normal, normalize(float3(0.4, 1, -0.3))));
                    return half4(_EmpColor.rgb * light, 1);
                }

                float3 p = normalize(input.positionOS);
                float time = _Time.y;
                float warp = Noise(p * 7.0 + float3(0, 0, time * 2.3)) * 0.9
                           + Noise(p * 22.0 - time * 1.2) * 0.23;
                float mainArc = Arc(dot(p, float3(2.8, 1.6, 1.2)) + warp - time * 0.95, 0.028);
                float branch = Arc(dot(p, float3(-1.8, 2.2, 1.4)) - warp * 1.7 + time * 1.2, 0.012);
                branch *= smoothstep(0.42, 0.68, Noise(p * 5.0 + time * 2.1));
                float electricity = saturate(mainArc + branch * 0.8);
                float facing = dot(normal, GetWorldSpaceNormalizeViewDir(input.positionWS));
                float rim = pow(1.0 - saturate(abs(facing)), 3.0);
                half3 color = lerp(_EmpColor.rgb * (0.8 + rim), half3(0.4, 1.45, 2.8), electricity);
                half alpha = saturate(_EmpColor.a * (0.35 + rim * 1.1) + electricity * 0.78);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
