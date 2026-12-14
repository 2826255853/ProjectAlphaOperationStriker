Shader "Alpha Striker/Facility/Drift"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Smoke, _Opacity;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            Varyings Vert(float3 vertex : POSITION, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.position = TransformObjectToHClip(vertex);
                o.uv = uv * 2 - 1;
                o.color = color;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                float t = _Time.y * .43;
                p += _Smoke * (.12 * sin(p.yx * 5.2 + t) + .045 * cos(p.xy * 16 - t));
                float opacity = saturate(1 - dot(p,p));
                return half4(i.color.rgb, opacity * opacity * i.color.a * _Opacity);
            }
            ENDHLSL
        }
    }
}
