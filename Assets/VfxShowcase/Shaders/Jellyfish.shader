// Translucent bioluminescent jellyfish bell. Mesh contract: a lathe dome, object y from 0 (rim) to
// _BellHeight (crown). _Pulse (0 relaxed .. 1 contracted, driven per jelly from script through a
// MaterialPropertyBlock) squeezes the bell in the vertex shader: the rim pulls in and the crown
// rises, like a real swim stroke. The surface is a premultiplied-alpha film: fresnel-thick edges,
// radial canals, a glowing rim band, four gonad rings seen through the bell and a travelling
// light pulse that runs from crown to rim on each stroke.
// Technique family: jellies, ghosts, translucent membranes, vertex-animated creatures.
Shader "VfxShowcase/Jellyfish"
{
    Properties
    {
        [HDR] _BellColor ("Bell Colour", Color) = (0.25, 0.5, 1.2, 1)
        [HDR] _RimGlow ("Rim Glow", Color) = (1.2, 0.5, 2.6, 1)
        [HDR] _OrganColor ("Organ Glow", Color) = (2.4, 0.6, 1.8, 1)
        _BellHeight ("Bell Height (object units)", Float) = 0.45
        _Opacity ("Opacity", Range(0, 1)) = 0.35
        _Canals ("Radial Canals", Float) = 16
        _Squeeze ("Contraction Squeeze", Range(0, 0.6)) = 0.3
        _Pulse ("Pulse (script)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "JellyForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BellColor;
                half4 _RimGlow;
                half4 _OrganColor;
                float _BellHeight;
                float _Opacity;
                float _Canals;
                float _Squeeze;
                float _Pulse;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                float h = saturate(p.y / _BellHeight);          // 0 rim .. 1 crown
                // Contraction: the margin pulls in hardest; the crown is pushed up and narrowed a little.
                float squeeze = _Pulse * _Squeeze * (1.0 - h * 0.7);
                p.xz *= 1.0 - squeeze;
                p.y += _Pulse * _Squeeze * 0.35 * _BellHeight * h;
                // Gentle ripple around the margin.
                float ang = atan2(p.z, p.x);
                p.y += sin(ang * 8.0 + _Time.y * 3.0) * 0.012 * (1.0 - h);

                VertexPositionInputs pi = GetVertexPositionInputs(p);
                o.positionCS = pi.positionCS;
                o.positionWS = pi.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float h = saturate(i.positionOS.y / _BellHeight);
                float ang = atan2(i.positionOS.z, i.positionOS.x);
                float r = length(i.positionOS.xz);

                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(1.0 - saturate(dot(N, V)), 2.5);

                float canals = pow(0.5 + 0.5 * cos(ang * _Canals), 24.0) * (1.0 - h * 0.6);
                float rimBand = smoothstep(0.18, 0.0, h);
                // Four horseshoe gonads around the crown, seen through the bell.
                float gonadR = abs(r - 0.13) ;
                float gonad = smoothstep(0.05, 0.0, gonadR) * (0.5 + 0.5 * cos(ang * 4.0)) * smoothstep(0.45, 0.8, h);
                // Light wave travels crown -> rim during each stroke.
                float wd = (1.0 - h) - _Pulse;
                float wave = exp(-wd * wd * 40.0) * 0.8;
                float shimmer = 0.85 + 0.15 * ValueNoise3D(i.positionOS * 20.0 + _Time.y);

                float alpha = saturate(_Opacity * (0.35 + fres * 1.6) + canals * 0.15 + rimBand * 0.35) * (front ? 1.0 : 0.6);
                float3 col = _BellColor.rgb * (0.3 + fres * 1.5) * shimmer
                           + _RimGlow.rgb * (rimBand + canals * 0.6 + wave)
                           + _OrganColor.rgb * gonad;
                col *= alpha * 1.4;
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
