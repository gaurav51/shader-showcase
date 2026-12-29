// A four-dimensional landscape, ray traced in true 4D.
// Every position is float4(x, ana, z, height): .xyz is the ground, which is three-dimensional here, and .w is up.
// The camera only ever sees the 3D slice spanned by its right, up and forward vectors.
#ifndef ANA_WORLD
#define ANA_WORLD
#include "UnityCG.cginc"

Texture3D<float4> _Noise; SamplerState sampler_LinearRepeat;   // value + gradient, 16 cells per tile
Texture3D<float4> _Trees;                                      // jitter.xyz, ground height (-99 = empty)

float4 _Eye, _Right, _Up, _Fwd, _Ana, _Lens;     // _Lens: tan half fov * aspect, tan half fov, jitter.xy
float4 _Pads[5];                            // x, ana, z, half length along ana
float4 _Lake, _Tower, _TowerSize, _Vault, _Bridge;
float4 _Normals[96]; float4 _Shapes[6]; float4 _ShapeInfo[6]; float4 _ShapeTint[6]; float4x4 _ShapeSpin[6];
float4 _Beam, _BeamTint, _Shock, _ShockTint;
float4 _SunDir, _SunColor, _SkyTop, _SkyLow, _SkyMix;         // _SkyMix: night, aurora, cloud, unused
float4 _Moons[5]; float4 _MoonTint[5];
float _T;

#define FAR 900.0
static const float CELL = 11.0;
static const float3x3 ROT = float3x3(0.00, 0.80, 0.60, -0.80, 0.36, -0.48, -0.60, -0.48, 0.64);

float4 Noise(float3 p) { return _Noise.SampleLevel(sampler_LinearRepeat, p / 16.0, 0); }
float Hash(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }

// ---- ground: mirrored by AnaWorld.cs, so what you see is what you stand on ----

float3 Mask(float3 q)      // height = x * ridges + y * rolling + z
{
    float D = length(float3(q.x, max(abs(q.y - 40.0) - 110.0, 0.0), q.z - 80.0));
    float m = smoothstep(100.0, 300.0, D);
    float3 v = float3(5.0 + 85.0 * m, 4.0, 5.0 + 24.0 * m);
    // five level clearings at height 3, four at a time
    float4 ex = q.x - float4(_Pads[0].x, _Pads[1].x, _Pads[2].x, _Pads[3].x), ez = q.z - float4(_Pads[0].z, _Pads[1].z, _Pads[2].z, _Pads[3].z);
    float4 ey = max(abs(q.y - float4(_Pads[0].y, _Pads[1].y, _Pads[2].y, _Pads[3].y)) - float4(_Pads[0].w, _Pads[1].w, _Pads[2].w, _Pads[3].w), 0.0);
    float4 s = 1.0 - smoothstep(34.0, 13.0, sqrt(ex * ex + ey * ey + ez * ez));
    float3 e = q - _Pads[4].xyz; e.y = max(abs(e.y) - _Pads[4].w, 0.0);
    float wild = s.x * s.y * s.z * s.w * (1.0 - smoothstep(34.0, 13.0, length(e)));
    v.z -= 3.0; v *= wild; v.z += 3.0;
    float r = length(q - _Lake.xyz), s1 = smoothstep(100.0, 72.0, r), s2 = smoothstep(68.0, 50.0, r), s3 = smoothstep(21.0, 12.0, r);
    v *= 1.0 - s1; v.z += 2.5 * s1;
    v.z = lerp(v.z, -9.0, s2); v.z = lerp(v.z, 2.6, s3);
    return v;
}

float Ridges(float3 q, int octaves)
{
    float3 p = q / 130.0, d = 0; float a = 0, b = 1;
    for (int i = 0; i < octaves; i++)
    {
        float4 n = Noise(p);
        d += n.yzw * 0.7; a += b * n.x / (1.0 + dot(d, d)); b *= 0.5;
        p = 2.0 * mul(ROT, p);
    }
    return a;
}

float Ground(float3 q, int octaves)
{
    float3 m = Mask(q);
    return m.x * Ridges(q, octaves) + m.y * Noise(q / 47.0 + 5.3).x + m.z;
}

// Height above ground for marching. Stops adding ridges once they are too small to matter at this distance from the surface.
float Above(float4 P, int octaves, out float stride)
{
    float3 m = Mask(P.xyz), p = P.xyz / 130.0, d = 0; float a = 0, b = 1, base = P.w - m.y * Noise(P.xyz / 47.0 + 5.3).x - m.z;
    stride = lerp(0.92, 0.6, saturate((m.x - 5.0) / 35.0));
    for (int i = 0; i < octaves; i++)
    {
        float4 n = Noise(p);
        d += n.yzw * 0.7; a += b * n.x / (1.0 + dot(d, d)); b *= 0.5;
        if (base - m.x * a > 7.0 * b * m.x) break;
        p = 2.0 * mul(ROT, p);
    }
    return base - m.x * a;
}

float3 GroundGrad(float3 q, int octaves, float e)
{
    float3 p = q / 130.0, d = 0, g = 0; float a = 0, b = 1;
    float3x3 J = float3x3(1, 0, 0, 0, 1, 0, 0, 0, 1);
    for (int i = 0; i < octaves; i++)
    {
        float4 n = Noise(p);
        d += n.yzw * 0.7; float k = b / (1.0 + dot(d, d));
        a += k * n.x; g += k * mul(n.yzw, J);
        J = 2.0 * mul(ROT, J); p = 2.0 * mul(ROT, p); b *= 0.5;
    }
    float4 r = Noise(q / 47.0 + 5.3);
    float3 m = Mask(q), w = float3(a, r.x, 1.0);
    float3 f = float3(dot(Mask(q + float3(e, 0, 0)) - m, w), dot(Mask(q + float3(0, e, 0)) - m, w), dot(Mask(q + float3(0, 0, e)) - m, w)) / e;
    return m.x * g / 130.0 + m.y * r.yzw / 47.0 + f;
}

// ---- biomes lie along ana: dawn, ice, night, ember, and round again ----

float4 Biome(float ana)
{
    float4 k = abs(frac((ana / 75.0 - float4(0, 1, 2, 3)) / 4.0 + 0.5) * 4.0 - 2.0);
    return smoothstep(0.75, 0.25, k);
}

// ---- plants: four-dimensional bodies, so a slice may show a canopy with no trunk ----

float TreeShape(float3 l, float y, float kind, out float glow)
{
    glow = 0;
    float r = length(l);
    if (kind < 0.5)
    {
        float trunk = max(r - 0.13 - 0.22 * exp(-max(y, 0.0) * 1.6), y - 4.0);
        float3 b = l * 2.6; float bump = sin(b.x + y) * sin(b.y * 1.1) * sin(b.z + y * 2.2) ;
        float crown = (length(float4(l, (y - 4.3) * 1.15)) - 1.95 - 0.30 * bump) * 0.75;
        glow = crown < trunk ? 1 : 0;
        return min(trunk, crown);
    }
    if (kind < 1.5)
    {
        float s = (abs(l.x) + abs(l.y) + abs(l.z)) * 0.577;
        float3 k = float3(l.x * 0.8 + l.z * 0.6, l.y, l.z * 0.8 - l.x * 0.6) + float3(0.9, 0.2, 0.3);
        float s2 = (abs(k.x) + abs(k.y) + abs(k.z)) * 0.577;
        glow = 1;
        return min(max(s - 0.62, s - 0.95 * (1.0 - y / 6.2)), max(s2 - 0.4, s2 - 0.6 * (1.0 - y / 3.4))) * 0.93;
    }
    if (kind < 2.5)
    {
        float stem = max(r - 0.10 - 0.12 * exp(-max(y, 0.0) * 2.0), y - 3.9);
        float cap = max(length(float4(l, (y - 3.3) * 1.7)) - 2.2, -(length(float4(l, (y - 2.9) * 1.6)) - 2.15)) * 0.6;
        glow = cap < stem ? 1 : 0;
        return min(stem, cap);
    }
    float bend = 0.35 * sin(y * 0.9);
    float stalk = max(length(l - float3(bend, 0, bend * 0.6)) - 0.07 - 0.1 * exp(-max(y, 0.0) * 2.0), y - 3.6) * 0.85;
    float orb = length(float4(l - float3(-0.02, 0, 0), y - 3.9)) - 0.62;
    glow = orb < stalk ? 1 : 0;
    return min(stalk, orb);
}

struct Plant { float d; float exit; float kind; float glow; float seed; float3 l; float y; float s; };

Plant PlantAt(float4 P, float4 dir)
{
    Plant o; o.d = 1e5; o.kind = -1; o.glow = 0; o.seed = 0; o.l = 0; o.y = 0; o.s = 1;
    float3 c = floor(P.xyz / CELL), f = P.xyz - (c + 0.5) * CELL;
    float3 ex = (0.5 * CELL - f * sign(dir.xyz)) / max(abs(dir.xyz), 1e-4);
    o.exit = min(ex.x, min(ex.y, ex.z)) + 0.03;
    if (any(abs(c + 0.5) > 31.5)) return o;
    float4 t = _Trees.Load(int4(int3(c) & 63, 0));
    if (t.w < -50.0) return o;
    o.seed = Hash(c + 7.7);
    float4 b = Biome((c.y + 0.5) * CELL + (o.seed - 0.5) * 26.0);
    o.kind = b.x > 0.5 ? 0 : b.y > 0.5 ? 1 : b.z > 0.5 ? 2 : 3;
    // plants bow out of the way of the camera
    o.s = (0.7 + 0.65 * frac(o.seed * 17.3)) * smoothstep(1.5, 6.0, length((c + 0.5) * CELL + t.xyz - _Eye.xyz));
    if (o.s < 0.05) return o;
    o.l = (f - t.xyz) / o.s; o.y = (P.w - t.w + 0.1) / o.s;
    o.d = TreeShape(o.l, o.y, o.kind, o.glow) * o.s;
    return o;
}

// ---- sky: a function on the 3-sphere, so looking into ana shows a different heaven ----

float Star(float4 d)
{
    float3 p = d.xzw / (1.15 + d.y) * 46.0; float3 c = floor(p); float h = Hash(c);
    float r = length(frac(p) - 0.5 - 0.3 * (float3(Hash(c + 3.1), Hash(c + 9.2), Hash(c + 5.5)) - 0.5));
    return h > 0.86 ? smoothstep(0.13, 0.0, r) * (0.4 + 3.0 * frac(h * 91.7)) : 0;
}

float3 Sky(float4 d, bool detail)
{
    float up = max(d.w, 0.0), s = saturate(dot(d, _SunDir));
    float3 c = lerp(_SkyLow.rgb, _SkyTop.rgb, 1.0 - exp(-up * 3.4));
    c += _SunColor.rgb * (0.10 * pow(s, 6.0) + 0.22 * pow(s, 60.0)) * (1 - 0.7 * _SkyMix.x);
    if (!detail) return c;
    float open = 1.0;

    for (int i = 0; i < 5; i++)
    {
        float4 oc = _Eye - float4(_Moons[i].xyz, _MoonTint[i].w);
        float b = dot(oc, d), q = b * b - dot(oc, oc) + _Moons[i].w * _Moons[i].w;
        if (q <= 0 || b > 0) continue;
        float4 n = (oc + d * (-b - sqrt(q))) / _Moons[i].w;
        float tex = 0.72 + 0.35 * Noise(n.xzw * 2.1 + n.y + i * 3.7).x + 0.2 * Noise(n.xzw * 6.3 + i).x;
        float light = saturate(dot(n, _SunDir) * 1.1 + 0.30) * 1.5 + 0.05;
        float edge = smoothstep(0.0, 0.12, -dot(n, d));
        float3 m = _MoonTint[i].rgb * tex * light * 1.15 + _MoonTint[i].rgb * _SkyLow.rgb * 0.9 * pow(1.0 - saturate(-dot(n, d)), 3.0);
        c = lerp(c, c * 0.30 + m, edge * saturate(d.w * 9.0)); open *= 1.0 - edge;
    }
    c += _SunColor.rgb * 9.0 * smoothstep(0.99925, 0.9996, s) * open;
    float star = _SkyMix.x > 0.01 ? Star(d) * _SkyMix.x * smoothstep(0.0, 0.25, d.w) : 0;
    c += star * open * float3(0.8, 0.9, 1.2);
    if (d.w > 0.015)
    {
        float3 q = (_Eye.xyz + d.xyz * (620.0 / d.w)) / 900.0 + float3(_T * 0.004, _T * 0.002, 0);
        float n = Noise(q).x + 0.5 * Noise(q * 2.3 + 4.1).x + 0.25 * Noise(q * 5.1 + 1.7).x + 0.13 * Noise(q * 11.0).x;
        float k = smoothstep(0.05, 0.85, n) * _SkyMix.z * smoothstep(0.015, 0.22, d.w);
        float3 lit = lerp(_SkyLow.rgb * 0.75 + _SkyTop.rgb * 0.25, _SunColor.rgb * 0.55 + _SkyLow.rgb * 0.5, saturate(0.65 - 0.5 * n + 0.5 * pow(s, 4.0)));
        c = lerp(c, lit, k);
        if (_SkyMix.y > 0.01)
        {
            float3 a = 0;
            for (int j = 0; j < 5; j++)
            {
                float hgt = 0.9 + 0.13 * j;
                float3 r = d.xyz * (hgt / (d.w + 0.12));
                float band = Noise(r * 0.55 + float3(_T * 0.02, _T * 0.03, j * 0.012)).x;
                float fine = 0.6 + 0.4 * Noise(r * float3(5, 5, 1.2) + _T * 0.06).x;
                a += exp(-band * band * 70.0) * fine * exp(-j * 0.45) * lerp(float3(0.10, 1.0, 0.55), float3(0.65, 0.18, 1.0), j / 4.0);
            }
            c += a * _SkyMix.y * smoothstep(0.03, 0.35, d.w) * 0.38;
        }
    }
    return c;
}

// ---- marching ----

struct Hit { float t; int id; Plant plant; float3 glow; };     // id: 0 sky, 1 ground, 2 plant

Hit March(float4 ro, float4 rd, float tmax, int steps, bool fine, float t)
{
    Hit h; h.id = 0; h.glow = 0; h.plant = (Plant)0; h.t = tmax; float last = 0; int back = 0;
    for (int i = 0; i < steps && t < tmax; i++)
    {
        float4 P = ro + rd * t;
        if (P.w > 125.0 && rd.w >= 0) break;
        float stride, g = Above(P, fine ? (t < 25.0 ? 7 : t < 90.0 ? 6 : 5) : 4, stride);
        float s = g * stride;
        float eps = 0.0011 * t + 0.004;
        if (g < -eps && back < 5) { last *= 0.5; t -= last; back++; continue; }      // overshot: step half way back
        if (g < eps) { h.t = t; h.id = 1; return h; }
        if (t < 330.0)
        {
            if (g < 11.0)
            {
                Plant p = PlantAt(P, rd);
                if (p.d < eps * 1.5) { h.t = t; h.id = 2; h.plant = p; return h; }
                s = min(s, min(p.d, p.exit));
                if (fine && p.kind > 1.5)
                {
                    float3 tint = p.kind > 2.5 ? float3(1.0, 0.36, 0.07) : float3(0.08, 0.55, 0.9);
                    float r = length(float4(p.l, p.y - (p.kind > 2.5 ? 3.9 : 3.0))) * p.s;
                    h.glow += tint * s * 0.10 / (1.0 + r * r * 1.7) * exp(-t / 160.0);
                }
            }
            else s = min(s, max(g - 10.0, 0.7));
        }
        last = max(s, eps); t += last;
    }
    return h;
}

float Shadow(float4 P, float4 n)
{
    if (dot(n, _SunDir) <= 0.0) return 0.0;
    float4 ro = P + n * 0.12; float r = 1.0, t = 0.15 + 0.4 * Hash(P.xyz * 91.7);
    for (int i = 0; i < 22; i++)
    {
        float4 Q = ro + _SunDir * t;
        float stride, g = Above(Q, 3, stride);
        if (Q.w > 125.0) break;
        Plant p = PlantAt(Q, _SunDir);
        float d = min(g, p.d);
        r = min(r, 9.0 * d / t);
        if (r < 0.01 || t > 160.0) break;
        t += clamp(min(g * 0.8, min(p.d, p.exit)), 0.25, 18.0);
    }
    return saturate(r);
}

// ---- the six regular polytopes: the largest dot product against their cell directions ----

float Polytope(int id, float4 p, out float edge, out float cell)
{
    float4 info = _ShapeInfo[id];          // first normal, count, inradius / circumradius, folded
    float4 s = info.w > 0.5 ? sign(p) : 1.0, a = p * s;
    float m1 = -1e5, m2 = -1e5; int k = 0;
    for (int i = 0; i < (int)info.y; i++)
    {
        float v = dot(a, _Normals[(int)info.x + i]);
        if (v > m1) { m2 = m1; m1 = v; k = i; } else m2 = max(m2, v);
    }
    // Folding hides the neighbour across each mirror; its distance comes from the smallest used coordinate.
    if (info.w > 0.5)
    {
        float4 n = _Normals[(int)info.x + k]; float4 across = 2.0 * n * a + 1e3 * step(n, 0.001);
        m2 = max(m2, m1 - min(min(across.x, across.y), min(across.z, across.w)));
        cell = frac(k * 0.381 + dot(step(0.0, s) * step(0.001, n), float4(0.13, 0.29, 0.47, 0.71)));
    }
    else cell = k / 5.0;
    edge = m1 - m2;
    return m1 - info.z;
}

float2 Ball(float4 ro, float4 rd, float r) { float b = dot(ro, rd), q = b * b - dot(ro, ro) + r * r; if (q < 0) return float2(1e5, -1); q = sqrt(q); return float2(-b - q, -b + q); }

void Shape(int id, float4 ro, float4 rd, inout float tHit, inout float3 col)
{
    float R = _Shapes[id].w; if (R < 0.01) return;
    float4 oc = ro - float4(_Shapes[id].xyz, _ShapeTint[id].w);
    float2 b = Ball(oc, rd, R); if (b.y < 0 || b.x > tHit) return;
    float4 o = mul(_ShapeSpin[id], oc) / R, d = mul(_ShapeSpin[id], rd);
    float t = max(b.x, 0.02) / R, end = min(b.y, tHit) / R, e = 0, c = 0; bool on = false;
    for (int i = 0; i < 40 && t < end; i++) { float h = Polytope(id, o + d * t, e, c); if (h < 0.0015) { on = true; break; } t += h; }
    if (!on) return;
    float px = 0.0011 * t * R / R;
    float3 hue = 0.55 + 0.45 * cos(6.2832 * (c * 0.55 + float3(0.0, 0.33, 0.62)) + id);
    float3 tint = _ShapeTint[id].rgb;
    float size = id == 5 ? 0.16 : id == 4 ? 0.42 : 1.0, w = 0.020 * size;      // small cells need thin edges
    float rim = smoothstep(w + px, 0.0, e);
    float3 front = tint * hue * hue * 0.22 + tint * 2.6 * rim * rim + 0.22 * tint * exp(-e * 14.0 / size);
    // look through the glass at the far cells
    float t2 = t + 0.02;
    for (int j = 0; j < 14; j++) { float h = -Polytope(id, o + d * t2, e, c); if (h < 0.002) break; t2 += h; }
    float3 hue2 = 0.55 + 0.45 * cos(6.2832 * (c * 0.55 + float3(0.0, 0.33, 0.62)) + id);
    float3 back = tint * hue2 * hue2 * 0.30 + tint * 1.3 * smoothstep(w * 1.3, 0.0, e);
    float glint = exp(-pow(length(cross((o + d * t).xzw, d.xzw)), 2.0) * 9.0);
    col = col * 0.15 + front + back * exp(-(t2 - t) * 0.55) + tint * glint * 0.35;
    tHit = t * R;
}

// ---- stone: a sealed dome, a tower that is a slope along ana, a bridge that runs along ana ----

float Stonework(float4 P, out float slit)
{
    slit = 0;
    float4 v = P - _Vault;
    float r = length(v.xzw);
    float3 n = v.xzw / max(r, 0.01);
    float2 a = float2(atan2(n.y, n.x) * 10.0 / 3.14159, asin(clamp(n.z, -1, 1)) * 7.0);
    float2 g = abs(frac(a) - 0.5); float hole = max(g.x - 0.10, g.y - 0.30);
    float shell = max(max(abs(r - 9.0) - 0.45, abs(v.y) - 5.0), -hole * 0.7 * (n.z < 0.86 ? 1.0 : -9.0));
    slit = smoothstep(0.12, 0.0, hole) * step(shell, 0.05);
    float4 w = P - _Tower;
    float rt = length(w.xz), top = _Tower.w + _TowerSize.x * saturate(1.0 - abs(w.y) / _TowerSize.y);
    float ledge = 0.16 * smoothstep(0.06, 0.12, abs(frac(P.w / 3.4) - 0.5) );
    float tower = max(rt - _TowerSize.z + 0.25 - ledge, (P.w - top) * 0.88);
    if (top < _Tower.w + 0.05) tower = 1e3;
    float4 b = P - _Bridge;
    float bridge = max(max(length(b.xz) - 2.45, abs(b.w + 0.35) - 0.35), abs(b.y) - _TowerSize.w);
    return min(shell, min(tower, bridge));
}

float2 Column(float2 o, float2 d, float r)
{
    float a = dot(d, d), b = dot(o, d), c = dot(o, o) - r * r;
    if (a < 1e-6) return c < 0 ? float2(0, 1e5) : float2(1e5, -1);
    float q = b * b - a * c; if (q < 0) return float2(1e5, -1);
    q = sqrt(q); return float2(-b - q, -b + q) / a;
}

float StoneMarch(float4 ro, float4 rd, float tmax)
{
    float2 a = Column(ro.xz - _Vault.xz, rd.xz, 9.6), b = Column(ro.xz - _Tower.xz, rd.xz, _TowerSize.z + 0.3), c = Column(ro.xz - _Bridge.xz, rd.xz, 2.55);
    float2 iv[3] = { a, b, c };
    float best = tmax;
    for (int k = 0; k < 3; k++)
    {
        float t = max(iv[k].x, 0.02), end = min(iv[k].y, best), s;
        for (int i = 0; i < 90 && t < end; i++)
        {
            float d = Stonework(ro + rd * t, s);
            if (d < 0.0008 * t + 0.002) { best = t; break; }
            t += d;
            if (rd.w > 0 && ro.w + rd.w * t > 60.0) break;
        }
    }
    return best;
}

float4 StoneNormal(float4 P)
{
    float s; float2 e = float2(0.012, 0); float d = Stonework(P, s);
    return normalize(float4(Stonework(P + e.xyyy, s) - d, Stonework(P + e.yxyy, s) - d, Stonework(P + e.yyxy, s) - d, Stonework(P + e.yyyx, s) - d) + 1e-6);
}

float4 PlantNormal(Plant p)
{
    float g; float2 e = float2(0.02, 0); float d = TreeShape(p.l, p.y, p.kind, g);
    return normalize(float4(TreeShape(p.l + e.xyy, p.y, p.kind, g) - d, TreeShape(p.l + e.yxy, p.y, p.kind, g) - d, TreeShape(p.l + e.yyx, p.y, p.kind, g) - d, TreeShape(p.l, p.y + e.x, p.kind, g) - d) + 1e-6);
}

// ---- light ----

float3 Light(float4 P, float4 n, float4 rd, float3 albedo, float3 emit, float gloss, float shadow)
{
    float nl = saturate(dot(n, _SunDir));
    float3 sky = lerp(_SkyLow.rgb * 0.55, _SkyTop.rgb * 0.9 + _SkyLow.rgb * 0.25, 0.5 + 0.5 * n.w);
    float3 c = albedo * (_SunColor.rgb * nl * shadow * 1.5 + sky * 0.85);
    float4 h = normalize(_SunDir - rd);
    c += _SunColor.rgb * gloss * pow(saturate(dot(n, h)), 60.0) * shadow * 2.0;
    c += _SkyLow.rgb * pow(1.0 - saturate(-dot(n, rd)), 4.0) * 0.10;
    // shapes that travel with you light the ground
    for (int i = 0; i < 6; i++)
    {
        float4 l = float4(_Shapes[i].xyz, _ShapeTint[i].w) - P; float d2 = dot(l, l), R = _Shapes[i].w;
        c += albedo * _ShapeTint[i].rgb * R * R * 7.0 * saturate(dot(n, l) / sqrt(d2) * 0.7 + 0.3) / (d2 + R * R * 2.0);
    }
    float ring = (length(P - float4(_Shock.xyz, _ShockTint.w)) - _Shock.w) / 2.2;
    c += _ShockTint.rgb * exp(-ring * ring) * 1.6;
    return c + emit;
}

float3 PlantShade(Hit h, float4 P, float4 rd, bool full)
{
    float4 n = PlantNormal(h.plant); float3 alb, em = 0; float g = 0, k = h.plant.kind, s = h.plant.seed;
    float up = saturate(h.plant.y / 5.0);
    if (k < 0.5) { alb = h.plant.glow > 0.5 ? lerp(float3(0.75, 0.16, 0.20), float3(0.95, 0.46, 0.22), s) : float3(0.20, 0.11, 0.09); em = h.plant.glow > 0.5 ? alb * _SunColor.rgb * 0.10 * (1 + 2 * pow(saturate(dot(rd, _SunDir)), 3.0)) : 0; }
    else if (k < 1.5) { alb = lerp(float3(0.20, 0.45, 0.62), float3(0.62, 0.86, 0.98), up); em = float3(0.05, 0.22, 0.34) * (0.3 + 1.2 * pow(1.0 - abs(dot(n, rd)), 2.0)); g = 1; }
    else if (k < 2.5) { alb = h.plant.glow > 0.5 ? float3(0.10, 0.12, 0.30) : float3(0.12, 0.16, 0.22); float gill = 0.55 + 0.45 * sin(atan2(h.plant.l.z, h.plant.l.x) * 26.0); em = h.plant.glow > 0.5 ? lerp(float3(0.25, 0.12, 0.8), float3(0.05, 1.1, 1.5) * gill * 1.4, saturate(-n.w * 2.0)) : float3(0.02, 0.18, 0.28); }
    else { alb = float3(0.05, 0.035, 0.035); em = h.plant.glow > 0.5 ? float3(3.4, 1.05, 0.18) * (0.55 + 0.7 * saturate(-dot(n, rd))) : 0; }
    return Light(P, n, rd, alb, em, g, full ? Shadow(P, n) : 1.0);
}

float3 GroundShade(Hit h, float4 P, float4 rd, bool full)
{
    float3 gr = GroundGrad(P.xyz, h.t < 60.0 ? 10 : 8, 0.5);
    float close = exp(-h.t / 22.0);
    float4 g1 = Noise(P.xyz * 0.9 + 1.7), g2 = Noise(P.xyz * 3.7 + 6.1), g3 = Noise(P.xyz * 14.0);
    gr += (g1.yzw * 0.10 + g2.yzw * 0.16 * close + g3.yzw * 0.20 * close * close) * exp(-h.t / 70.0);
    float4 n4 = normalize(float4(-gr, 1.0));
    float n1 = Noise(P.xyz / 9.0).x, n2 = Noise(P.xyz / 1.9 + 3.3).x, n3 = Noise(P.xyz * 2.1).x * exp(-h.t / 30.0);
    float4 b = Biome(P.y + n1 * 7.0 + n2 * 2.0);
    b /= dot(b, 1.0) + 1e-4;
    float steep = smoothstep(0.80, 0.66, n4.w + 0.05 * n2), high = smoothstep(26.0, 40.0, P.w + 9.0 * n1);
    float3 dawn = lerp(lerp(float3(0.13, 0.19, 0.05), float3(0.44, 0.29, 0.08), 0.5 + 0.5 * n1 + 0.25 * n2), float3(0.27, 0.17, 0.14), steep);
    dawn = lerp(dawn, float3(0.60, 0.56, 0.57), high * (1.0 - steep));
    float3 ice = lerp(lerp(float3(0.20, 0.32, 0.45), float3(0.37, 0.46, 0.54), saturate(0.55 + 0.6 * n1 + 0.25 * n2)), float3(0.13, 0.21, 0.29), steep);
    float3 night = lerp(float3(0.035, 0.06, 0.10), float3(0.05, 0.045, 0.09), steep);
    float3 ember = lerp(float3(0.055, 0.036, 0.036), float3(0.10, 0.05, 0.045), steep);
    float3 alb = (dawn * b.x + ice * b.y + night * b.z + ember * b.w) * (1.0 + 0.30 * n3 + 0.15 * n2 + 0.35 * g2.x * close + 0.5 * g3.x * close * close);
    alb = lerp(alb, alb * 0.35 + float3(0.12, 0.09, 0.05) * b.x, smoothstep(1.3, 0.2, P.w));
    float vein = Noise(P.xyz / 6.3 + 0.35 * n2).x, crack = Noise(P.xyz / 10.5 + 0.22 * n2 + 8.8).x;
    float fw = 0.0006 * h.t;
    float3 em = b.z * float3(0.03, 0.75, 0.95) * smoothstep(0.045 + fw, 0.0, abs(vein)) * (0.35 + 0.35 * sin(_T * 1.3 + P.x * 0.2 + P.z * 0.13)) * (1 - steep);
    em += b.w * float3(2.6, 0.50, 0.06) * smoothstep(0.05 + fw, 0.0, abs(crack)) * (0.75 + 0.25 * sin(_T * 0.8 + n1 * 9.0));
    // flowers: points in the ground's three dimensions, so they open and close as you pass along ana
    float3 fc = floor(P.xyz / 0.8), ff = (frac(P.xyz / 0.8) - 0.5) * 0.8; float fh = Hash(fc + 2.2), fk = Hash(fc + 11.9);
    ff -= 0.30 * (float3(fh, fk, frac(fh * 37.1)) - 0.5);
    float bloom = step(0.80 - 0.35 * n1, fh) * smoothstep(0.075 + 0.0012 * h.t, 0.045, length(ff)) * exp(-h.t / 60.0) * (1 - steep) * step(0.5, P.w);
    alb = lerp(alb, lerp(float3(0.9, 0.30, 0.36), float3(0.95, 0.80, 0.55), fk), bloom * b.x);
    em += bloom * (b.z * lerp(float3(0.5, 0.35, 2.2), float3(0.1, 1.4, 1.6), fk) + b.y * float3(0.10, 0.35, 0.5));
    return Light(P, n4, rd, alb, em, 0.25 * b.y, full ? Shadow(P, n4) : 1.0);
}

float3 Shade(Hit h, float4 ro, float4 rd, bool full)
{
    float4 P = ro + rd * h.t; float3 c;
    if (h.id == 2) c = PlantShade(h, P, rd, full); else c = GroundShade(h, P, rd, full);
    return c;
}

float3 StoneShade(float4 P, float4 rd, float t)
{
    float4 n = StoneNormal(P); float slit; Stonework(P, slit);
    float n1 = Noise(P.xzw * 0.5 + P.y * 0.3).x, n2 = Noise(P.xzw * float3(1.1, 1.1, 0.5) + P.y).x;
    float3 alb = lerp(float3(0.30, 0.26, 0.25), float3(0.44, 0.40, 0.36), 0.5 + 0.5 * n1) * (1.0 + 0.16 * n2);
    float band = smoothstep(0.03, 0.0, abs(frac(P.w / 3.4) - 0.5) - 0.02) * step(0.5, frac(atan2(P.z - _Tower.z, P.x - _Tower.x) * 5.0));
    float tower = step(length(P.xz - _Tower.xz), _TowerSize.z + 0.4);
    float bridge = step(length(P.xz - _Bridge.xz), 2.6) * smoothstep(2.05, 2.25, length(P.xz - _Bridge.xz));
    float3 em = tower * band * float3(0.5, 1.1, 0.8) + bridge * float3(0.25, 0.75, 1.3);
    return Light(P, n, rd, alb, em, 0.15, Shadow(P, n));
}

float3 Haze(float3 c, float t, float4 rd, float y)
{
    float f = 1.0 - exp(-t / 330.0 * exp(-max(y, 0.0) / 90.0));
    return lerp(c, Sky(normalize(float4(rd.xyz, abs(rd.w) * 0.35 + 0.02)), false), f);
}

float3 World(float4 ro, float4 rd, out float depth)
{
    float water = rd.w < 0 && ro.w > 0 ? -ro.w / rd.w : 1e5;
    Hit h = March(ro, rd, FAR, 190, true, 0.05);
    float stone = StoneMarch(ro, rd, h.t);
    float3 col; depth = h.t;
    if (stone < h.t) { depth = stone; col = StoneShade(ro + rd * stone, rd, stone); }
    else if (h.id == 0) col = Sky(rd, true);
    else col = Shade(h, ro, rd, true);

    if (water < depth)
    {
        float4 W = ro + rd * water; float deep = depth - water;
        float4 w1 = Noise(W.xyz / 5.0 + float3(_T * 0.10, _T * 0.05, _T * 0.07)), w2 = Noise(W.xyz / 1.7 - float3(_T * 0.16, 0, _T * 0.12));
        float calm = 1.0 / (1.0 + water * 0.02);
        float4 n = normalize(float4(-(w1.yzw * 0.022 + w2.yzw * 0.020) * calm, 1.0));
        float4 r = reflect(rd, n); r.w = abs(r.w) + 0.001; r = normalize(r);
        float fres = 0.03 + 0.97 * pow(1.0 - saturate(-dot(rd, n)), 5.0);
        Hit m = March(W, r, 260.0, 46, false, 0.3);
        float3 refl = m.id == 0 ? Sky(r, true) : Haze(Shade(m, W, r, false), m.t, r, 0.0);
        float st = StoneMarch(W, r, m.t);
        if (st < m.t) refl = _SkyLow.rgb * 0.3;
        for (int i = 0; i < 6; i++) { float tt = m.t; Shape(i, W, r, tt, refl); }
        float3 body = lerp(_SkyTop.rgb, _SkyLow.rgb, 0.4) * float3(0.10, 0.28, 0.30);
        col = lerp(body, col, exp(-max(deep, 0.0) * float3(0.55, 0.28, 0.22)));
        float foam = smoothstep(0.35, 0.0, deep * -rd.w + 0.15 * w2.x) * 0.25;
        col = lerp(col, refl, fres) + foam * (_SkyLow.rgb + _SunColor.rgb * 0.3);
        depth = water;
    }
    if (depth < FAR) col = Haze(col, depth, rd, max(ro.w, ro.w + rd.w * depth));
    col += h.glow;
    for (int i = 0; i < 6; i++) Shape(i, ro, rd, depth, col);

    // A light shaft marks the next shape. It is blue when the shape lies ana of this slice, orange when kata.
    float4 c = _Beam - ro; float dd = dot(rd.xyz, rd.xyz), ts = dot(c.xyz, rd.xyz) / max(dd, 1e-4);
    float side = dot(c.xyz, _Ana.xyz);
    float3 miss = c.xyz - rd.xyz * ts; miss -= _Ana.xyz * dot(miss, _Ana.xyz);
    if (ts > 0 && ts < depth && _BeamTint.a > 0)
    {
        float y = ro.w + rd.w * ts - _Beam.w, wide = 0.35 + ts * 0.004;
        float beam = exp(-dot(miss, miss) / (wide * wide)) + 0.25 * exp(-dot(miss, miss) / (wide * wide * 14.0));
        col += _BeamTint.rgb * _BeamTint.a * beam * smoothstep(-3.0, 1.0, y) * exp(-max(y, 0) / 70.0) / (1.0 + abs(side) * 0.02);
    }
    return col;
}
#endif
