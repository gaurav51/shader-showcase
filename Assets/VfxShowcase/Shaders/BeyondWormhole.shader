// A wormhole you can see through. Light is traced along true geodesics of the Ellis wormhole,
// ds^2 = dl^2 + (b^2 + l^2) dOmega^2, where l runs from our side (positive) through the throat to
// the far side (negative). Rays with little angular momentum fall through and see another universe,
// squeezed whole into the sphere; the rest swing round and show our own sky, bent into arcs.
Shader "VfxShowcase/BeyondWormhole"
{
    Properties
    {
        _Throat ("Throat Radius", Range(0.05, 0.7)) = 0.55
        [HDR] _GasA ("Far Universe A", Color) = (0.95, 0.26, 0.05, 1)
        [HDR] _GasB ("Far Universe B", Color) = (0.03, 0.26, 0.40, 1)
        [HDR] _Rim ("Rim Light", Color) = (1.1, 1.7, 2.8, 1)
        _TimeOffset ("Time Offset (s)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Front

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OrbVert
            #pragma fragment frag
            #include "BeyondCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Throat;
                half4 _GasA, _GasB, _Rim;
                float _TimeOffset;
            CBUFFER_END

            // Our own sky in a bent direction, read from the screen. Directions that leave the screen are
            // folded back into it, so the picture has no seam and never runs out.
            float3 HomeSky(float3 dirOS)
            {
                float3 v = TransformWorldToViewDir(TransformObjectToWorldDir(dirOS));
                float2 ndc = v.xy * float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11) / max(-v.z, 0.35);
                float2 uv = float2(ndc.x, ndc.y * _ProjectionParams.x) * 0.5 + 0.5;
                return SampleSceneColor(1.0 - abs(frac(uv * 0.5) * 2.0 - 1.0));
            }

            half4 frag(OrbVaryings i) : SV_Target
            {
                float3 ro = i.ro, rd = normalize(i.toFrag);
                float t0, t1;
                if (!OrbSpan(ro, rd, i.positionCS, t0, t1)) return 0;
                float time = _Time.y + _TimeOffset;

                float3 p0 = ro + rd * t0;
                float r0 = max(length(p0), _Throat + 1e-3);
                float3 er = p0 / length(p0);
                float vr = dot(rd, er);
                float3 side = rd - er * vr;
                float vs = length(side);
                float3 ep = side / max(vs, 1e-5);
                float b2 = _Throat * _Throat;
                float L = r0 * vs;                       // conserved angular momentum = impact parameter
                float l = sqrt(r0 * r0 - b2), p = vr, phi = 0.0;
                float lMax = sqrt(1.0 - b2), glow = 0.0;

                [loop] for (int k = 0; k < 110; k++)
                {
                    float h = 0.014 + 0.035 * abs(l);
                    float g = b2 + l * l;
                    p += 0.5 * h * L * L * l / (g * g);
                    l += h * p;
                    g = b2 + l * l;
                    phi += h * L / g;
                    p += 0.5 * h * L * L * l / (g * g);
                    // faint plasma clinging to the throat
                    float3 at = er * cos(phi) + ep * sin(phi);
                    glow += h * exp(-l * l * 60.0) * Ridged3D(at * 5.0 + float3(0, time * 0.25, l * 3.0), 5.0);
                    if (l < -lMax || (l > lMax && p > 0.0)) break;
                }

                float3 outR = er * cos(phi) + ep * sin(phi);
                float3 outP = ep * cos(phi) - er * sin(phi);
                float r = sqrt(b2 + l * l);
                float3 dir = normalize(outR * abs(p) + outP * (L / r));
                float3 col;
                if (l < 0.0)
                {
                    dir.z = -dir.z;                          // straight in is straight ahead on the far side, image upright
                    // sway the far universe so the lensing is always in motion
                    float2x2 spin = Rot2(0.45 * sin(time * 0.13));
                    dir.xz = mul(spin, dir.xz);
                    col = AlienWorld(float3(-0.9, -0.2, -3.4), dir, _GasA.rgb, _GasB.rgb, 0.9, time);
                }
                else col = HomeSky(dir);

                float crit = (L - _Throat) / 0.006;
                col += _Rim.rgb * (exp(-crit * crit) * 0.55 + glow * 0.22 + 0.03 * exp(-abs(L - _Throat) * 12.0));
                float alpha = smoothstep(1.0, 0.94, length(ro - rd * dot(ro, rd)));
                return half4(max(col, 0.0), dot(ro, ro) < 1.0 ? 1.0 : alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
