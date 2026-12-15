Shader "AlphaStriker/Barrier Field"
{
    Properties
    {
        _Phase ("Sweep phase", Float) = 0
        _Charge ("Charge", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Phase, _Charge;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 world : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.local = positionOS;
                o.world = TransformObjectToWorld(positionOS);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            float cellEdge(float2 p)
            {
                const float2 period = float2(1, 1.73205);
                float2 a = (frac(p / period) - .5) * period;
                float2 b = (frac(p / period + .5) - .5) * period;
                float2 q = abs(dot(a,a) < dot(b,b) ? a : b);
                float d = max(q.x, dot(q,float2(.5,.866025)));
                float aa = max(.005, fwidth(d));
                return smoothstep(.486-aa, .499+aa, d);
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // Render only one surface along a ray, including when the viewer is inside.
                bool inside = length(TransformWorldToObject(GetCameraPositionWS())) < 1.0;
                if (inside == IS_FRONT_VFACE(facing, true, false)) discard;
                float3 n = normalize(i.local);
                float3 v = SafeNormalize(GetCameraPositionWS() - i.world);
                float rim = pow(saturate(1-abs(dot(n,v))), 2.8);
                float equator = 1 - smoothstep(.001, .014, abs(n.y));
                float sweep = frac(.5 + n.y * .46 - _Phase * .14);
                float band = exp2(-85 * abs(sweep-.5));
                float2 grid = float2(atan2(n.z,n.x) * (88 / TWO_PI), asin(clamp(n.y,-1,1)) * 14);
                float hex = cellEdge(grid) * (1 - smoothstep(.8,1,abs(n.y)));
                float pulse = 4 * _Charge * (1 - _Charge);
                float glint = saturate(rim + equator + .45*band + .18*hex + .3*pulse);
                half3 color = lerp(half3(.016,.18,1),half3(.12,.82,2.4),glint);
                float alpha = .085 + .55*rim + .41*equator + .065*hex + .12*band + .115*pulse;
                return half4(color, saturate(alpha) * smoothstep(0,.28,_Charge));
            }
            ENDHLSL
        }
    }
}
