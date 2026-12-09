// Miniature star photosphere. Boiling granulation from animated Voronoi cells (bright cell centres,
// dark intergranular lanes), larger supergranule brightness waves, dark sunspots with penumbra,
// bright faculae near the limb and classic limb darkening, all through a temperature ramp. A
// fresnel term adds the inner edge of the corona. Unlit; it is the light source.
// Technique family: stars, molten cores, magic orbs, reactor cores.
Shader "VfxShowcase/StarSurface"
{
    Properties
    {
        [HDR] _HotColor ("Hot Colour", Color) = (6, 4.2, 2, 1)
        [HDR] _CoolColor ("Cool Colour", Color) = (2.2, 0.7, 0.12, 1)
        [HDR] _SpotColor ("Sunspot Colour", Color) = (0.25, 0.05, 0.01, 1)
        [HDR] _RimColor ("Corona Rim", Color) = (4, 2, 0.6, 1)
        _GranuleScale ("Granule Scale", Float) = 9
        _BoilSpeed ("Boil Speed", Float) = 1.2
        _SpotAmount ("Sunspot Amount", Range(0, 1)) = 0.4
        _LimbDarkening ("Limb Darkening", Range(0, 1)) = 0.6
        _RotateSpeed ("Rotation Speed", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "StarForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _CoolColor;
                half4 _SpotColor;
                half4 _RimColor;
                float _GranuleScale;
                float _BoilSpeed;
                float _SpotAmount;
                float _LimbDarkening;
                float _RotateSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 dirOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.dirOS = normalize(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                // Differential-free slow rotation about Y.
                float ang = t * _RotateSpeed;
                float cs = cos(ang), sn = sin(ang);
                float3 d = i.dirOS;
                d = float3(d.x * cs - d.z * sn, d.y, d.x * sn + d.z * cs);

                // Granulation: bright convective cells with dark lanes.
                float2 g = Voronoi3D(d * _GranuleScale, t * _BoilSpeed);
                float granule = smoothstep(0.0, 0.5, g.y - g.x) * (1.0 - g.x * 0.6);
                float2 g2 = Voronoi3D(d * _GranuleScale * 2.3 + 5.0, t * _BoilSpeed * 1.4);
                granule = granule * 0.75 + smoothstep(0.0, 0.4, g2.y - g2.x) * 0.25;

                // Supergranulation brightness waves.
                float super = Fbm3D(d * 2.2 + float3(0, t * 0.05, 0));
                float temp = saturate(granule * 0.75 + super * 0.45 - 0.1);

                // Sunspots: dark umbra with a fibrous penumbra.
                float spotField = Fbm3D(d * 3.1 + 17.0 + float3(t * 0.01, 0, 0));
                float umbra = smoothstep(0.72 - _SpotAmount * 0.12, 0.8 - _SpotAmount * 0.12, spotField);
                float penumbra = smoothstep(0.62 - _SpotAmount * 0.12, 0.72 - _SpotAmount * 0.12, spotField);
                float fibres = 0.6 + 0.4 * sin(atan2(d.y, d.x) * 90.0 + spotField * 40.0);

                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 N = normalize(i.normalWS);
                float mu = saturate(dot(N, V));
                float limb = lerp(1.0, 0.35 + 0.65 * mu, _LimbDarkening);
                // Faculae: bright plage that shows best near the limb.
                float faculae = smoothstep(0.55, 0.7, Fbm3D(d * 5.0 + 3.0)) * (1.0 - mu) * 1.4;

                float3 col = lerp(_CoolColor.rgb, _HotColor.rgb, temp);
                col = lerp(col, col * 0.45 * fibres, penumbra);
                col = lerp(col, _SpotColor.rgb, umbra);
                col *= limb;
                col += _HotColor.rgb * faculae * 0.35;
                col += _RimColor.rgb * pow(1.0 - mu, 3.0);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
