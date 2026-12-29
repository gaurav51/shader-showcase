// Strange World III: the pulsar. A neutron star whose magnetic axis is tilted from its spin axis,
// so its two beams sweep the sky like a lighthouse. The magnetosphere is a true dipole: every
// field line obeys r = L sin^2(theta), so L = r / sin^2(theta) is constant along it. Marching the
// volume, light is added wherever L is near one of a few shells and the azimuth is near a line,
// with plasma running along it. Behind hang the ragged filaments of the supernova that made it.
Shader "StrangeWorlds/Pulsar"
{
    Properties
    {
        _Fade ("Fade (set by AfterlifeRig)", Range(0, 1)) = 1
        _Distance ("Camera Distance", Float) = 10
        _Star ("Star Radius", Float) = 0.45
        _Tilt ("Magnetic Tilt (radians)", Range(0, 1.5)) = 0.75
        _Spin ("Spin Speed", Float) = 0.8
        [HDR] _Beam ("Beam", Color) = (1.5, 1.9, 2.8, 1)
        [HDR] _Field ("Field Lines", Color) = (0.30, 0.75, 2.0, 1)
        [HDR] _Filament ("Remnant Filaments", Color) = (1.3, 0.32, 0.16, 1)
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
                float _Distance;
                float _Star;
                float _Tilt;
                float _Spin;
                half4 _Beam;
                half4 _Field;
                half4 _Filament;
            CBUFFER_END

            float3 Remnant(float3 d)
            {
                float3 q = d * 2.6 + float3(0.0, 0.0, AL_TIME * 0.01);
                float w = Fbm3(q);
                float ridge = 1.0 - abs(2.0 * Fbm3(q * 1.7 + w * 2.6) / 0.94 - 1.0);
                float fil = pow(saturate(ridge), 9.0);
                float shell = smoothstep(0.15, 0.95, w * 1.25) * smoothstep(-0.4, 0.8, d.z);
                float3 c = lerp(_Filament.rgb, float3(0.10, 0.55, 0.60), smoothstep(0.35, 0.65, Noise3(q * 1.3 + 9.0)));
                return c * fil * shell * 0.9 + float3(0.10, 0.06, 0.20) * w * w * 0.7;
            }

            half4 frag(VaryingsRealm i) : SV_Target
            {
                float3 rd = normalize(i.viewDirWS);
                float3 ro = float3(0.0, 1.2, -_Distance);
                rd.yz = mul(Rot2(atan2(1.2, _Distance)), rd.yz);

                // magnetic frame: tilted from the spin axis, then carried around it
                float spin = AL_TIME * _Spin;
                float3 m = float3(sin(_Tilt) * cos(spin), cos(_Tilt), sin(_Tilt) * sin(spin));
                float3 u = normalize(cross(m, float3(-sin(spin), 0.0, cos(spin))));
                float3 v = cross(m, u);

                float3 bg = Remnant(rd) + Stars(rd, 180.0) + Stars(rd, 75.0) * 0.7;
                float3 glow = 0;
                float trans = 1.0;

                const int STEPS = 84;
                float t = _Distance - 6.5;
                float dt = 13.0 / STEPS;
                t += dt * Hash12(i.positionCS.xy + frac(AL_TIME) * 61.0);
                [loop] for (int s = 0; s < STEPS; s++)
                {
                    float3 p = ro + rd * t;
                    float r = length(p);
                    if (r < _Star) { trans = 0.0; break; }
                    float c = dot(p, m) / r;
                    float sin2 = max(1.0 - c * c, 1e-3);

                    // closed field lines
                    float shellL = r / sin2;
                    float k = 0;
                    [unroll] for (int j = 0; j < 4; j++)
                    {
                        float x = (shellL - (1.5 + j * 1.25 + j * j * 0.12)) / (0.10 + 0.05 * j);
                        k += exp(-x * x) / (1.0 + j * 0.5);
                    }
                    if (k > 0.004)
                    {
                        float phi = atan2(dot(p, v), dot(p, u));
                        float lines = pow(0.5 + 0.5 * cos(phi * 10.0), 14.0);
                        float flow = 0.45 + 0.9 * pow(0.5 + 0.5 * sin(acos(clamp(c, -1.0, 1.0)) * 14.0 - AL_TIME * 5.0), 4.0);
                        float3 lineCol = lerp(_Field.rgb, float3(1.2, 0.35, 1.6), saturate(shellL * 0.16));
                        glow += lineCol * k * (lines * flow + 0.035) * dt * 1.7;
                    }

                    // beams from the magnetic poles
                    float spread = 0.0016 + 0.0004 * r;
                    float beam = exp(-sin2 / spread) + 0.07 * exp(-sin2 / (spread * 8.0));
                    if (beam > 0.001)
                    {
                        beam *= 0.75 + 0.5 * Noise3(float3(r * 2.2 - AL_TIME * 6.0, c * 3.0, 1.0));
                        glow += _Beam.rgb * beam * dt * 1.1 / (0.6 + r * 0.22);
                    }

                    // striped wind spiralling out along the equator of the spin
                    float rho = length(p.xz);
                    float arm = abs(p.y) < 0.7 ? 0.5 + 0.5 * cos(atan2(p.z, p.x) - spin + rho * 2.6) : 0.0;
                    glow += _Field.rgb * exp(-abs(p.y) * 9.0) * arm * arm * smoothstep(1.2, 2.5, rho) * exp(-rho * 0.45) * dt * 0.45;
                    t += dt;
                }

                float3 col = bg * trans + glow;
                if (trans < 0.5)
                {
                    // the star: a white-hot sphere with a brighter cap at each magnetic pole
                    float b = dot(ro, rd);
                    float h = max(b * b - dot(ro, ro) + _Star * _Star, 0.0);
                    float3 n = (ro + rd * (-b - sqrt(h))) / _Star;
                    float cap = pow(abs(dot(n, m)), 16.0);
                    col += lerp(_Field.rgb, 1.0, 0.35) * (0.25 + 1.1 * pow(Fbm3(n * 6.0), 2.0)) + _Beam.rgb * cap * 2.0;
                }
                float near = length(ro - rd * dot(ro, rd));
                col += _Beam.rgb * (0.045 / (0.05 + near * near)) * 0.22;

                // the soft wash of a beam passing over you
                float facing = max(dot(m, normalize(ro)), dot(-m, normalize(ro)));
                col += _Beam.rgb * smoothstep(0.90, 1.0, facing) * 0.18;
                col += PulseRing(rd, normalize(-ro)) * _Beam.rgb * 0.35;
                return RealmOut(col * (1.0 + AL_TRIP * 0.3), _Fade, i.positionCS.xy);
            }
            ENDHLSL
        }
    }
}
