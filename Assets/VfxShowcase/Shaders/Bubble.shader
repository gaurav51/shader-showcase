// Thin-film bubble for sphere mesh particles. Film thickness is swirling 3D noise; thin-film
// interference is approximated with a cosine palette over (thickness + view angle), so colours
// slide across the bubble as it rises. Mostly transparent in the middle, bright at the rim, with a
// sharp sun glint and a soft window reflection. A tint colour lets the same shader make soap bubbles
// or glowing toxic ones.
// Technique family: soap bubbles, potions, underwater air, magic orbs, spore pods.
Shader "VfxShowcase/Bubble"
{
    Properties
    {
        [HDR] _Tint ("Tint / Inner Glow", Color) = (0.2, 1.2, 0.3, 1)
        _Glow ("Inner Glow", Range(0, 2)) = 0.25
        _Film ("Film Iridescence", Range(0, 3)) = 1.2
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _Opacity ("Rim Opacity", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BubbleForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "VfxCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Glow;
                float _Film;
                float _RimPower;
                float _Opacity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float4 uvAgeRand : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 uvAgeRand : TEXCOORD2;
                half4 color : COLOR;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uvAgeRand = v.uvAgeRand;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float rnd = i.uvAgeRand.w;
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(N, V));
                float rim = pow(1.0 - ndv, _RimPower);

                float thick = Fbm3D(N * 2.5 + float3(0, _Time.y * 0.6, 0) + rnd * 19.0);
                float3 film = 0.5 + 0.5 * cos(6.2831 * (thick * 1.6 + (1.0 - ndv) * 1.2 + float3(0.0, 0.33, 0.67)));

                Light light = GetMainLight();
                float3 H = normalize(light.direction + V);
                float glint = pow(saturate(dot(N, H)), 300.0) * 10.0;
                // Soft "window" reflection on the upper side.
                float3 R = reflect(-V, N);
                float window = smoothstep(0.75, 0.95, R.y) * 0.6;

                float3 col = film * _Film * rim + _Tint.rgb * _Glow * (0.25 + rim) + (glint + window) * light.color;
                col *= i.color.rgb;
                float alpha = saturate(rim * _Opacity + _Glow * 0.08) * i.color.a;
                col *= i.color.a;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
