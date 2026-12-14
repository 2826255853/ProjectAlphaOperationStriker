Shader "Alpha Striker/Facility/Night sky"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-490" }
        Pass
        {
            Cull Front ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Blend, _Night;
            float3 _MoonDirection;

            struct SkyVertex { float4 position : SV_POSITION; float3 ray : TEXCOORD0; };

            SkyVertex Vert(float3 vertex : POSITION)
            {
                SkyVertex o;
                o.position = mul(UNITY_MATRIX_P, float4(mul((float3x3)UNITY_MATRIX_V, vertex), 1));
                o.position.z = UNITY_RAW_FAR_CLIP_VALUE * o.position.w;
                o.ray = vertex;
                return o;
            }

            float Hash(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031, .11369, .13787));
                v += dot(v, v.yzx + 19.19);
                return frac((v.x + v.y) * v.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float Clouds(float2 uv)
            {
                float value = 0;
                float strength = .52;
                [unroll] for (int i = 0; i < 5; i++)
                {
                    value += strength * Noise(uv);
                    uv = mul(float2x2(1.68, 1.21, -1.21, 1.68), uv) + 5.14;
                    strength *= .5;
                }
                return value;
            }

            half4 Frag(SkyVertex input) : SV_Target
            {
                float3 dir = normalize(input.ray);
                float altitude = max(dir.y, 0);
                float horizon = exp(-altitude * 5.8);
                // Linear equivalents of #10192F and the scene fog at the horizon.
                float3 sky = lerp(float3(.00518, .00972, .02843), float3(.029, .058, .129), horizon);
                float3 dusk = lerp(float3(.057, .112, .226), float3(.92, .306, .107), horizon);
                float3 color = lerp(dusk, sky, _Night);

                float2 stars = dir.xz * (164 / (1 + altitude));
                float2 cell = floor(stars);
                float2 offset = frac(stars) - .2 - .6 * float2(Hash(cell), Hash(cell + 29));
                float star = saturate(1 - length(offset) / max(.13, fwidth(stars.x) * .82));
                color += star * step(.986, Hash(cell + 12)) * smoothstep(.08, .42, altitude) * _Night * .52;

                float radius = length(dir - _MoonDirection);
                float disk = 1 - smoothstep(.030, .033, radius);
                float crater = Noise(dir.xz * 109) * .38 + Noise(dir.xy * 267) * .18;
                float halo = .18 * exp(-radius * 10) + .42 * exp(-radius * 46);
                color += float3(.46, .68, 1) * (disk * (2.25 - crater) + halo) * _Night;

                float2 uv = dir.xz * (2.8 / (.13 + altitude));
                uv.x += _Time.y * .016;
                float cloud = smoothstep(.39, .77, Clouds(uv)) * smoothstep(.015, .18, altitude);
                float3 cloudColor = lerp(float3(.23, .172, .21), float3(.023, .042, .082) + halo * .53, _Night);
                return half4(lerp(color, cloudColor, cloud * .77), _Blend);
            }
            ENDHLSL
        }
    }
}
