Shader "Hidden/BG08/PreviewFloor"
{
    Properties { _Night ("Night",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            Output Vert(float3 positionOS:POSITION)
            {
                Output o;
                float3 w = TransformObjectToWorld(positionOS);
                o.pos = TransformWorldToHClip(w);
                o.p = w.xz;
                return o;
            }
            float _Night;
            float4 Frag(Output i):SV_Target
            {
                float2 p=i.p;
                float2 q=abs(frac(p+.5)-.5);
                float2 lines=1-smoothstep(.002,.006+fwidth(p),q);
                float grid=max(lines.x,lines.y);
                float d=max(abs(p.x),abs(p.y));
                float r=length(p);
                float edge=1-smoothstep(.012,.02+fwidth(d),abs(d-1));
                float circle=1-smoothstep(.012,.02+fwidth(r),abs(r-8));
                float tile=frac(sin(dot(floor(p),float2(41.69,97.17)))*4324);
                float3 c=lerp(float3(.14,.174,.215),float3(.018,.026,.047),_Night);
                c*= (.9+tile*.1) * (1-.48*grid) * (.4+.6*smoothstep(.88,1.32,d));
                c*=.38+.62*exp2(-.007*r*r);
                c+=float3(.7,.375,.056)*edge*.78 + float3(.065,.123,.16)*circle;
                return float4(c,1);
            }
            ENDHLSL
        }
    }
}
