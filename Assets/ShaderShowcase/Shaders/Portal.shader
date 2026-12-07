// Swirling dimensional portal: polar-coordinate vortex with seamless 3D noise,
// a fake depth tunnel, bright event-horizon rim and orbiting sparks.
// Technique family: puzzle-platformers, dungeon gates, sci-fi rifts.
// Designed for a quad / disc with 0..1 UVs.
Shader "ShaderShowcase/Portal"
{
    Properties
    {
        [HDR] _ColorA ("Outer Color", Color) = (1.3, 0.12, 2.2, 1)
        [HDR] _ColorB ("Inner Color", Color) = (0.08, 0.9, 1.9, 1)
        [HDR] _CoreColor ("Core Color", Color) = (3, 2.4, 4, 1)
        [HDR] _RimColor ("Rim Color", Color) = (5, 2, 7, 1)
        _Twist ("Twist", Range(0, 6)) = 2.2
        _Speed ("Spin Speed", Float) = 1.2
        _TunnelSpeed ("Tunnel Speed", Float) = 0.8
        _Radius ("Radius", Range(0.3, 1)) = 0.92
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Portal"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ShowcaseNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA;
                half4 _ColorB;
                half4 _CoreColor;
                half4 _RimColor;
                float _Twist;
                float _Speed;
                float _TunnelSpeed;
                float _Radius;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p) / _Radius;
                float a = atan2(p.y, p.x);
                float t = _Time.y;

                // Swirl angle grows toward the centre; sample noise on a circle so it never seams.
                float swirl = a + _Twist / (r + 0.15) - t * _Speed;
                float depth = 1.0 / (r + 0.08);          // fake tunnel depth
                float3 q = float3(cos(swirl) * 1.5, sin(swirl) * 1.5, depth * 0.6 - t * _TunnelSpeed);
                float n = Fbm3D(q * 1.4);
                float streaks = pow(saturate(Fbm3D(q * float3(1.0, 1.0, 3.0) + 7.3)), 2.0);

                half3 col = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.25, 0.75, n + (1.0 - r) * 0.3));
                col *= 0.15 + n * 0.9 + streaks * 1.4;
                // Darken mid-depths so the tunnel reads as a hole, not a light.
                col *= lerp(0.35, 1.0, smoothstep(0.1, 0.85, r));

                // Bright core and rim.
                float core = exp(-r * r * 45.0);
                col += _CoreColor.rgb * core;
                float rim = exp(-pow((r - 1.0) * 14.0, 2.0)) * (0.8 + 0.4 * sin(a * 12.0 + t * 6.0));
                col += _RimColor.rgb * rim;

                // Orbiting sparks just outside the rim.
                float sparkAngle = frac((a / 6.2831853) * 24.0 + t * 0.6);
                float sparkCell = floor((a / 6.2831853) * 24.0 + t * 0.6);
                float sparkR = 1.02 + Hash11(sparkCell) * 0.1 + 0.03 * sin(t * 3.0 + sparkCell);
                float spark = (1.0 - smoothstep(0.0, 0.08, abs(sparkAngle - 0.5))) * exp(-pow((r - sparkR) * 40.0, 2.0));
                col += _RimColor.rgb * spark * 2.0;

                float alpha = saturate(1.0 - smoothstep(0.96, 1.0, r)) ;
                alpha = max(alpha, saturate(rim + spark));
                // Pre-multiplied output: vortex is opaque-ish, edge glow additive.
                return half4(col * max(alpha, rim + spark), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
