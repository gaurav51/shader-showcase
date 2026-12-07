// Ray-marched liquid metal: a signed-distance field of orbiting spheres merged with
// a smooth minimum, marched per pixel inside a cube, with reflections, a coloured
// thin-film sheen, rim light and correct depth output so it intersects the world.
// Technique family: T-1000 style liquid metal, slime bosses, magic goo, menus.
// Use with a unit cube (the field lives inside it).
Shader "ShaderShowcase/RaymarchMetaballs"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.85, 0.87, 0.95, 1)
        [HDR] _SheenA ("Sheen Color A", Color) = (0.2, 0.9, 1.6, 1)
        [HDR] _SheenB ("Sheen Color B", Color) = (1.6, 0.3, 1.2, 1)
        _Smoothness ("Blob Merge Smoothness", Range(0.01, 0.3)) = 0.13
        _Speed ("Animation Speed", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "DisableBatching" = "True" }

        Pass
        {
            Name "Raymarch"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SheenA;
                half4 _SheenB;
                float _Smoothness;
                float _Speed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionOS : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            float SMin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float Map(float3 p)
            {
                float t = _Time.y * _Speed;
                float d = length(p) - 0.16;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float fk = k;
                    float3 c = float3(sin(t * (0.7 + fk * 0.13) + fk * 1.7),
                                      cos(t * (0.9 + fk * 0.11) + fk * 2.3),
                                      sin(t * (0.5 + fk * 0.17) + fk * 0.9)) * 0.24;
                    float r = 0.07 + 0.035 * (k % 3);
                    d = SMin(d, length(p - c) - r, _Smoothness);
                }
                return d;
            }

            float3 CalcNormal(float3 p)
            {
                const float e = 0.0015;
                return normalize(float3(
                    Map(p + float3(e, 0, 0)) - Map(p - float3(e, 0, 0)),
                    Map(p + float3(0, e, 0)) - Map(p - float3(0, e, 0)),
                    Map(p + float3(0, 0, e)) - Map(p - float3(0, 0, e))));
            }

            half4 frag(Varyings i, out float depth : SV_Depth) : SV_Target
            {
                float3 camOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rd = normalize(i.positionOS - camOS);
                float3 p = i.positionOS;
                bool hit = false;
                [loop] for (int s = 0; s < 80; s++)
                {
                    float d = Map(p);
                    if (d < 0.0008) { hit = true; break; }
                    p += rd * d;
                    if (any(abs(p) > 0.501)) break;
                }
                clip(hit ? 1.0 : -1.0);

                float3 positionWS = TransformObjectToWorld(p);
                float4 hitCS = TransformWorldToHClip(positionWS);
                depth = hitCS.z / hitCS.w;

                float3 N = normalize(TransformObjectToWorldNormal(CalcNormal(p)));
                float3 V = normalize(GetWorldSpaceViewDir(positionWS));
                float NdotV = saturate(dot(N, V));
                Light light = GetMainLight(TransformWorldToShadowCoord(positionWS));

                float3 R = reflect(-V, N);
                half3 env = GlossyEnvironmentReflection(R, 0.08, 1.0);
                float fresnel = 0.35 + 0.65 * pow(1.0 - NdotV, 4.0);

                // Oil-slick sheen sliding over the metal.
                float film = (1.0 - NdotV) * 1.5 + p.y * 2.0 + _Time.y * 0.2;
                half3 sheen = lerp(_SheenA.rgb, _SheenB.rgb, 0.5 + 0.5 * sin(film * 6.2831853));

                half3 color = _BaseColor.rgb * (env * fresnel * 2.6 + SampleSH(N) * 0.35);
                color += sheen * pow(1.0 - NdotV, 2.0) * 0.6;
                float3 H = normalize(light.direction + V);
                color += light.color * pow(saturate(dot(N, H)), 300.0) * 6.0 * light.shadowAttenuation;
                color += _BaseColor.rgb * saturate(dot(N, light.direction)) * light.color * 0.15;

                color = MixFog(color, ComputeFogFactor(hitCS.z));
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
