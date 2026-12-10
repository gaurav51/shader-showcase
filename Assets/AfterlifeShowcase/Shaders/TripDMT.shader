// Trip II: DMT, breakthrough. Told in the order people often report it, on the realm's own clock:
// first the "chrysanthemum", a pulsing radial bloom of layered petals that fills the view; then a
// breakthrough flash; then a hyperspace dome: a hollow cut through an octahedral KIFS fractal
// (abs, sort coordinates, rotate, scale), so every wall is a jewel-coloured kaleidoscope, with a
// self-transforming jewel turning at the centre and ornament lines crawling over the surfaces.
Shader "Psychedelics/DMT"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _RealmAge ("Realm Age (set by AfterlifeRig)", Float) = 0
        _Breakthrough ("Breakthrough At (s)", Float) = 8
        _DomeRadius ("Dome Radius", Float) = 3.4
        [HDR] _Jewel ("Jewel Glow", Color) = (2.4, 1.2, 2.8, 1)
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

            CBUFFER_START(UnityPerMaterial)
                float _Fade;
                float _RealmAge;
                float _Breakthrough;
                float _DomeRadius;
                half4 _Jewel;
            CBUFFER_END

            float3 Chrysanthemum(float3 rd, float age)
            {
                if (rd.z <= 0.0) return 0;
                float2 q = rd.xy / rd.z;
                float r = length(q);
                float a = atan2(q.y, q.x);
                float lr = log(r + 1e-4) - age * 0.35;   // petals stream outward
                float3 col = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float band = frac(lr * 1.4 + k / 6.0);
                    float n = 8.0 + k * 4.0;
                    float rot = (k % 2 == 0 ? 1.0 : -1.0) * age * 0.3 + k;
                    float petal = abs(cos((a + rot) * n * 0.5));
                    float shape = smoothstep(0.02, 0.0, band - petal * 0.8 - 0.05) * smoothstep(0.0, 0.08, band);
                    float3 c = Palette(k * 0.17 + age * 0.05, float3(0.55, 0.35, 0.45), float3(0.5, 0.45, 0.5), float3(1, 1, 1), float3(0.0, 0.2, 0.45));
                    col = lerp(col, c * (0.6 + petal), shape);
                    col += c * exp(-abs(band - petal * 0.8 - 0.05) * 60.0) * 0.6;
                }
                col += float3(2.5, 2.0, 1.6) * exp(-r * 12.0);
                return col * (1.0 + 0.3 * sin(age * 6.0));
            }

            float Kifs(float3 p, float scale, float3 offset, float2 rot, int iters, out float trap)
            {
                trap = 1e5;
                float s = 1.0;
                [loop] for (int i = 0; i < iters; i++)
                {
                    p = abs(p);
                    if (p.x < p.y) p.xy = p.yx;
                    if (p.x < p.z) p.xz = p.zx;
                    if (p.y < p.z) p.yz = p.zy;
                    p.xy = mul(Rot2(rot.x), p.xy);
                    p.yz = mul(Rot2(rot.y), p.yz);
                    p = p * scale - offset * (scale - 1.0);
                    s *= scale;
                    trap = min(trap, dot(p, p));
                }
                float3 b = abs(p) - 1.0;
                return (length(max(b, 0.0)) + min(max(b.x, max(b.y, b.z)), 0.0)) / s;
            }

            static float s_Morph;

            // mat: 0 dome, 1 jewel
            float Map(float3 p, out float trap, out float mat)
            {
                float t1;
                float2 rot = float2(0.25 + 0.1 * sin(s_Morph * 0.3), 0.15 + 0.08 * cos(s_Morph * 0.23)) * (1.0 + AL_TRIP);
                float dome = Kifs(p * 0.5, 2.0, float3(1.3, 1.1, 0.9), rot, 7, t1) * 2.0;
                dome = max(dome, _DomeRadius - length(p));

                float3 jp = p - float3(0, 0, 2.2);
                jp.xz = mul(Rot2(AL_TIME * 0.4), jp.xz);
                jp.xy = mul(Rot2(AL_TIME * 0.3), jp.xy);
                float t2;
                float jewel = Kifs(jp * 3.0, 2.2, float3(1.0, 1.0, 1.0), float2(s_Morph * 0.2, 0.3), 5, t2) / 3.0;
                jewel = max(jewel, length(jp) - 0.55);
                mat = jewel < dome ? 1.0 : 0.0;
                trap = jewel < dome ? t2 : t1;
                return min(dome, jewel);
            }

            float MapD(float3 p) { float a, b; return Map(p, a, b); }

            float3 Normal(float3 p, float e)
            {
                const float2 k = float2(1, -1);
                return normalize(k.xyy * MapD(p + k.xyy * e) + k.yyx * MapD(p + k.yyx * e) +
                                 k.yxy * MapD(p + k.yxy * e) + k.xxx * MapD(p + k.xxx * e));
            }

            float3 Hyperspace(float3 rd)
            {
                float t = 0.05, trap = 0, mat = 0;
                bool hit = false;
                int steps = 0;
                float3 glow = 0;
                [loop] for (steps = 0; steps < 100; steps++)
                {
                    float3 p = rd * t;
                    float d = Map(p, trap, mat);
                    glow += Spectrum(t * 0.1 + AL_TIME * 0.05) * exp(-max(d, 0.0) * 20.0) * 0.008;
                    if (d < 0.0008 * t) { hit = true; break; }
                    t += d * 0.8;
                    if (t > 12.0) break;
                }
                float3 col = float3(0.03, 0.0, 0.05);
                if (hit)
                {
                    float3 p = rd * t;
                    float3 n = Normal(p, 0.0006 * t + 0.0004);
                    float ao = saturate(1.0 - steps / 100.0);
                    float fres = pow(1.0 - saturate(dot(n, -rd)), 3.0);
                    // jewel tones: emerald, ruby, sapphire, gold chosen by the orbit trap
                    float h = frac(log(trap + 1.0) * 1.6 + dot(p, float3(0.13, 0.21, 0.08)) + AL_TIME * 0.03 * (1.0 + AL_TRIP * 2.0));
                    float3 jewel = h < 0.25 ? float3(0.1, 0.9, 0.5) : (h < 0.5 ? float3(1.0, 0.1, 0.3) : (h < 0.75 ? float3(0.15, 0.35, 1.0) : float3(1.0, 0.75, 0.2)));
                    float ornament = exp(-trap * 4.0) * (0.6 + 0.4 * sin(AL_TIME * 3.0 + trap * 10.0));
                    float diff = saturate(dot(n, normalize(-p + float3(0, 1, 0)))) * 0.7 + 0.3;
                    col = jewel * diff * ao * 0.9 + fres * Spectrum(fres + AL_TIME * 0.1) * 0.8 + jewel * ornament * 1.5;
                    if (mat > 0.5) col = col * 1.5 + _Jewel.rgb * fres * 2.0;
                    col = lerp(col, float3(0.1, 0.02, 0.15), 1.0 - exp(-t * 0.06));
                }
                return col + glow;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float age = max(_RealmAge, 0.0);
                s_Morph = AL_TIME;
                float bt = _Breakthrough;
                float pre = 1.0 - smoothstep(bt - 0.6, bt + 0.4, age);
                float flash = exp(-pow((age - bt) * 2.2, 2.0));
                float3 col = 0;
                if (pre > 0.001) col += Chrysanthemum(rd, age) * pre;
                if (pre < 0.999) col += Hyperspace(rd) * (1.0 - pre);
                col += float3(3.0, 2.8, 3.2) * flash;
                col += PulseRing(rd, float3(0, 0, 1)) * _Jewel.rgb * 0.5;
                return RealmOut(col, _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
