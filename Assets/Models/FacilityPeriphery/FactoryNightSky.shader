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
            float4 _Lightning; // Horizontal direction (xz), path seed, flash envelope.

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

            float ArcPath(float y, float seed)
            {
                float x = 0;
                float scale = .145;
                [unroll] for (int i = 0; i < 7; i++)
                {
                    float t = y / scale;
                    float2 cell = float2(floor(t), seed + i * 17);
                    x += scale * (lerp(Hash(cell), Hash(cell + float2(1, 0)), frac(t)) - .5);
                    scale *= .5;
                }
                return x;
            }

            float ArcLight(float distance, float width)
            {
                float d = abs(distance) / width;
                return 3.8 * saturate(1.3 - d) + .48 * exp(-d * .21) + .15 * exp(-d * .05);
            }

            float Lightning(float3 dir, float cloud)
            {
                float2 axis = _Lightning.xy;
                float facing = dot(dir.xz, axis);
                float glow = saturate(dot(dir, float3(axis.x * .8, .6, axis.y * .8)));
                float light = (.09 + pow(glow, 9) * .8) * (.52 + cloud);
                float x = dot(dir.xz, float2(axis.y, -axis.x));
                float y = dir.y;
                float width = max(.00145, fwidth(x) * .88);
                if (facing > 0 && abs(x) < .55 && y > 0 && y < .87)
                {
                    float seed = _Lightning.z;
                    float arc = ArcLight(x - ArcPath(y, seed), width);
                    [unroll] for (int i = 0; i < 5; i++)
                    {
                        float start = .24 + .12 * i + .07 * Hash(float2(i, seed));
                        float lengthY = .13 + .21 * Hash(float2(i + 12, seed));
                        float drop = start - y;
                        if (drop > 0 && drop < lengthY)
                        {
                            float forkSeed = seed + 31 * (i + 1);
                            float fork = ArcPath(start, seed) + drop * (i % 2 == 0 ? .55 : -.69)
                                + ArcPath(y, forkSeed) - ArcPath(start, forkSeed);
                            arc += .46 * (1 - drop / lengthY) * ArcLight(x - fork, width * .68);
                        }
                    }
                    light += arc * smoothstep(0, .04, y) * (1 - smoothstep(.58, .87, y));
                }
                return light;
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
                color = lerp(color, cloudColor, cloud * .77);
                if (_Lightning.w <= 0) return half4(color, _Blend);
                float flash = Lightning(dir, cloud) * _Lightning.w;
                float alpha = max(_Blend, saturate(flash));
                // Preserve the daylight skybox under the translucent overlay.
                float3 rgb = color * _Blend + float3(.62, .78, 1) * flash;
                return half4(rgb / max(alpha, .0001), alpha);
            }
            ENDHLSL
        }
    }
}
