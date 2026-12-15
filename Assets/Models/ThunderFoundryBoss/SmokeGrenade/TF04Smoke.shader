Shader "Alpha Striker/TF04/Smoke Grenade"
{
    Properties
    {
        [MainTexture] _BaseMap("Density or glow", 2D) = "white" {}
        _Glow("Flash gain", Range(0, 12)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Destination", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off
            Blend SrcAlpha [_DstBlend], One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                float _DstBlend;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float2 depthFog : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.depthFog = float2(-pos.positionVS.z, ComputeFogFactor(pos.positionCS.z));
                o.uv = uv;
                o.color = color;
                if (_Glow > 0)
                    o.color.rgb *= _Glow;
                else
                {
                    // Retain some sky fill during the factory blackout.
                    half3 sky = max(SampleSH(half3(0,1,0)), 0);
                    half3 key = GetMainLight().color;
                    o.color.rgb *= min(1.18h, half3(.105,.122,.15) + sky * .55h + key * .44h);
                }
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Glow == 0)
                {
                    // Drift the interior within each padded quarter of the atlas.
                    float2 phase = uv.yx * 31 + _Time.y * float2(.85,-.64);
                    uv += .005 * sin(phase + sin(phase.yx * 1.45));
                }
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * i.color;
                float z = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float gap = LinearEyeDepth(z, _ZBufferParams) - i.depthFog.x;
                // Depth textures can be absent on cameras with depth copying disabled.
                if (z > 0 && z < 1) c.a *= saturate(gap * 3.5);
                c.a *= saturate((i.depthFog.x - .08) * 1.8);
                c.rgb = _Glow > 0 ? MixFogColor(c.rgb, half3(0,0,0), i.depthFog.y) : MixFog(c.rgb, i.depthFog.y);
                return c;
            }
            ENDHLSL
        }
    }
}
