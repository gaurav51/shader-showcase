Shader "Hidden/Vertigo/Over"
{
    // Lays a HUD that was drawn over black and over white onto the frame: the difference is how much shows through.
    Properties { _MainTex ("", 2D) = "black" {} _Black ("", 2D) = "black" {} _White ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Black, _White;
            float4 Frag(v2f_img i) : SV_Target
            {
                float3 b = tex2D(_Black, i.uv).rgb;
                return float4(b + tex2D(_MainTex, i.uv).rgb * saturate(tex2D(_White, i.uv).rgb - b), 1);
            }
            ENDHLSL
        }
    }
}
