// Shooter minimap / radar. The sprite is the map: it is cut to a circle, tinted, rotated and
// zoomed about the centre, with range rings, a sweeping scan line, blips that light up as the
// sweep passes, compass ticks, a rim and a player arrow. Drive _Rotation from the camera yaw.
Shader "UI/Game/Radar"
{
    Properties
    {
        [PerRendererData] _MainTex ("Map", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Map)]
        _MapBrightness ("Map Brightness", Range(0, 2)) = 0.85
        _MapTint ("Map Tint", Range(0, 1)) = 0.5
        _Zoom ("Zoom", Range(0.25, 4)) = 1
        _Rotation ("Map Rotation", Range(-180, 180)) = 0
        [HDR] _RadarColor ("Radar", Color) = (0.3, 1.2, 0.9, 1)
        _Rings ("Range Rings", Range(0, 8)) = 3
        _Grid ("Grid Strength", Range(0, 1)) = 0.4

        [Header(Sweep)]
        _SweepSpeed ("Turns Per Second", Range(-2, 2)) = 0.3
        _SweepTrail ("Trail Length", Range(0.02, 1)) = 0.25
        _Sweep ("Sweep Strength", Range(0, 3)) = 1

        [Header(Blips)]
        [HDR] _BlipColor ("Blips", Color) = (1.6, 0.35, 0.3, 1)
        _Blips ("Blip Count", Range(0, 12)) = 6
        _BlipSize ("Blip Size (px)", Range(1, 12)) = 4
        _Seed ("Seed", Float) = 3

        [Header(Frame)]
        _Border ("Border (px)", Range(0, 16)) = 4
        _BorderColor ("Border", Color) = (0.85, 0.95, 1, 1)
        _Ticks ("Compass Ticks", Range(0, 1)) = 0.8
        [ToggleUI] _Player ("Player Arrow", Float) = 1

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [HideInInspector] [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex UIVert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "Assets/UIShaders/Shaders/UIGame.cginc"

            float _MapBrightness;
            float _MapTint;
            float _Zoom;
            float _Rotation;
            half4 _RadarColor;
            float _Rings;
            float _Grid;
            float _SweepSpeed;
            float _SweepTrail;
            float _Sweep;
            half4 _BlipColor;
            float _Blips;
            float _BlipSize;
            float _Seed;
            float _Border;
            half4 _BorderColor;
            float _Ticks;
            float _Player;

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 px = UIPx(uv);
                float2 halfSize = 0.5 / px;
                float2 p = (uv - 0.5) / px;
                float R = min(halfSize.x, halfSize.y);
                float r = length(p);
                // Leave a margin outside the border for the glow.
                float rin = max(R - _Border - 10.0, 4.0);
                float q = r / rin;
                float t = _Time.y;

                // Map, rotated and zoomed about the centre.
                float2 mp = UIRotate(p, _Rotation) / max(_Zoom, 0.01);
                half4 map = UISprite(0.5 + mp * px);
                half3 mapRgb = lerp(map.rgb, UILuma(map.rgb) * _RadarColor.rgb, (half)_MapTint) * (half)_MapBrightness;
                mapRgb *= (half)lerp(1.0, 0.45, q * q);

                // Range rings and a crosshair.
                float rings = round(_Rings);
                float rr = q * (rings + 1.0);
                float dRing = abs(frac(rr + 0.5) - 0.5) / (rings + 1.0) * rin;
                half ring = UICover(dRing - 0.6) * (half)step(rr, rings + 0.5);
                half cross = UICover(min(abs(p.x), abs(p.y)) - 0.5);
                half grid = max(ring, cross * 0.8h) * (half)_Grid;

                // Sweep: a bright leading line with a fading wedge behind it.
                float a = frac(atan2(p.x, p.y) * 0.15915494 + 1.0);
                float s = frac(t * _SweepSpeed);
                float behind = _SweepSpeed >= 0.0 ? frac(s - a + 1.0) : frac(a - s + 1.0);
                float wedge = exp(-behind / max(_SweepTrail, 0.01) * 2.5);
                float lineD = min(behind, 1.0 - behind) * 6.2831853 * r;
                float sweep = (wedge * 0.45 + exp(-lineD * lineD * 0.35)) * _Sweep;

                // Blips flare as the sweep passes them, then fade until the next turn.
                half blips = 0;
                [unroll]
                for (int k = 0; k < 12; k++)
                {
                    float2 h = UIHash22(float2(k * 7.13 + _Seed, _Seed * 3.7 + k));
                    float br = lerp(0.2, 0.85, sqrt(h.x)) * rin;
                    float ba = h.y + sin(t * 0.21 + k * 1.7) * 0.012;
                    float2 bp = float2(sin(ba * 6.2831853), cos(ba * 6.2831853)) * br;
                    float age = _SweepSpeed >= 0.0 ? frac(s - ba + 1.0) : frac(ba - s + 1.0);
                    float life = exp(-age * 2.6);
                    float d = length(p - bp);
                    float ringR = _BlipSize * (1.0 + age * 5.0);
                    float b = UICover(d - _BlipSize) + exp(-d * d / (_BlipSize * _BlipSize * 5.0)) * 0.6
                            + exp(-(d - ringR) * (d - ringR) * 0.5) * (1.0 - age) * 0.7;
                    blips += (half)(b * life * step(k + 0.5, _Blips));
                }

                // Compass ticks inside the rim, longer every 90 degrees.
                float tk = a * 36.0;
                float tkf = frac(tk + 0.5) - 0.5;
                float major = step(fmod(floor(tk + 0.5), 9.0), 0.5);
                float tickD = abs(tkf) / 36.0 * 6.2831853 * r - lerp(0.6, 1.2, major);
                half ticks = UICover(tickD) * (half)(step(1.0 - lerp(0.05, 0.11, major), q) * _Ticks);

                // Player arrow: a notched triangle pointing up.
                float unit = max(rin * 0.075, 1.0);
                float2 ap = p / unit;
                float side = dot(float2(abs(ap.x), ap.y - 1.0), float2(1.8, 0.75)) / 1.95;
                float notch = (-0.4 - 0.5333 * abs(ap.x) - ap.y) / 1.133;
                half arrow = UICover(max(side, notch) * unit) * (half)_Player;

                half disc = UICover(r - rin);
                half3 rgb = mapRgb;
                rgb += _RadarColor.rgb * (grid * 0.55h + (half)sweep);
                rgb += _BlipColor.rgb * blips;
                rgb = lerp(rgb, _BorderColor.rgb, ticks * 0.85h);
                rgb = lerp(rgb, half3(1, 1, 1), arrow);
                half4 col = half4(rgb * disc, disc);

                float dBorder = abs(r - (rin + _Border * 0.5)) - _Border * 0.5;
                half border = _Border > 0.01 ? UICover(dBorder) * _BorderColor.a : 0.0h;
                col = UIOver(half4(_BorderColor.rgb * border, border), col);
                float outer = r - rin - _Border;
                float halo = exp(-max(outer, 0.0) / 3.5) * saturate(outer + 0.5) * saturate((R - r) / 4.0);
                col.rgb += _RadarColor.rgb * (half)(halo * 0.4);

                half4 tint = UITint(i);
                col *= tint.a;
                col.rgb *= tint.rgb;
                return UIFinishPremul(i, col);
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
    CustomEditor "UIShaders.EditorTools.UIGameShaderGUI"
}
