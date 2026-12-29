Shader "Vertigo/Block"
{
    // The architecture. Each box carries its face coordinates in metres, its face size and a pattern number, so one
    // material draws plain concrete, running walls, slides, ledges and distant towers.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "VertigoCommon.hlsl"
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            struct Attributes { float4 posOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float4 face : TEXCOORD0; float4 info : TEXCOORD1; };
            struct Varyings { float4 posCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float4 color : COLOR; float4 face : TEXCOORD2; nointerpolation float4 info : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.posWS = TransformObjectToWorld(v.posOS.xyz);
                o.posCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color; o.face = v.face; o.info = v.info;
                return o;
            }

            float Edge(float x) { return saturate(0.5 - x / max(fwidth(x), 1e-4)); }     // antialiased x < 0

            // arrowheads travelling along +a
            float Chevrons(float a, float b, float pitch, float width, float speed)
            {
                float k = (a - _Time.y * speed + abs(b) * 0.8) / pitch, w = max(fwidth(k), 1e-4);
                float d = abs(frac(k) - 0.5) - 0.17;
                return saturate(0.5 - d / w) * Edge(abs(b) - width) * saturate(0.5 / w - 1.0);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float2 p = i.face.xy, size = i.face.zw;             // metres from the middle of the face, half size
                float pattern = i.info.x, seed = i.info.y;
                bool top = i.info.z > 0.5, side = i.info.z < 0.5 && i.info.z > -0.5;
                float2 q = size - abs(p);
                float edge = min(q.x, q.y);

                // concrete: panels with thin seams, each cast a touch differently, darker streaks under the lip
                float2 cell = (p + size) / 2.5, near = abs(frac(cell - 0.5) - 0.5) * 2.5, w = fwidth(p) + 1e-4;
                float seam = max(1.0 - smoothstep(0.012, 0.012 + w.x * 1.5, near.x), 1.0 - smoothstep(0.012, 0.012 + w.y * 1.5, near.y));
                seam *= saturate(0.10 / max(w.x, w.y)) * step(0.3, edge);
                float3 c = i.color.rgb * (0.95 + 0.09 * Hash(floor(cell) + seed));
                c *= 1.0 - 0.07 * Fbm(p * 1.7 + seed, 3) - 0.28 * seam;
                if (side) c *= 1.0 - 0.14 * Noise(float2(p.x * 2.3 + seed, p.y * 0.12)) * saturate((p.y + size.y) / (size.y * 2.0));
                c = lerp(c, min(c * 1.25, 1.0), 1.0 - smoothstep(0.03, 0.07, edge));

                float3 glow = 0.0;
                float inner = Edge(0.16 - edge);
                if (pattern > 0.5 && pattern < 1.5 && side)          // run along me
                {
                    float3 coral = float3(0.95, 0.27, 0.13);
                    float mark = Chevrons(p.x, frac(p.y / 3.0 + 0.5) * 3.0 - 1.5, 3.0, 1.05, 3.0) * inner;
                    c = lerp(c, coral, inner * 0.92);
                    c = lerp(c, float3(1.0, 0.86, 0.72), mark);
                    glow = float3(1.0, 0.42, 0.2) * mark * 0.55;
                }
                else if (pattern > 1.5 && pattern < 2.5 && top)      // slide down me
                {
                    float mark = Chevrons(p.y, p.x, 3.2, min(size.x - 0.5, 1.8), 5.0) * inner;
                    c = lerp(c, float3(0.33, 0.24, 0.80), inner * 0.9);
                    c = lerp(c, float3(0.86, 0.82, 1.0), mark);
                    glow = float3(0.55, 0.42, 1.0) * mark * 0.6;
                }
                else if (pattern > 2.5 && pattern < 3.5 && side)     // kick off me
                {
                    float mark = Chevrons(p.y, p.x, 2.4, min(size.x - 0.4, 1.2), 2.2) * inner;
                    c = lerp(c, float3(0.93, 0.22, 0.34), inner * 0.92);
                    c = lerp(c, float3(1.0, 0.84, 0.80), mark);
                    glow = float3(1.0, 0.32, 0.36) * mark * 0.55;
                }
                else if (pattern > 3.5 && pattern < 4.5)             // grab my edge
                {
                    float lip = side ? size.y - p.y : edge;
                    float band = Edge(lip - (side ? 0.45 : 0.3));
                    float stripe = Edge(abs(frac((p.x + (side ? p.y : 0.0)) * 0.9) - 0.5) - 0.25);
                    c = lerp(c, lerp(float3(1.0, 0.68, 0.06), float3(0.10, 0.11, 0.17), side ? stripe : 0.0), band);
                    glow = float3(1.0, 0.62, 0.1) * band * (side ? (1.0 - stripe) * 0.35 : 0.25);
                }
                else if (pattern > 4.5 && side)                      // distant tower
                {
                    float2 g = (p + size) / float2(3.0, 4.0), f = abs(frac(g) - 0.5);
                    float2 fw = fwidth(g) + 1e-4;
                    float win = saturate(0.5 - (f.x - 0.30) / fw.x) * saturate(0.5 - (f.y - 0.22) / fw.y) * step(1.0, edge);
                    win = lerp(win, 0.26, saturate(max(fw.x, fw.y) * 1.4 - 0.3));
                    float lit = step(0.80, Hash(floor(g) + seed * 3.1));
                    c = lerp(c, float3(0.16, 0.22, 0.32), win * 0.75);
                    glow = float3(1.0, 0.62, 0.30) * win * lit * 1.1;
                }

                c = Light3(c, n, i.posWS, i.posCS, 0.0) + glow;
                return float4(Haze(c, i.posWS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment DepthFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex PlainVert
            #pragma fragment NormalFrag
            #include "VertigoPasses.hlsl"
            ENDHLSL
        }
    }
}
