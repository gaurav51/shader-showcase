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

#endif
