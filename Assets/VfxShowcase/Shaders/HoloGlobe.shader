// Holographic planet projection on a sphere. Continents come from fbm on the sphere direction and
// are drawn as a dot matrix on a latitude/longitude grid (dots shrink towards the poles so they
// keep their spacing). Graticule lines, a bright fresnel shell, horizontal scanlines, a sweeping
// scan band, city lights that blink on the land and occasional glitch bands sell the projector
// look. Back faces are drawn dimmer so the far side shows through. Additive.
// Technique family: holograms, sci-fi UI, radar, tactical maps, scanners.
Shader "VfxShowcase/HoloGlobe"
{
    Properties
    {
        [HDR] _Color ("Hologram Colour", Color) = (0.2, 1.4, 2.4, 1)
        [HDR] _LandColor ("Land Colour", Color) = (0.5, 2.2, 2.8, 1)
        [HDR] _CityColor ("City Lights", Color) = (3, 2, 0.8, 1)
        [HDR] _ScanColor ("Scan Band", Color) = (1, 3, 4, 1)
        _DotDensity ("Dot Density", Float) = 70
        _LandThreshold ("Land Threshold", Range(0.3, 0.7)) = 0.5
        _GridLines ("Graticule Lines", Float) = 12
        _SpinSpeed ("Spin Speed", Float) = 0.15
        _Glitch ("Glitch", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HoloForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../ShaderShowcase/Shaders/ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _LandColor;
                half4 _CityColor;
                half4 _ScanColor;
                float _DotDensity;
                float _LandThreshold;
                float _GridLines;
                float _SpinSpeed;
                float _Glitch;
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
                float3 p = v.positionOS.xyz;
                // Glitch: occasional horizontal slice offsets.
                float band = floor(p.y * 18.0 + floor(_Time.y * 7.0) * 3.7);
                float g = step(0.93, Hash11(band + floor(_Time.y * 5.0))) * _Glitch;
                p.x += g * 0.06 * (Hash11(band * 1.7) - 0.5);
                VertexPositionInputs pi = GetVertexPositionInputs(p);
                o.positionCS = pi.positionCS;
                o.positionWS = pi.positionWS;
                o.dirOS = normalize(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(pi.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = _Time.y;
                float3 d = i.dirOS;
                float lon = atan2(d.z, d.x) + t * _SpinSpeed;
                float lat = asin(clamp(d.y, -1.0, 1.0));
                // Spun direction for the land lookup so continents rotate with the grid.
                float3 sd = float3(cos(lon) * cos(lat), sin(lat), sin(lon) * cos(lat));

                float land = Fbm3D(sd * 1.8 + 4.0);
                float isLand = smoothstep(_LandThreshold - 0.02, _LandThreshold + 0.02, land);
                float coast = 1.0 - smoothstep(0.0, 0.025, abs(land - _LandThreshold));

                // Dot matrix on the lat/long grid.
                float rows = _DotDensity * 0.5;
                float latCell = lat / 3.14159 * rows;
                float cols = max(floor(_DotDensity * cos(floor(latCell) / rows * 3.14159)), 4.0);
                float lonCell = lon / 6.28318 * cols;
                float2 f = float2(frac(lonCell), frac(latCell)) - 0.5;
                float dots = smoothstep(0.32, 0.18, length(f));

                // Graticule.
                float gl = _GridLines;
                float latLine = 1.0 - smoothstep(0.0, 0.035, abs(frac(lat / 3.14159 * gl) - 0.5) * 2.0 - 0.93);
                float lonLine = 1.0 - smoothstep(0.0, 0.035, abs(frac(lon / 6.28318 * gl * 2.0) - 0.5) * 2.0 - 0.93);
                float grid = saturate(max(latLine, lonLine)) * 0.35;

                // City lights blinking on land cells.
                float2 cellId = float2(floor(lonCell), floor(latCell));
                float city = step(0.9, Hash21(cellId)) * isLand * (0.5 + 0.5 * sin(t * 3.0 + Hash21(cellId + 5.0) * 40.0));

                float3 N = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float fres = pow(1.0 - saturate(abs(dot(N, V))), 2.5);

                float scanlines = 0.75 + 0.25 * sin(i.positionWS.y * 140.0 - t * 6.0);
                float sweep = frac(t * 0.18);
                float band = exp(-abs(d.y * 0.5 + 0.5 - sweep) * 40.0);
                float flicker = 0.92 + 0.08 * ValueNoise2D(float2(t * 20.0, 0.0));

                float3 col = _Color.rgb * (grid + fres * 1.2 + 0.05)
                           + _LandColor.rgb * dots * isLand * 0.9
                           + _LandColor.rgb * coast * 0.8
                           + _Color.rgb * dots * (1.0 - isLand) * 0.06
                           + _CityColor.rgb * city * dots
                           + _ScanColor.rgb * band * (0.3 + isLand);
                col *= scanlines * flicker * (front ? 1.0 : 0.35);
                col = MixFogColor(col, float3(0, 0, 0), i.fogFactor);
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
