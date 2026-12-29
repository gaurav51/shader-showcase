// Shared vertex, masking and helpers for the UI/Game shader pack.
// Matches Unity's UI/Default contract: stencil, RectMask2D soft clip, CanvasGroup,
// premultiplied output (Blend One OneMinusSrcAlpha) and per-renderer sprites.
//
// Declare the UI uniforms, then include this file:
//   sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; fixed4 _TextureSampleAdd;
//   float4 _ClipRect; float _UIMaskSoftnessX; float _UIMaskSoftnessY;
//   float _UIVertexColorAlwaysGammaSpace;

#ifndef UI_GAME_INCLUDED
#define UI_GAME_INCLUDED

#include "UnityCG.cginc"
#include "UnityUI.cginc"

sampler2D _MainTex;
float4 _MainTex_ST;
fixed4 _Color;
fixed4 _TextureSampleAdd;
float4 _ClipRect;
float _UIMaskSoftnessX;
float _UIMaskSoftnessY;
float _UIVertexColorAlwaysGammaSpace;

struct appdata_t
{
    float4 vertex   : POSITION;
    float4 color    : COLOR;
    float2 texcoord : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct v2f
{
    float4 vertex  : SV_POSITION;
    half4  color   : COLOR;
    float2 uv      : TEXCOORD0;
    float4 mask    : TEXCOORD1;
    UNITY_VERTEX_OUTPUT_STEREO
};

v2f UIVert(appdata_t v)
{
    v2f o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    float4 clip = UnityObjectToClipPos(v.vertex);
    o.vertex = clip;

    float2 pixelSize = clip.w;
    pixelSize /= abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));

    float4 clamped = clamp(_ClipRect, -2e10, 2e10);
    o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
    o.mask = float4(v.vertex.xy * 2 - clamped.xy - clamped.zw,
                    0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize.xy)));

    if (_UIVertexColorAlwaysGammaSpace > 0.5 && !IsGammaSpace())
        v.color.rgb = UIGammaToLinear(v.color.rgb);

    o.color = v.color * _Color;
    return o;
}

// Vertex tint with the 8-bit alpha snap UI/Default uses, so fades match the rest of the canvas.
half4 UITint(v2f i)
{
    half4 c = i.color;
    c.a = round(c.a * 255.0h) / 255.0h;
    return c;
}

half4 UISprite(float2 uv)
{
    return tex2D(_MainTex, uv) + _TextureSampleAdd;
}

half4 UIFinish(v2f i, half4 color)
{
    #ifdef UNITY_UI_CLIP_RECT
    half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
    color.a *= m.x * m.y;
    #endif

    #ifdef UNITY_UI_ALPHACLIP
    clip(color.a - 0.001);
    #endif

    color.rgb *= color.a;
    return color;
}

float UIHash21(float2 p)
{
    p = frac(p * float2(123.34, 345.45));
    p += dot(p, p + 34.345);
    return frac(p.x * p.y);
}

float UINoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = UIHash21(i);
    float b = UIHash21(i + float2(1, 0));
    float c = UIHash21(i + float2(0, 1));
    float d = UIHash21(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float UIFbm(float2 p)
{
    float v = 0.0;
    float a = 0.5;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        v += a * UINoise(p);
        p = p * 2.03 + 19.2;
        a *= 0.5;
    }
    return v;
}

// UV size of one screen pixel. Stable across the quad, so radii can be authored in pixels.
float2 UIPx(float2 uv)
{
    return max(float2(length(float2(ddx(uv.x), ddy(uv.x))),
                      length(float2(ddx(uv.y), ddy(uv.y)))), 1e-6);
}

// Signed distance in pixels to a rounded rect. Negative inside.
// `inset` pulls the shape in from the quad so a drop shadow has room.
float UIRoundRect(float2 uv, float radius, float inset)
{
    float2 px = UIPx(uv);
    float2 halfSize = 0.5 / px - inset;
    halfSize = max(halfSize, 1.0);
    float r = clamp(radius, 0.0, min(halfSize.x, halfSize.y) - 0.75);
    float2 p = (uv - 0.5) / px;
    float2 q = abs(p) - (halfSize - r);
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

half UIRoundAlpha(float2 uv, float radius, float inset)
{
    if (radius <= 0.5) return 1.0h;
    float d = UIRoundRect(uv, radius, inset);
    return (half)saturate(1.0 - smoothstep(-1.25, 0.85, d));
}

// Diagonal gloss band, 0..1, with a pause so it reads as a sweep rather than a looping bar.
// duty is the fraction of the cycle spent moving (0.45 feels like a shop button).
float UISweep(float2 uv, float angleDeg, float width, float speed, float duty, float phase)
{
    float ang = radians(angleDeg);
    float2 dir = float2(cos(ang), sin(ang));
    float proj = dot(uv, dir);
    float p0 = dot(float2(0, 0), dir);
    float p1 = dot(float2(1, 0), dir);
    float p2 = dot(float2(0, 1), dir);
    float p3 = dot(float2(1, 1), dir);
    float pmin = min(min(p0, p1), min(p2, p3));
    float pmax = max(max(p0, p1), max(p2, p3));
    float u = (proj - pmin) / max(pmax - pmin, 1e-4);

    float cycle = frac(_Time.y * speed + phase);
    float gate = saturate(duty);
    float head = lerp(-width, 1.0 + width, saturate(cycle / max(gate, 0.001)));
    float on = step(cycle, gate + 0.0001);
    float d = abs(u - head) / max(width, 1e-3);
    return exp(-d * d * 3.2) * on;
}

// Soft top highlight and a faint bottom bounce, the "plastic button" read.
float UIGloss(float2 uv, float amount)
{
    float top = pow(saturate(1.15 - uv.y * 1.35), 1.7);
    float bottom = pow(saturate(uv.y), 5.0) * 0.45;
    return (top * 0.65 + bottom) * amount;
}

// 0 at the top, clockwise, 0..1. Matches Image radial fill.
float UIAngle01(float2 uv)
{
    float2 d = uv - 0.5;
    float u = atan2(d.x, d.y) * 0.15915494;
    return frac(u);
}

// Output for effects that add light (rays, rings, auras). `color.rgb` is already multiplied
// by coverage, and alpha may sit below brightness: alpha 0 is purely additive.
half4 UIFinishPremul(v2f i, half4 color)
{
    #ifdef UNITY_UI_CLIP_RECT
    half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
    color *= m.x * m.y;
    #endif

    #ifdef UNITY_UI_ALPHACLIP
    clip(max(color.a, max(color.r, max(color.g, color.b))) - 0.001);
    #endif

    return color;
}

// Premultiplied "over".
half4 UIOver(half4 top, half4 under)
{
    return top + under * (1.0h - top.a);
}

float2 UIHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// Counter-clockwise rotation by degrees.
float2 UIRotate(float2 p, float deg)
{
    float s, c;
    sincos(radians(deg), s, c);
    return float2(c * p.x - s * p.y, s * p.x + c * p.y);
}

half UILuma(half3 c)
{
    return dot(c, half3(0.2126h, 0.7152h, 0.0722h));
}

// Hue rotation about the grey axis, so brightness stays roughly put.
half3 UIHueShift(half3 c, float deg)
{
    float s, co;
    sincos(radians(deg), s, co);
    const float3 k = float3(0.57735, 0.57735, 0.57735);
    float3 f = (float3)c;
    return (half3)(f * co + cross(k, f) * s + k * dot(k, f) * (1.0 - co));
}

// Offset from the rect centre in screen pixels, plus the rect's half size in pixels.
// Shapes built on it stay round on a non-square Image.
float2 UICenterPx(float2 uv, out float2 halfSize)
{
    float2 px = UIPx(uv);
    halfSize = 0.5 / px;
    return (uv - 0.5) / px;
}

// One-pixel anti-aliased coverage of a distance in pixels, negative inside.
half UICover(float d)
{
    return (half)saturate(0.5 - d);
}

// Voronoi cells: x = distance to the nearest point, y = distance to the cell border, z = cell id.
float3 UIVoronoi(float2 p)
{
    float2 n = floor(p);
    float2 f = frac(p);
    float md = 8.0;
    float2 mr = 0;
    float2 mg = 0;
    [unroll]
    for (int y = -1; y <= 1; y++)
    {
        [unroll]
        for (int x = -1; x <= 1; x++)
        {
            float2 g = float2(x, y);
            float2 r = g + UIHash22(n + g) - f;
            float d = dot(r, r);
            if (d < md) { md = d; mr = r; mg = g; }
        }
    }

    float border = 8.0;
    [unroll]
    for (int y2 = -2; y2 <= 2; y2++)
    {
        [unroll]
        for (int x2 = -2; x2 <= 2; x2++)
        {
            float2 g = mg + float2(x2, y2);
            float2 r = g + UIHash22(n + g) - f;
            float2 dr = r - mr;
            if (dot(dr, dr) > 1e-5)
                border = min(border, dot(0.5 * (mr + r), normalize(dr)));
        }
    }
    return float3(sqrt(md), border, UIHash21(n + mg));
}

#endif
