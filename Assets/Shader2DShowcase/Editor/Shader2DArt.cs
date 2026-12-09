using System;
using UnityEngine;

namespace Shader2DShowcase.EditorTools
{
    /// <summary>
    /// Tiny CPU rasteriser used by the builder to paint the showcase's sprites from signed
    /// distance functions, so the project needs no imported art. Coordinates are normalised by
    /// the canvas height: y runs 0..1 bottom to top and x runs 0..width/height.
    /// </summary>
    public class Canvas2D
    {
        public readonly int W, H;
        public readonly Color[] Px;

        public Canvas2D(int w, int h, Color? clear = null)
        {
            W = w; H = h;
            Px = new Color[w * h];
            var c = clear ?? new Color(0, 0, 0, 0);
            for (int i = 0; i < Px.Length; i++) Px[i] = c;
        }

        public float Aspect => (float)W / H;

        /// <summary>Composite a shape: f returns (signed distance, colour) for a point; coverage is anti-aliased.</summary>
        public void Draw(Func<Vector2, (float d, Color c)> f, Rect? bounds = null, float feather = 1f)
        {
            int x0 = 0, x1 = W, y0 = 0, y1 = H;
            if (bounds.HasValue)
            {
                var b = bounds.Value;
                x0 = Mathf.Clamp(Mathf.FloorToInt(b.xMin * H) - 2, 0, W);
                x1 = Mathf.Clamp(Mathf.CeilToInt(b.xMax * H) + 2, 0, W);
                y0 = Mathf.Clamp(Mathf.FloorToInt(b.yMin * H) - 2, 0, H);
                y1 = Mathf.Clamp(Mathf.CeilToInt(b.yMax * H) + 2, 0, H);
            }
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                var p = new Vector2((x + 0.5f) / H, (y + 0.5f) / H);
                var (d, c) = f(p);
                float cov = Mathf.Clamp01(0.5f - d * H / feather);
                if (cov <= 0f) continue;
                Blend(y * W + x, c, c.a * cov);
            }
        }

        /// <summary>Shape with one colour function.</summary>
        public void Shape(Func<Vector2, float> sdf, Func<Vector2, Color> col, Rect? bounds = null)
        {
            Draw(p => (sdf(p), col(p)), bounds);
        }

        /// <summary>Write every pixel directly (no blending).</summary>
        public void Set(Func<Vector2, Color> f)
        {
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                Px[y * W + x] = f(new Vector2((x + 0.5f) / H, (y + 0.5f) / H));
        }

        void Blend(int i, Color src, float a)
        {
            var dst = Px[i];
            float oa = a + dst.a * (1f - a);
            if (oa <= 1e-6f) { Px[i] = new Color(0, 0, 0, 0); return; }
            Color o = (src * a + dst * dst.a * (1f - a)) / oa;
            o.a = oa;
            Px[i] = o;
        }

        public byte[] EncodePNG()
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels(Px);
            tex.Apply();
            var bytes = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return bytes;
        }

        /// <summary>Pixel size in canvas units (for hand-made anti-aliasing).</summary>
        public float PixelSize => 1f / H;
    }

    /// <summary>2D signed distance functions (negative inside) and small helpers.</summary>
    public static class Sdf
    {
        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float Box(Vector2 p, Vector2 c, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x) - half.x, Mathf.Abs(p.y - c.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        public static float RoundBox(Vector2 p, Vector2 c, Vector2 half, float r)
            => Box(p, c, half - new Vector2(r, r)) - r;

        public static float Segment(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            var pa = p - a; var ba = b - a;
            t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * t).magnitude;
        }

        public static float Segment(Vector2 p, Vector2 a, Vector2 b) => Segment(p, a, b, out _);

        public static float Ellipse(Vector2 p, Vector2 c, Vector2 r, float angle = 0f)
        {
            var q = Rotate(p - c, -angle);
            // Cheap approximation, good enough for anti-aliased fills.
            float k = new Vector2(q.x / r.x, q.y / r.y).magnitude;
            return (k - 1f) * Mathf.Min(r.x, r.y);
        }

        /// <summary>Inigo Quilez heart; p in heart space (bottom tip at origin, height ~1.1).</summary>
        public static float Heart(Vector2 p)
        {
            p.x = Mathf.Abs(p.x);
            if (p.y + p.x > 1f)
                return (p - new Vector2(0.25f, 0.75f)).magnitude - Mathf.Sqrt(2f) / 4f;
            float a = (p - new Vector2(0f, 1f)).sqrMagnitude;
            float m = 0.5f * Mathf.Max(p.x + p.y, 0f);
            float b = (p - new Vector2(m, m)).sqrMagnitude;
            return Mathf.Sqrt(Mathf.Min(a, b)) * Mathf.Sign(p.x - p.y);
        }

        /// <summary>Inigo Quilez five-pointed star.</summary>
        public static float Star5(Vector2 p, float r, float rf)
        {
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        public static Vector2 Rotate(Vector2 v, float a)
        {
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
        }

        public static float Hash(float n) => Frac(Mathf.Sin(n * 127.1f) * 43758.5453f);
        public static float Hash(float a, float b) => Frac(Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f);
        public static float Frac(float v) => v - Mathf.Floor(v);
        public static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }
        public static Color Lerp(Color a, Color b, float t) => Color.LerpUnclamped(a, b, Mathf.Clamp01(t));
        public static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Rgb(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);
    }
}
