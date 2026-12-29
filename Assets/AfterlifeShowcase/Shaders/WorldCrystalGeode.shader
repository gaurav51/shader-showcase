// Strange World V: the crystal geode. You drift through a winding cave whose walls have grown
// hexagonal crystals. The wall is unrolled into a grid of angle and depth; each cell grows one
// crystal from its own hash (length, girth, lean and hue), an exact hexagonal prism cut by six
// planes into a point, and the nearest six cells are tested so they can overlap. Facets reflect a
// soft light, light scatters inside toward the tips, and a wave of light runs down the cave.
Shader "StrangeWorlds/Crystal Geode"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Speed ("Drift Speed", Float) = 0.7
        _Radius ("Cave Radius", Float) = 2.7
        [HDR] _Deep ("Crystal Deep", Color) = (0.34, 0.10, 0.85, 1)
        [HDR] _Bright ("Crystal Bright", Color) = (1.25, 0.50, 1.55, 1)
        [HDR] _Rare ("Rare Crystal", Color) = (0.25, 1.35, 1.45, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Skybox" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex VertRealm
            #pragma fragment frag
            #include "AfterlifeCommon.hlsl"

            #define COLS 13.0   // crystals around the cave
            #define ROW 0.95    // spacing along it

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _Speed;
                float _Radius;
                half4 _Deep;
                half4 _Bright;
                half4 _Rare;
            CBUFFER_END

            float2 Path(float z) { return float2(sin(z * 0.17) * 1.3, cos(z * 0.13) * 0.8); }

            static float2 gCell;     // which crystal was nearest
            static float gAlong;     // 0 at its root, 1 at its tip

            float Crystal(float3 p, float len, float w)
            {
                // p.y runs along the crystal; six sides, then six planes meeting in a point
                float2 a = abs(p.xz);
                float hex = max(a.x * 0.8660254 + a.y * 0.5, a.y);
                float side = hex - w;
                float tip = (hex * 1.25 + p.y - len) * 0.6247;
                return max(side, max(tip, -p.y - 1.4));
            }

            float Map(float3 p)
            {
                float3 q = p;
                q.xy -= Path(p.z);
                float r = length(q.xy);
                float ang = atan2(q.y, q.x) / TAU + 0.5;
                float rock = _Radius - r;
                rock = rock > 1.2 ? rock - 0.45 : rock + (Noise3(p * 1.3) - 0.5) * 0.9;
                float d = rock;
                gCell = -1.0;
                gAlong = 0.0;

                float2 grid = float2(ang * COLS, p.z / ROW);
                float2 b = floor(grid - float2(0.5, 1.0));
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float2 c = b + float2(k & 1, k >> 1);
                    float2 id = float2(Mod1(c.x, COLS), c.y);
                    float h = Hash12(id + 3.1);
                    float len = 0.55 + h * h * 1.9;
                    float h2 = Hash12(id + 17.7), h3 = Hash12(id + 41.3);
                    float2 at = c + 0.5 + (float2(h2, h3) - 0.5) * 0.5;
                    float a = (at.x / COLS - 0.5) * TAU;
                    float3 inward = float3(-cos(a), -sin(a), 0.0);
                    float3 root = float3(-inward.xy * (_Radius + 0.15), at.y * ROW);
                    float3 tang = float3(-inward.y, inward.x, 0.0);
                    float3 up = normalize(inward + tang * (h3 - 0.5) * 0.5 + float3(0, 0, 1) * (h2 - 0.5) * 0.7);
                    float3 x = normalize(cross(up, float3(0.0, 0.0, 1.0)));
                    float3 z = cross(x, up);
                    float3 l = q - root;
                    l = float3(dot(l, x), dot(l, up), dot(l, z));
                    float cd = Crystal(l, len, 0.13 + 0.24 * h2 * (0.5 + h));
                    if (cd < d) { d = cd; gCell = id; gAlong = saturate(l.y / len); }
                }
                return d;
            }

            float3 Normal(float3 p, float e)
            {
                float2 k = float2(1, -1);
                return normalize(k.xyy * Map(p + k.xyy * e) + k.yyx * Map(p + k.yyx * e)
                               + k.yxy * Map(p + k.yxy * e) + k.xxx * Map(p + k.xxx * e));
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float z0 = AL_TIME * _Speed;
                float3 ro = float3(Path(z0), z0);
                // turn with the path
                float2 ahead = (Path(z0 + 2.0) - Path(z0)) * 0.5;
                rd = normalize(rd + float3(ahead, 0.0) * rd.z);

                float t = 0.05, d = 0.0, halo = 0.0;
                float2 cell = -1.0;
                float along = 0.0;
                bool hit = false;
                [loop] for (int s = 0; s < 72; s++)
                {
                    float3 p = ro + rd * t;
                    d = Map(p);
                    if (d < 0.002 * t + 0.0005) { hit = true; cell = gCell; along = gAlong; break; }
                    halo += exp(-d * 14.0) * gAlong * 0.012;
                    t += d * 0.8;
                    if (t > 28.0) break;
                }

                float wave = Mod1(AL_TIME * 5.0, 40.0);                                   // light running down the cave
                float3 fog = _Deep.rgb * 0.30;
                float3 col = fog;
                if (hit)
                {
                    float3 p = ro + rd * t;
                    float3 n = Normal(p, 0.0015 + t * 0.0006);
                    float3 L = normalize(float3(Path(p.z + 3.0), p.z + 3.0) - p);
                    float dif = saturate(dot(n, L));
                    float ao = saturate(Map(p + n * 0.35) / 0.35) * 0.7 + 0.3;
                    float dz = p.z - z0;
                    float run = exp(-pow((dz - wave) * 0.45, 2.0)) + exp(-pow((dz - AL_PULSE_AGE * 9.0) * 0.6, 2.0)) * AL_PULSE * 5.0;

                    if (cell.y < -0.5 && cell.x < -0.5)
                    {
                        float g = Fbm3(p * 3.0);
                        float sparkle = pow(abs(Noise3(p * 38.0)), 14.0) * 5.0;
                        col = float3(0.05, 0.04, 0.07) * (0.4 + g * 1.4) * (dif + 0.25) * ao + _Deep.rgb * (sparkle * 0.4 + run * 0.12);
                    }
                    else
                    {
                        float h = Hash12(cell + 71.0);
                        float3 tint = lerp(_Deep.rgb, _Bright.rgb, smoothstep(0.25, 0.9, h));
                        if (h > 0.90) tint = _Rare.rgb;
                        float3 rf = reflect(rd, n);
                        float fres = 0.05 + 0.95 * pow(1.0 - saturate(dot(n, -rd)), 5.0);
                        // flaws inside, seen through the facet along the bent ray
                        float3 bent = refract(rd, n, 0.65);
                        float flaw = Fbm3((p + bent * 0.18) * float3(7.0, 7.0, 7.0)) * 0.6 + Noise3((p + bent * 0.4) * 5.0) * 0.4;
                        float inner = pow(abs(along), 1.6) * 1.1 + 0.10;
                        float3 env = lerp(_Deep.rgb * 0.5, float3(1.5, 1.35, 1.7), pow(saturate(dot(rf, L) * 0.5 + 0.5), 5.0));
                        col = tint * inner * (0.35 + flaw * 1.1) * (0.6 + run * 2.2);
                        col += tint * dif * 0.30 * ao;
                        col += env * fres * 0.9 + pow(saturate(dot(rf, L)), 60.0) * 1.3;
                        col *= 0.55 + 0.45 * ao;
                    }
                    col = lerp(fog, col, exp(-t * 0.075));
                }
                col += lerp(_Deep.rgb, _Bright.rgb, 0.5) * halo * (1.0 + AL_TRIP * 2.0);
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
