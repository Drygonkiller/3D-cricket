Shader "Real Ground/Crowd Impostors"
{
    Properties { _BaseMap ("Crowd atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float _CrowdExcitement;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position.xyz);
                float height = saturate(uv.y * 4);
                float wave = _Time.y * (2.1 + _CrowdExcitement * 4.2) + floor(world.x + world.z) * .31;
                world.x += sin(wave) * (.055 + _CrowdExcitement * .13) * height;
                world.y += abs(sin(wave)) * _CrowdExcitement * .18 * height;
                o.position = TransformWorldToHClip(world);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv); }
            ENDHLSL
        }
    }
}
