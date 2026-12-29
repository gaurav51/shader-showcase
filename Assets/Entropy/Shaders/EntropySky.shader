Shader "Entropy/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "EntropyCommon.hlsl"
            struct Varyings { float4 posCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 posOS : POSITION)
            {
                Varyings o;
                o.posCS = TransformObjectToHClip(posOS.xyz);
                o.dir = posOS.xyz;
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 c = Backdrop(normalize(i.dir));
                // a dark gradient bands in 8 bits without a little noise
                return float4(c + (InterleavedGradientNoise(i.posCS.xy, 0) - 0.5) / 255.0, 1);
            }
            ENDHLSL
        }
    }
}
