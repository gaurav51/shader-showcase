// Rain-soaked cobblestones: procedural Voronoi stones with bevelled normals,
// wetness that darkens albedo and sharpens reflections, puddles that pool in
// the grout and low spots, and animated raindrop ripple rings that disturb the
// puddle normals. Reflections come from the environment probe.
// Technique family: rainy city streets in open-world and noir games.
// Use on a flat mesh; anything outside _Radius (object XZ) is clipped.
Shader "ShaderShowcase/RainySurface"
{
    Properties
    {
        _StoneColor ("Stone Color", Color) = (0.42, 0.4, 0.42, 1)
        _StoneColor2 ("Stone Color 2", Color) = (0.32, 0.27, 0.25, 1)
        _GroutColor ("Grout Color", Color) = (0.08, 0.08, 0.09, 1)
        _StoneScale ("Stones per metre", Float) = 3.2
        _Wetness ("Wetness", Range(0, 1)) = 0.85
        _PuddleAmount ("Puddle Amount", Range(0, 1)) = 0.5
        _PuddleTint ("Puddle Tint", Color) = (0.15, 0.17, 0.22, 1)
        _RippleDensity ("Ripple Cells per metre", Float) = 5
        _RippleSpeed ("Ripple Speed", Float) = 1.4
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.5
        _Radius ("Clip Radius", Float) = 1.9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _StoneColor;
            half4 _StoneColor2;
            half4 _GroutColor;
            float _StoneScale;
            float _Wetness;
            float _PuddleAmount;
            half4 _PuddleTint;
            float _RippleDensity;
            float _RippleSpeed;
            float _RippleStrength;
            float _Radius;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "RainForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = v.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // 2D Voronoi: x = edge distance (F2-F1), y = cell random, zw = vector to cell centre.
            float4 Voronoi2D(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float f1 = 8.0, f2 = 8.0;
                float id = 0.0;
                float2 toCentre = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 h = float2(Hash21(cell + o), Hash21(cell + o + 17.3));
                    float2 r = o + 0.15 + h * 0.7 - f;
                    float d = dot(r, r);
                    if (d < f1) { f2 = f1; f1 = d; id = Hash21(cell + o + 3.1); toCentre = r; }
                    else if (d < f2) { f2 = d; }
                }
                return float4(sqrt(f2) - sqrt(f1), id, toCentre);
            }

            // Expanding rings from raindrops in a jittered grid; returns a 2D normal offset.
            float2 RippleNormal(float2 p, float timeOffset)
            {
                float2 cell = floor(p);
                float2 offset = 0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 c = cell + float2(x, y);
                    float rnd = Hash21(c + timeOffset);
                    float2 centre = c + 0.2 + float2(Hash21(c + 5.1), Hash21(c + 9.7)) * 0.6;
                    float t = frac(_Time.y * _RippleSpeed + rnd);
                    float2 d = p - centre;
                    float dist = length(d);
                    float radius = t * 0.9;
                    float ring = sin(saturate((dist - radius) * 12.0 + 1.0) * 3.14159 * 2.0);
                    ring *= step(dist, radius + 0.08) * step(radius - 0.25, dist) * (1.0 - t) * (1.0 - t);
                    offset += normalize(d + 1e-4) * ring;
                }
                return offset;
            }

            half4 frag(Varyings i) : SV_Target
            {
                clip(_Radius - length(i.positionOS.xz));
                float2 p = i.positionWS.xz;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));

                // Cobblestones.
                float4 vor = Voronoi2D(p * _StoneScale);
                float stone = smoothstep(0.03, 0.1, vor.x);
                float bevel = smoothstep(0.0, 0.35, vor.x);
                half3 albedo = lerp(_StoneColor.rgb, _StoneColor2.rgb, vor.y) * (0.75 + 0.5 * Fbm2D(p * 9.0));
                albedo = lerp(_GroutColor.rgb, albedo, stone);
                // Domed stone normal: tilt toward the cell edge near the bevel.
                float3 N = normalize(float3(-vor.z, 0, -vor.w) * (1.0 - bevel) * 1.2 * stone + float3(0, 1, 0));

                // Puddles: grout and low noise regions fill up first.
                float low = Fbm2D(p * 0.9 + 3.0);
                float puddle = smoothstep(0.62 - _PuddleAmount * 0.35, 0.68 - _PuddleAmount * 0.35, (1.0 - low) * 0.8 + (1.0 - stone) * 0.25);
                float wet = saturate(_Wetness + puddle);

                // Rain ripples on the water film.
                float2 rip = RippleNormal(p * _RippleDensity, 0.0) + RippleNormal(p * _RippleDensity * 1.37 + 4.0, 3.3) * 0.7;
                float3 waterN = normalize(float3(rip.x, 1.0 / max(_RippleStrength, 0.01), rip.y));
                N = normalize(lerp(N, waterN, puddle));
                N = normalize(N + float3(rip.x, 0, rip.y) * 0.08 * _Wetness);

                // Wet look: darker, more saturated albedo, glossier.
                albedo = lerp(albedo, albedo * albedo * 1.6, wet * 0.7);
                albedo = lerp(albedo, _PuddleTint.rgb, puddle * 0.8);
                float roughness = lerp(0.65, 0.02, lerp(wet * 0.6, 1.0, puddle));

                float NdotL = saturate(dot(N, light.direction));
                half3 color = albedo * (NdotL * light.color * light.shadowAttenuation + SampleSH(N));

                float3 R = reflect(-V, N);
                float fresnel = 0.04 + 0.96 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half3 env = GlossyEnvironmentReflection(R, roughness, 1.0);
                color += env * lerp(fresnel * wet * 0.6, fresnel + 0.25, puddle);
                float3 H = normalize(light.direction + V);
                float specPower = exp2(10.0 * (1.0 - roughness) + 1.0);
                color += light.color * pow(saturate(dot(N, H)), specPower) * (1.0 - roughness) * 2.0 * light.shadowAttenuation;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.positionOS = v.positionOS.xyz; return o; }
            half4 frag(Varyings i) : SV_Target { clip(_Radius - length(i.positionOS.xz)); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
