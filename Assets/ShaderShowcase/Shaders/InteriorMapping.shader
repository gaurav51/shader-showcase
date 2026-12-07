// Interior mapping: a plain box becomes a building full of rooms with real parallax.
// For each window pixel a ray from the camera is traced through an imaginary grid of
// rooms; whichever room plane it hits first (back wall, side wall, floor, ceiling)
// is shaded procedurally. Each room gets its own wallpaper, lights that switch on
// and off, furniture silhouettes, curtains and the odd flickering TV.
// The facade, window frames and glass reflection are drawn around it.
// Technique family: city skylines and skyscrapers in open-world games.
// Use on a box (e.g. the default cube); rooms stay square for any scale.
Shader "ShaderShowcase/InteriorMapping"
{
    Properties
    {
        _RoomSize ("Room Size (m)", Vector) = (0.55, 0.42, 0.55, 0)
        _FacadeColor ("Facade Color", Color) = (0.55, 0.5, 0.52, 1)
        _FrameColor ("Window Frame Color", Color) = (0.12, 0.12, 0.15, 1)
        _RoofColor ("Roof Color", Color) = (0.22, 0.21, 0.24, 1)
        [HDR] _LightColor ("Room Light Color", Color) = (1.8, 1.35, 0.85, 1)
        [HDR] _TVColor ("TV Light Color", Color) = (0.35, 0.6, 1.6, 1)
        _LitRatio ("Lit Room Ratio", Range(0, 1)) = 0.6
        _WindowSize ("Window Size (xy of cell)", Vector) = (0.7, 0.62, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "InteriorForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _RoomSize;
                half4 _FacadeColor;
                half4 _FrameColor;
                half4 _RoofColor;
                half4 _LightColor;
                half4 _TVColor;
                float _LitRatio;
                float4 _WindowSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            float3 ObjectScale()
            {
                return float3(length(unity_ObjectToWorld._m00_m10_m20),
                              length(unity_ObjectToWorld._m01_m11_m21),
                              length(unity_ObjectToWorld._m02_m12_m22));
            }

            // Shades the room interior seen through a window. p = facade point in room units.
            half3 Room(float3 p, float3 dir, float3 nOS, out float roomRand)
            {
                float3 roomId = floor(p - nOS * 0.01);
                float3 local = p - roomId;
                roomRand = Hash31(roomId + 0.37);

                // Ray vs the room's far planes.
                float3 safeDir = (step(0.0, dir) * 2.0 - 1.0) * max(abs(dir), 1e-4);
                float3 t3 = (step(0.0, safeDir) - local) / safeDir;
                float t = min(t3.x, min(t3.y, t3.z));
                float3 hit = local + safeDir * t;

                // Which surface? 0 floor, 1 ceiling, 2 back wall, 3 side wall.
                int axis = t == t3.y ? 1 : (t == t3.x ? 0 : 2);
                int normalAxis = abs(nOS.x) > 0.5 ? 0 : 2;
                int surf = axis == 1 ? (safeDir.y < 0 ? 0 : 1) : (axis == normalAxis ? 2 : 3);

                // Coordinates on the hit surface (u across, v up / depth).
                float across = normalAxis == 0 ? hit.z : hit.x;
                float depth = normalAxis == 0 ? hit.x : hit.z;
                if (nOS.x > 0.5 || nOS.z > 0.5) depth = 1.0 - depth; // 0 at window, 1 at back

                // Per-room palette.
                half3 wall = lerp(half3(0.75, 0.68, 0.58), half3(0.55, 0.65, 0.72), Hash11(roomRand * 13.1));
                wall = lerp(wall, half3(0.72, 0.5, 0.48), step(0.8, Hash11(roomRand * 7.7)));
                half3 col;
                if (surf == 0)
                {
                    // Wooden floor boards.
                    float board = floor(across * 7.0);
                    col = half3(0.42, 0.28, 0.18) * (0.8 + 0.25 * Hash11(board + roomRand * 31.0));
                    col *= 0.85 + 0.15 * step(0.04, frac(across * 7.0));
                }
                else if (surf == 1)
                {
                    col = half3(0.85, 0.83, 0.8);
                }
                else if (surf == 2)
                {
                    // Back wall with wallpaper stripes, a picture and a sofa / desk silhouette.
                    col = wall * (0.92 + 0.08 * step(0.5, frac(across * 10.0 + roomRand)));
                    float pic = step(abs(across - 0.3 - roomRand * 0.4), 0.11) * step(abs(hit.y - 0.62), 0.09);
                    col = lerp(col, lerp(half3(0.2, 0.35, 0.5), half3(0.7, 0.4, 0.2), Hash11(roomRand * 3.3)), pic);
                    float sofa = step(abs(across - 0.5 + (roomRand - 0.5) * 0.3), 0.26) * step(hit.y, 0.26 + 0.08 * step(0.5, Hash11(roomRand * 5.0)));
                    col = lerp(col, half3(0.12, 0.1, 0.12), sofa);
                }
                else
                {
                    // Side walls darken toward the window.
                    col = wall * 0.85;
                    float shelf = step(abs(hit.y - 0.5), 0.02) * step(0.45, depth);
                    col = lerp(col, half3(0.3, 0.2, 0.15), shelf);
                }

                // Lighting: lit rooms get a warm ceiling lamp; dark rooms may have a TV glow.
                float cycle = floor(_Time.y * 0.12 + roomRand * 9.0);
                bool lit = Hash11(roomRand * 17.0 + cycle) < _LitRatio;
                float3 lampPos = float3(0.5, 0.95, 0.5);
                float lamp = saturate(1.25 - length(float3(hit.x, hit.y, hit.z) - lampPos) * 0.9);
                half3 light;
                if (lit)
                    light = _LightColor.rgb * (0.35 + lamp * 0.9);
                else if (Hash11(roomRand * 23.0) < 0.3)
                    light = _TVColor.rgb * (0.12 + 0.18 * Hash11(floor(_Time.y * 12.0) + roomRand)) * (1.0 - depth * 0.5);
                else
                    light = half3(0.03, 0.035, 0.06);
                col *= light;
                // Contact darkening in the corners.
                float2 suv = surf <= 1 ? float2(across, depth) : (surf == 2 ? float2(across, hit.y) : float2(depth, hit.y));
                float2 edge = min(suv, 1.0 - suv);
                col *= 0.75 + 0.25 * saturate(min(edge.x, edge.y) * 8.0);
                return col;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 nOS = round(i.normalOS);
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float NdotL = saturate(dot(N, light.direction));
                half3 ambient = SampleSH(N);

                if (nOS.y > 0.5 || nOS.y < -0.5)
                {
                    half3 roof = _RoofColor.rgb * (0.9 + 0.1 * ValueNoise2D(i.positionOS.xz * 40.0));
                    half3 c = roof * (NdotL * light.shadowAttenuation * light.color + ambient);
                    return half4(MixFog(c, i.fogFactor), 1);
                }

                // Room-unit coordinates, origin at the box corner so rooms align with the edges.
                float3 scale = ObjectScale();
                float3 p = (i.positionOS + 0.5) * scale / _RoomSize.xyz;
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 camP = (camOS + 0.5) * scale / _RoomSize.xyz;
                float3 dir = normalize(p - camP);

                // Facade cell coordinates.
                float2 fuv = abs(nOS.x) > 0.5 ? float2(p.z, p.y) : float2(p.x, p.y);
                float2 cell = frac(fuv);
                float2 halfWin = _WindowSize.xy * 0.5;
                float2 dWin = abs(cell - float2(0.5, 0.45)) - halfWin;
                float window = step(max(dWin.x, dWin.y), 0.0);
                float frame = step(max(dWin.x, dWin.y), 0.035) - window;
                // Mullion down the middle of the window.
                frame = max(frame, window * step(abs(cell.x - 0.5), 0.012));

                // Facade: concrete with a floor band, lit by the sun.
                half3 facade = _FacadeColor.rgb * (0.9 + 0.1 * ValueNoise2D(fuv * 9.0));
                facade *= 1.0 - 0.18 * step(cell.y, 0.08);
                half3 facadeLit = facade * (NdotL * light.shadowAttenuation * light.color + ambient);
                half3 frameLit = _FrameColor.rgb * (NdotL * light.shadowAttenuation * light.color + ambient) + 0.02;

                float roomRand;
                half3 interior = Room(p, dir, nOS, roomRand);

                // Curtains drawn partly across some windows, lit from inside.
                float curtainAmt = Hash11(roomRand * 41.0) * 0.45;
                float wx = (cell.x - (0.5 - halfWin.x)) / (2.0 * halfWin.x);
                float curtain = step(wx, curtainAmt * 0.5) + step(1.0 - curtainAmt * 0.5, wx);
                half3 curtainCol = lerp(half3(0.8, 0.3, 0.25), half3(0.85, 0.8, 0.6), Hash11(roomRand * 9.0));
                curtainCol *= 0.8 + 0.2 * sin(wx * 90.0);
                interior = lerp(interior, curtainCol * (Luminance(interior) * 1.5 + 0.05), saturate(curtain));

                // Glass: fresnel reflection on top of the interior.
                float fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(N, V)), 5.0);
                half3 env = GlossyEnvironmentReflection(reflect(-V, N), 0.08, 1.0);
                half3 glass = lerp(interior, env, fresnel);

                half3 color = facadeLit;
                color = lerp(color, glass, window * (1.0 - frame));
                color = lerp(color, frameLit, frame);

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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
