Shader "Real Ground/Day Sky"
{
    Properties { _Zenith ("Zenith", Color) = (.22,.49,.8,1) _Horizon ("Horizon", Color) = (.78,.86,.93,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(float4 position : POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(position.xyz);
                o.direction = position.xyz;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half h = saturate(normalize(i.direction).y);
                return lerp(_Horizon, _Zenith, pow(h, .65));
            }
            ENDHLSL
        }
    }
}
