// Holographic trading-card foil: procedural card art (frame, emblem, text box)
// with a diffraction-grating rainbow that shifts with viewing angle, an embossed
// star-field foil pattern, a sweeping glare band as the card tilts, and a gold
// metallic frame. Card edges are plain card stock.
// Technique family: collectible card games, rare-item UI, foil stickers.
// Use on a thin box (e.g. the default cube scaled to card proportions).
Shader "ShaderShowcase/HolographicFoil"
{
    Properties
    {
        _BgTop ("Background Top", Color) = (0.18, 0.05, 0.35, 1)
        _BgBottom ("Background Bottom", Color) = (0.03, 0.12, 0.35, 1)
        _EmblemColor ("Emblem Color", Color) = (1.0, 0.75, 0.3, 1)
        _FrameColor ("Frame Color", Color) = (0.95, 0.75, 0.35, 1)
        _EdgeColor ("Card Edge Color", Color) = (0.9, 0.88, 0.82, 1)
        _FoilStrength ("Foil Strength", Range(0, 2)) = 1.0
        _RainbowScale ("Rainbow Frequency", Float) = 2.2
        _PatternScale ("Foil Pattern Scale", Float) = 14
        [HDR] _GlareColor ("Glare Color", Color) = (2, 2, 2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "FoilForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BgTop;
                half4 _BgBottom;
                half4 _EmblemColor;
                half4 _FrameColor;
                half4 _EdgeColor;
                float _FoilStrength;
                float _RainbowScale;
                float _PatternScale;
                half4 _GlareColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.normalOS = v.normalOS;
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half3 Hue(float h)
            {
                return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
            }

            float StarSDF(float2 p, float r, float inner)
            {
                // 5-point star via polar folding.
                float a = atan2(p.x, p.y);
                float seg = 6.2831853 / 5.0;
                a = abs(fmod(a + 6.2831853 + seg * 0.5, seg) - seg * 0.5);
                float2 q = length(p) * float2(cos(a), sin(a));
                float2 tip = float2(r, 0);
                float2 notch = inner * r * float2(cos(seg * 0.5), sin(seg * 0.5));
                float2 e = notch - tip;
                float2 w = q - tip;
                float t = saturate(dot(w, e) / dot(e, e));
                float d = length(w - e * t);
                float side = e.x * w.y - e.y * w.x;
                return side > 0.0 ? -d : d;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 H = normalize(light.direction + V);
                float NdotL = saturate(dot(N, light.direction));

                bool isFace = abs(i.normalOS.z) > 0.5;
                if (!isFace)
                {
                    half3 edge = _EdgeColor.rgb * (NdotL * light.color * light.shadowAttenuation + SampleSH(N));
                    return half4(MixFog(edge, i.fogFactor), 1);
                }

                float2 uv = float2(i.uv.x, 1.0 - i.uv.y); // cube face UVs run top-down
                float2 c = uv - 0.5;

                // Card regions.
                float frameDist = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                float frame = 1.0 - smoothstep(0.045, 0.05, frameDist);
                float innerLine = (1.0 - smoothstep(0.004, 0.008, abs(frameDist - 0.065)));
                float textBox = step(0.08, uv.x) * step(uv.x, 0.92) * step(0.08, uv.y) * step(uv.y, 0.27);
                float star = StarSDF((c - float2(0, 0.1)) * float2(1.0, -1.0), 0.26, 0.45);
                float emblem = 1.0 - smoothstep(0.0, 0.006, star);
                float emblemOutline = (1.0 - smoothstep(0.004, 0.01, abs(star))) ;
                float halo = exp(-length(c - float2(0, 0.1)) * 6.0);

                half3 art = lerp(_BgBottom.rgb, _BgTop.rgb, uv.y) + halo * 0.25;
                art = lerp(art, _EmblemColor.rgb, emblem);
                // Text box with faux lines of text.
                float lines = step(0.5, frac(uv.y * 32.0)) * step(0.12, uv.x) * step(uv.x, 0.12 + 0.75 * Hash11(floor(uv.y * 32.0)));
                art = lerp(art, half3(0.92, 0.9, 0.85) - lines * 0.55 * step(uv.y, 0.24), textBox);

                // Diffraction rainbow driven by view direction in card space.
                float3 viewOS = TransformWorldToObjectDir(-V);
                float shift = dot(viewOS.xy, float2(1.0, 0.7)) * 2.0;
                float2 pc = uv * _PatternScale;
                float2 cell = floor(pc);
                float2 f = frac(pc) - 0.5;
                float sparkle = step(0.55, Hash21(cell)) * (1.0 - smoothstep(0.05, 0.25, abs(f.x) * abs(f.y) * 12.0 + length(f) * 0.6));
                float diag = 0.5 + 0.5 * sin((uv.x + uv.y) * 90.0);
                float pattern = sparkle * 0.7 + diag * 0.3;
                half3 rainbow = Hue(shift * _RainbowScale + uv.x * 0.8 + uv.y * 1.3 + pattern * 0.15);

                // Glare band sweeps across as the card tilts.
                float glare = exp(-pow((uv.y - 0.5 + uv.x * 0.6 - 0.3 + viewOS.x * 2.5 + viewOS.y * 1.5) * 5.0, 2.0));

                // Foil lives on the background and frame (reverse-holo the emblem a little).
                float foilMask = (1.0 - textBox) * lerp(1.0, 0.35, emblem);
                float angleBoost = 0.35 + 0.65 * saturate(abs(shift) * 1.3);
                half3 foil = rainbow * (0.4 + pattern) * angleBoost * _FoilStrength;

                half3 lit = art * (NdotL * light.color * light.shadowAttenuation * 0.7 + SampleSH(N) * 0.8 + 0.25);
                half3 color = lit + foil * foilMask * 0.9;
                color += _GlareColor.rgb * glare * foilMask * 0.6 * (0.5 + rainbow * 0.5);

                // Gold metallic frame + emblem outline.
                float metalMask = saturate(frame + innerLine + emblemOutline);
                float3 R = reflect(-V, N);
                half3 gold = _FrameColor.rgb * (GlossyEnvironmentReflection(R, 0.2, 1.0) * 1.5 + 0.3 + pow(saturate(dot(N, H)), 60.0) * 3.0 * light.color);
                gold += rainbow * 0.25 * _FoilStrength;
                color = lerp(color, gold, metalMask);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseShadow.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = ShowcaseShadowPositionCS(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
