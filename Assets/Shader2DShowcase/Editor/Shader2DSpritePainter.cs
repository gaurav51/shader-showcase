using UnityEngine;
using static Shader2DShowcase.EditorTools.Sdf;

namespace Shader2DShowcase.EditorTools
{
    /// <summary>Paints the procedural sprites and textures used by the 2D shader showcase.</summary>
    public static class Shader2DSpritePainter
    {
        // ------------------------------------------------------------------ crystal heart

        public static Canvas2D CrystalHeart(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            var origin = new Vector2(0.5f, 0.15f);
            const float s = 0.62f;
            float HeartD(Vector2 p) => Heart((p - origin) / s) * s;

            // Dark outer edge, then faceted body.
            cv.Shape(HeartD, p => Rgb(0.25f, 0.0f, 0.08f));
            cv.Draw(p =>
            {
                float d = HeartD(p) + 0.012f;
                var q = (p - origin) / s;
                var c = new Vector2(0f, 0.55f);
                float ang = Mathf.Atan2(q.y - c.y, q.x - c.x);
                int sector = Mathf.FloorToInt((ang + Mathf.PI) / (Mathf.PI / 5f));
                float facet = (sector & 1) == 0 ? 0.82f : 1.08f;
                var baseCol = Lerp(Rgb(0.6f, 0.02f, 0.16f), Rgb(1.0f, 0.32f, 0.52f), q.y * 0.9f);
                // Inner "table" facet.
                float table = HeartD(origin + (p - origin) * 1.0f) + 0.11f;
                if (table < 0f) { facet = 1.18f; baseCol = Lerp(baseCol, Rgb(1f, 0.55f, 0.7f), 0.35f); }
                return (d, Mul(baseCol, facet));
            });
            // Table outline.
            cv.Shape(p => Mathf.Abs(HeartD(p) + 0.11f) - 0.004f, p => Rgb(1f, 0.75f, 0.85f, 0.55f));
            // Facet lines from the centre.
            for (int k = 0; k < 10; k++)
            {
                float a = -Mathf.PI + (k + 0.0f) * Mathf.PI / 5f;
                var c = origin + new Vector2(0f, 0.55f) * s;
                var e = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.6f;
                cv.Shape(p => Mathf.Max(Segment(p, c, e) - 0.003f, HeartD(p) + 0.02f), p => Rgb(1f, 0.7f, 0.8f, 0.35f));
            }
            // Gloss highlights.
            cv.Shape(p => Ellipse(p, new Vector2(0.33f, 0.68f), new Vector2(0.075f, 0.035f), 0.7f), p => Rgb(1f, 1f, 1f, 0.75f));
            cv.Shape(p => Circle(p, new Vector2(0.4f, 0.74f), 0.014f), p => Rgb(1f, 1f, 1f, 0.9f));
            cv.Shape(p => Ellipse(p, new Vector2(0.62f, 0.3f), new Vector2(0.05f, 0.015f), -0.8f), p => Rgb(1f, 0.8f, 0.9f, 0.4f));
            return cv;
        }

        // ------------------------------------------------------------------ heraldic shield

        static float ShieldShape(Vector2 p)
        {
            // Heater shield: a box on top, a pointed lens (two circle intersection) below.
            // The box reaches a little into the lens so the union has no internal seam.
            float top = Box(p, new Vector2(0f, 0.175f), new Vector2(0.3f, 0.225f));
            float c1 = Circle(p, new Vector2(-0.3f, 0f), 0.6f);
            float c2 = Circle(p, new Vector2(0.3f, 0f), 0.6f);
            float lens = Mathf.Max(Mathf.Max(c1, c2), p.y - 0.3f); // clip inside the box, not at its edge
            return Mathf.Min(top, lens);
        }

        public static Canvas2D Shield(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            var c = new Vector2(0.5f, 0.52f);
            const float s = 0.72f;
            float S(Vector2 p) => ShieldShape((p - c) / s) * s;

            cv.Shape(S, p => Rgb(0.25f, 0.15f, 0.04f));
            cv.Shape(p => S(p) + 0.008f, p => Lerp(Rgb(0.75f, 0.52f, 0.15f), Rgb(1f, 0.85f, 0.45f), (p.y - 0.1f) * 1.4f));
            cv.Shape(p => S(p) + 0.04f, p => Rgb(0.2f, 0.12f, 0.05f));
            cv.Shape(p => S(p) + 0.046f, p =>
            {
                float n = Mathf.PerlinNoise(p.x * 18f, p.y * 18f);
                var blue = Lerp(Rgb(0.05f, 0.12f, 0.38f), Rgb(0.18f, 0.35f, 0.75f), (p.y - 0.15f) * 1.5f);
                return Mul(blue, 0.85f + n * 0.3f);
            });
            // Gold cross, clipped to the field.
            cv.Shape(p => Mathf.Max(Mathf.Min(Box(p, c + new Vector2(0f, -0.02f), new Vector2(0.045f, 0.5f)), Box(p, c + new Vector2(0f, 0.07f), new Vector2(0.5f, 0.045f))), S(p) + 0.046f),
                p => Lerp(Rgb(0.85f, 0.6f, 0.18f), Rgb(1f, 0.9f, 0.5f), (p.x + p.y - 0.8f) * 2f));
            cv.Shape(p => Mathf.Max(Mathf.Min(Box(p, c + new Vector2(0f, -0.02f), new Vector2(0.012f, 0.5f)), Box(p, c + new Vector2(0f, 0.07f), new Vector2(0.5f, 0.012f))), S(p) + 0.05f),
                p => Rgb(1f, 0.95f, 0.7f, 0.6f));
            // Central gem.
            var g = c + new Vector2(0f, 0.07f);
            cv.Shape(p => Circle(p, g, 0.072f), p => Rgb(0.95f, 0.78f, 0.35f));
            cv.Shape(p => Circle(p, g, 0.055f), p => Lerp(Rgb(0.45f, 0.0f, 0.05f), Rgb(1f, 0.2f, 0.25f), (p.y - g.y + 0.05f) * 9f));
            cv.Shape(p => Circle(p, g + new Vector2(-0.018f, 0.02f), 0.014f), p => Rgb(1f, 0.9f, 0.9f, 0.9f));
            // Rivets.
            for (int k = 0; k < 9; k++)
            {
                float t = k / 8f;
                Vector2 rp = t < 0.5f
                    ? c + new Vector2(Mathf.Lerp(-0.19f, 0.19f, t * 2f), 0.265f)
                    : c + new Vector2(Mathf.Lerp(-0.17f, 0.17f, (t - 0.5f) * 2f), -0.25f + Mathf.Abs(t - 0.75f) * 0.2f);
                if (t >= 0.5f) continue;
                cv.Shape(p => Circle(p, rp, 0.011f), p => Lerp(Rgb(0.6f, 0.45f, 0.15f), Rgb(1f, 0.95f, 0.7f), (p.y - rp.y) * 60f + 0.5f));
            }
            // Gloss.
            cv.Shape(p => Mathf.Max(Ellipse(p, c + new Vector2(-0.12f, 0.16f), new Vector2(0.06f, 0.16f), 0.25f), S(p) + 0.05f), p => Rgb(1f, 1f, 1f, 0.18f));
            return cv;
        }

        // ------------------------------------------------------------------ robot head

        public static Canvas2D Robot(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            Color Steel(Vector2 p, float baseY, float k) => Lerp(Rgb(0.32f, 0.38f, 0.5f), Rgb(0.82f, 0.88f, 0.96f), (p.y - baseY) * k);

            // Antenna.
            cv.Shape(p => Segment(p, new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.87f)) - 0.012f, p => Rgb(0.45f, 0.5f, 0.6f));
            cv.Shape(p => Circle(p, new Vector2(0.5f, 0.89f), 0.036f), p => Lerp(Rgb(0.8f, 0.1f, 0.1f), Rgb(1f, 0.6f, 0.5f), (p.y - 0.86f) * 12f));
            // Shoulders and neck.
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.15f), new Vector2(0.31f, 0.11f), 0.09f), p => Mul(Steel(p, 0.05f, 3.5f), 0.85f));
            cv.Shape(p => Circle(p, new Vector2(0.5f, 0.16f), 0.04f), p => Rgb(0.15f, 0.9f, 0.45f));
            cv.Shape(p => Circle(p, new Vector2(0.5f, 0.16f), 0.018f), p => Rgb(0.8f, 1f, 0.85f));
            cv.Shape(p => Box(p, new Vector2(0.5f, 0.29f), new Vector2(0.07f, 0.04f)), p => Rgb(0.25f, 0.28f, 0.36f));
            for (int k = 0; k < 3; k++)
            {
                float y = 0.265f + k * 0.022f;
                cv.Shape(p => Box(p, new Vector2(0.5f, y), new Vector2(0.07f, 0.004f)), p => Rgb(0.45f, 0.5f, 0.6f));
            }
            // Ears.
            cv.Shape(p => RoundBox(p, new Vector2(0.21f, 0.55f), new Vector2(0.045f, 0.09f), 0.03f), p => Mul(Steel(p, 0.45f, 4f), 0.8f));
            cv.Shape(p => RoundBox(p, new Vector2(0.79f, 0.55f), new Vector2(0.045f, 0.09f), 0.03f), p => Mul(Steel(p, 0.45f, 4f), 0.8f));
            // Head.
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.55f), new Vector2(0.28f, 0.22f), 0.08f), p => Steel(p, 0.33f, 2.4f));
            cv.Shape(p => Mathf.Abs(RoundBox(p, new Vector2(0.5f, 0.55f), new Vector2(0.28f, 0.22f), 0.08f) + 0.012f) - 0.003f, p => Rgb(1f, 1f, 1f, 0.35f));
            // Visor and eyes.
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.59f), new Vector2(0.21f, 0.095f), 0.06f), p => Lerp(Rgb(0.02f, 0.03f, 0.1f), Rgb(0.08f, 0.12f, 0.25f), (p.y - 0.5f) * 5f));
            foreach (float ex in new[] { 0.41f, 0.59f })
            {
                cv.Shape(p => Circle(p, new Vector2(ex, 0.59f), 0.05f), p => Rgb(0.1f, 0.6f, 0.9f, 0.5f));
                cv.Shape(p => Circle(p, new Vector2(ex, 0.59f), 0.036f), p => Rgb(0.3f, 0.95f, 1f));
                cv.Shape(p => Circle(p, new Vector2(ex - 0.01f, 0.6f), 0.013f), p => Rgb(1f, 1f, 1f));
            }
            // Mouth grille.
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.42f), new Vector2(0.12f, 0.035f), 0.015f), p => Rgb(0.08f, 0.09f, 0.14f));
            for (int k = 0; k < 7; k++)
            {
                float x = 0.41f + k * 0.03f;
                cv.Shape(p => Box(p, new Vector2(x, 0.42f), new Vector2(0.005f, 0.024f)), p => Rgb(0.4f, 0.9f, 1f, 0.8f));
            }
            // Bolts.
            foreach (var b in new[] { new Vector2(0.27f, 0.39f), new Vector2(0.73f, 0.39f), new Vector2(0.27f, 0.71f), new Vector2(0.73f, 0.71f) })
                cv.Shape(p => Circle(p, b, 0.013f), p => Lerp(Rgb(0.3f, 0.33f, 0.4f), Rgb(0.95f, 0.97f, 1f), (p.y - b.y) * 40f + 0.5f));
            return cv;
        }

        // ------------------------------------------------------------------ embossed coin (height map)

        public static Canvas2D CoinHeight(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            var c = new Vector2(0.5f, 0.5f);
            float px = cv.PixelSize;
            cv.Set(p =>
            {
                var q = p - c;
                float r = q.magnitude;
                float alpha = Mathf.Clamp01(0.5f - (r - 0.44f) / px);
                float h = 0.42f + 0.1f * (1f - r / 0.44f);
                // Rim.
                float rim = Smooth(0.44f, 0.425f, r) * Smooth(0.36f, 0.385f, r);
                h = Mathf.Lerp(h, 0.88f - (r - 0.405f) * 2f, rim);
                // Ring of beads.
                float ang = Mathf.Atan2(q.y, q.x);
                float seg = Mathf.PI * 2f / 28f;
                float a2 = Mathf.Repeat(ang + seg * 0.5f, seg) - seg * 0.5f;
                var bead = new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * r - new Vector2(0.335f, 0f);
                float beadH = Smooth(0.016f, 0.004f, bead.magnitude);
                h = Mathf.Max(h, 0.5f + beadH * 0.3f);
                // Star with bevel and ridges.
                float sd = Star5(q, 0.24f, 0.45f);
                float bevel = Mathf.Clamp01(-sd / 0.035f);
                float sectors = Mathf.PI * 2f / 10f;
                float a3 = Mathf.Abs(Mathf.Repeat(ang + Mathf.PI * 0.5f, sectors) - sectors * 0.5f) / (sectors * 0.5f);
                float ridge = 1f - a3;
                float starH = 0.62f + bevel * (0.25f + 0.13f * ridge * Mathf.Clamp01(1f - r / 0.24f));
                h = Mathf.Lerp(h, starH, Mathf.Clamp01(0.5f - sd / px));
                // Inner ring line.
                h -= Smooth(0.006f, 0.0f, Mathf.Abs(r - 0.3f)) * 0.08f;
                return new Color(h, h, h, alpha);
            });
            return cv;
        }

        // ------------------------------------------------------------------ grass tuft with flowers

        static void Blade(Canvas2D cv, Vector2 b, Vector2 tip, float bend, float w0, Color root, Color tipCol)
        {
            var mid = (b + tip) * 0.5f + new Vector2(-(tip - b).y, (tip - b).x).normalized * bend;
            const int N = 14;
            var pts = new Vector2[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N;
                pts[i] = (1 - t) * (1 - t) * b + 2 * (1 - t) * t * mid + t * t * tip;
            }
            float minX = Mathf.Min(b.x, Mathf.Min(mid.x, tip.x)) - w0, maxX = Mathf.Max(b.x, Mathf.Max(mid.x, tip.x)) + w0;
            float minY = Mathf.Min(b.y, Mathf.Min(mid.y, tip.y)) - w0, maxY = Mathf.Max(b.y, Mathf.Max(mid.y, tip.y)) + w0;
            cv.Draw(p =>
            {
                float best = 1e9f, bt = 0f, bw = w0;
                for (int i = 0; i < N; i++)
                {
                    float d = Segment(p, pts[i], pts[i + 1], out float st);
                    float t = (i + st) / N;
                    float w = w0 * Mathf.Pow(1f - t, 0.85f) + 0.0015f;
                    float sd = d - w;
                    if (sd < best) { best = sd; bt = t; bw = w; }
                }
                float centre = Mathf.Clamp01(-best / Mathf.Max(bw, 1e-4f));
                var col = Lerp(root, tipCol, bt);
                col = Mul(col, 0.75f + 0.35f * centre);
                return (best, col);
            }, new Rect(minX, minY, maxX - minX, maxY - minY));
        }

        public static Canvas2D GrassTuft(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            Random.InitState(7);
            var baseP = new Vector2(0.5f, 0.075f);
            // Back blades (darker), then front.
            for (int layer = 0; layer < 2; layer++)
            {
                int count = layer == 0 ? 9 : 8;
                for (int k = 0; k < count; k++)
                {
                    float u = (k + Random.Range(-0.3f, 0.3f)) / (count - 1);
                    float ang = Mathf.Lerp(-0.85f, 0.85f, u) + Random.Range(-0.12f, 0.12f);
                    float len = Random.Range(0.42f, 0.72f) * (1f - Mathf.Abs(ang) * 0.35f) * (layer == 0 ? 1.08f : 0.95f);
                    var b = baseP + new Vector2(Mathf.Lerp(-0.12f, 0.12f, u) + Random.Range(-0.02f, 0.02f), 0f);
                    var tip = b + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * len;
                    float bend = (ang > 0 ? -1f : 1f) * Random.Range(0.02f, 0.07f);
                    var root = layer == 0 ? Rgb(0.06f, 0.22f, 0.1f) : Rgb(0.1f, 0.35f, 0.12f);
                    var tipC = layer == 0 ? Rgb(0.32f, 0.6f, 0.22f) : Rgb(0.6f, 0.88f, 0.32f);
                    Blade(cv, b, tip, bend, Random.Range(0.018f, 0.028f), root, tipC);
                }
            }
            // Flower stems and blossoms.
            var flowers = new[] { new Vector2(0.36f, 0.78f), new Vector2(0.6f, 0.86f), new Vector2(0.72f, 0.64f) };
            var petals = new[] { Rgb(1f, 0.55f, 0.75f), Rgb(1f, 0.85f, 0.35f), Rgb(0.65f, 0.55f, 1f) };
            for (int f = 0; f < flowers.Length; f++)
            {
                var fp = flowers[f];
                Blade(cv, baseP + new Vector2((fp.x - 0.5f) * 0.3f, 0f), fp, (fp.x - 0.5f) * 0.1f, 0.008f, Rgb(0.1f, 0.32f, 0.12f), Rgb(0.35f, 0.65f, 0.25f));
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f + f;
                    var pc = fp + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.032f;
                    var pcol = petals[f];
                    cv.Shape(p => Ellipse(p, pc, new Vector2(0.03f, 0.018f), a), p => Lerp(Mul(pcol, 0.75f), pcol, 1f - (p - pc).magnitude * 25f));
                }
                cv.Shape(p => Circle(p, fp, 0.02f), p => Rgb(1f, 0.8f, 0.2f));
                cv.Shape(p => Circle(p, fp + new Vector2(-0.006f, 0.006f), 0.007f), p => Rgb(1f, 1f, 0.8f));
            }
            // Earth mound.
            cv.Shape(p => Ellipse(p, new Vector2(0.5f, 0.06f), new Vector2(0.27f, 0.055f)), p =>
            {
                float n = Mathf.PerlinNoise(p.x * 40f, p.y * 40f);
                return Mul(Lerp(Rgb(0.2f, 0.12f, 0.07f), Rgb(0.38f, 0.25f, 0.14f), (p.y - 0.01f) * 10f), 0.8f + n * 0.4f);
            });
            return cv;
        }

        // ------------------------------------------------------------------ synthwave sunset landscape

        public static Canvas2D SunsetLandscape(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            float px = cv.PixelSize;
            float Ridge(float x, float seed, float amp, float freq)
            {
                float n = 0f, a = 1f, f = freq, norm = 0f;
                for (int o = 0; o < 4; o++) { n += (1f - Mathf.Abs(Mathf.PerlinNoise(x * f + seed, seed * 1.7f) * 2f - 1f)) * a; norm += a; a *= 0.5f; f *= 2.1f; }
                return n / norm * amp;
            }
            cv.Set(p =>
            {
                float y = p.y;
                // Sky.
                Color col = Lerp(Rgb(1f, 0.72f, 0.35f), Rgb(0.92f, 0.32f, 0.45f), Smooth(0.42f, 0.6f, y));
                col = Lerp(col, Rgb(0.32f, 0.1f, 0.42f), Smooth(0.58f, 0.82f, y));
                col = Lerp(col, Rgb(0.08f, 0.04f, 0.18f), Smooth(0.8f, 1f, y));
                // Stars.
                float sh = Hash(Mathf.Floor(p.x * 160f), Mathf.Floor(p.y * 160f));
                if (sh > 0.993f && y > 0.75f) col = Lerp(col, Rgb(1f, 0.95f, 1f), 0.8f);
                // Sun with stripe gaps in its lower half.
                var sc = new Vector2(0.5f, 0.5f);
                float sd = (p - sc).magnitude - 0.19f;
                float sunA = Mathf.Clamp01(0.5f - sd / px);
                float below = sc.y + 0.06f - y;
                if (below > 0f)
                {
                    float stripe = Sdf.Frac(y * 34f);
                    float gap = Mathf.Clamp01(below * 3.2f);
                    sunA *= Smooth(gap - 0.03f, gap + 0.03f, stripe);
                }
                var sun = Lerp(Rgb(1f, 0.25f, 0.55f), Rgb(1f, 0.95f, 0.45f), (y - 0.32f) * 2.8f);
                col = Lerp(col, sun, sunA);
                col += Mul(Rgb(1f, 0.6f, 0.4f), Mathf.Exp(-Mathf.Max(sd, 0f) * 14f) * 0.25f * (1f - sunA));
                // Clouds streaks.
                for (int k = 0; k < 4; k++)
                {
                    float cy = 0.62f + k * 0.07f;
                    float cx = 0.2f + Hash(k * 3.3f) * 0.6f;
                    float d = Ellipse(p, new Vector2(cx, cy), new Vector2(0.18f, 0.012f));
                    col = Lerp(col, Rgb(0.55f, 0.2f, 0.45f, 1f), Mathf.Clamp01(0.5f - d / px) * 0.75f);
                }
                // Mountains: far, mid, near.
                float far = 0.42f + Ridge(p.x, 3.1f, 0.2f, 3f);
                float mid = 0.34f + Ridge(p.x, 7.7f, 0.14f, 4f);
                float near = 0.2f + Ridge(p.x, 13.1f, 0.08f, 5f);
                col = Lerp(col, Lerp(Rgb(0.62f, 0.28f, 0.5f), Rgb(0.78f, 0.42f, 0.55f), (y - 0.42f) * 3f), Mathf.Clamp01(0.5f - (y - far) / px));
                col = Lerp(col, Lerp(Rgb(0.3f, 0.1f, 0.32f), Rgb(0.45f, 0.18f, 0.4f), (y - 0.34f) * 4f), Mathf.Clamp01(0.5f - (y - mid) / px));
                col = Lerp(col, Rgb(0.1f, 0.03f, 0.14f), Mathf.Clamp01(0.5f - (y - near) / px));
                // Pines on the near ridge.
                for (int k = 0; k < 9; k++)
                {
                    float tx = 0.05f + k * 0.11f + (Hash(k * 7.7f) - 0.5f) * 0.05f;
                    float ty = 0.2f + Ridge(tx, 13.1f, 0.08f, 5f) - 0.01f;
                    float th = 0.07f + Hash(k * 1.3f) * 0.06f;
                    float lx = Mathf.Abs(p.x - tx);
                    float ly = (p.y - ty) / th;
                    float tri = (ly >= 0f && ly <= 1f) ? lx - (1f - ly) * th * 0.28f * (0.7f + 0.3f * Sdf.Frac(ly * 3f)) : 1f;
                    col = Lerp(col, Rgb(0.06f, 0.02f, 0.09f), Mathf.Clamp01(0.5f - tri / px));
                }
                col.a = 1f;
                return col;
            });
            return cv;
        }

        // ------------------------------------------------------------------ night city (tiles horizontally)

        public static Canvas2D NightCity(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            float px = cv.PixelSize;
            // Building layout per layer: edges in 0..1 that wrap.
            float[][] edges = new float[2][];
            float[][] heights = new float[2][];
            Random.InitState(21);
            for (int l = 0; l < 2; l++)
            {
                int n = l == 0 ? 13 : 9;
                var w = new float[n];
                float sum = 0f;
                for (int i = 0; i < n; i++) { w[i] = Random.Range(0.6f, 1.4f); sum += w[i]; }
                edges[l] = new float[n + 1];
                heights[l] = new float[n];
                float acc = 0f;
                for (int i = 0; i < n; i++)
                {
                    edges[l][i] = acc;
                    acc += w[i] / sum;
                    heights[l][i] = l == 0 ? Random.Range(0.45f, 0.82f) : Random.Range(0.26f, 0.55f);
                }
                edges[l][n] = 1f;
            }

            cv.Set(p =>
            {
                float x = p.x, y = p.y;
                Color col = Lerp(Rgb(0.35f, 0.12f, 0.4f), Rgb(0.04f, 0.04f, 0.14f), Smooth(0.1f, 0.75f, y));
                if (Hash(Mathf.Floor(x * 200f), Mathf.Floor(y * 200f)) > 0.994f && y > 0.55f) col = Rgb(0.9f, 0.9f, 1f);
                float md = (p - new Vector2(0.78f, 0.84f)).magnitude;
                col = Lerp(col, Rgb(1f, 0.95f, 0.8f), Mathf.Clamp01(0.5f - (md - 0.055f) / px));
                col += Mul(Rgb(0.6f, 0.5f, 0.7f), Mathf.Exp(-md * 10f) * 0.2f);

                for (int l = 0; l < 2; l++)
                {
                    var e = edges[l];
                    int i = 0;
                    while (i < e.Length - 2 && x >= e[i + 1]) i++;
                    float bx0 = e[i], bx1 = e[i + 1];
                    float top = heights[l][i];
                    float inset = 0.004f;
                    bool inB = y < top && x > bx0 + inset && x < bx1 - inset;
                    if (!inB) continue;
                    float edgeA = Mathf.Clamp01(0.5f - (y - top) / px);
                    var wall = l == 0 ? Rgb(0.1f, 0.08f, 0.2f) : Rgb(0.04f, 0.035f, 0.08f);
                    col = Lerp(col, wall, edgeA);
                    // Windows.
                    float wx = (x - bx0) * 55f, wy = y * 45f;
                    float fx = Sdf.Frac(wx), fy = Sdf.Frac(wy);
                    float lit = Hash(Mathf.Floor(wx) + i * 37 + l * 101, Mathf.Floor(wy));
                    bool win = fx > 0.25f && fx < 0.75f && fy > 0.3f && fy < 0.8f && y < top - 0.02f && y > 0.1f;
                    if (win && lit > (l == 0 ? 0.72f : 0.6f))
                    {
                        var wc = lit > 0.93f ? Rgb(0.5f, 0.95f, 1f) : Rgb(1f, 0.82f, 0.45f);
                        col = Lerp(col, Mul(wc, l == 0 ? 0.65f : 1f), 0.9f);
                    }
                    // Neon signs on some near buildings.
                    if (l == 1 && Hash(i * 5.1f) > 0.5f)
                    {
                        float sy = top - 0.06f;
                        float sx = (bx0 + bx1) * 0.5f;
                        float sdS = Mathf.Abs(Box(p, new Vector2(sx, sy), new Vector2((bx1 - bx0) * 0.3f, 0.018f))) - 0.003f;
                        var neon = Hash(i * 2.7f) > 0.5f ? Rgb(1f, 0.25f, 0.7f) : Rgb(0.25f, 1f, 0.95f);
                        col = Lerp(col, neon, Mathf.Clamp01(0.5f - sdS / px));
                        col += Mul(neon, Mathf.Exp(-Mathf.Max(sdS, 0f) * 90f) * 0.3f);
                    }
                    // Rooftop beacons.
                    if (l == 0 && Hash(i * 9.1f) > 0.6f)
                    {
                        float bd = (p - new Vector2((bx0 + bx1) * 0.5f, top + 0.01f)).magnitude;
                        col += Mul(Rgb(1f, 0.2f, 0.2f), Mathf.Exp(-bd * 160f));
                    }
                }
                // Street.
                if (y < 0.08f)
                {
                    col = Lerp(col, Rgb(0.03f, 0.03f, 0.05f), Mathf.Clamp01(0.5f - (y - 0.08f) / px));
                    if (y > 0.035f && y < 0.042f && Sdf.Frac(x * 24f) < 0.5f) col = Rgb(0.8f, 0.7f, 0.3f);
                    float car = Sdf.Frac(x * 5f + 0.3f);
                    if (y > 0.012f && y < 0.024f && car < 0.08f) col = car < 0.04f ? Rgb(1f, 0.15f, 0.1f) : Rgb(1f, 1f, 0.85f);
                }
                col.a = 1f;
                return col;
            });
            return cv;
        }

        // ------------------------------------------------------------------ trading card

        public static Canvas2D Card(int width = 368, int height = 512)
        {
            var cv = new Canvas2D(width, height);
            float aw = cv.Aspect; // card width in canvas units
            var cc = new Vector2(aw * 0.5f, 0.5f);
            var half = new Vector2(aw * 0.5f - 0.01f, 0.49f);

            // Body and frame.
            cv.Shape(p => RoundBox(p, cc, half, 0.04f), p => Lerp(Rgb(0.08f, 0.08f, 0.16f), Rgb(0.16f, 0.15f, 0.28f), p.y));
            cv.Shape(p => Mathf.Abs(RoundBox(p, cc, half - new Vector2(0.03f, 0.03f), 0.025f)) - 0.003f, p => Rgb(0.95f, 0.8f, 0.45f));
            // Art window.
            var ac = new Vector2(aw * 0.5f, 0.66f);
            var ah = new Vector2(aw * 0.5f - 0.06f, 0.23f);
            cv.Shape(p => RoundBox(p, ac, ah, 0.015f), p =>
            {
                float t = (p.y - (ac.y - ah.y)) / (ah.y * 2f);
                var sky = Lerp(Rgb(0.55f, 0.2f, 0.55f), Rgb(0.04f, 0.05f, 0.2f), t);
                if (Hash(Mathf.Floor(p.x * 150f), Mathf.Floor(p.y * 150f)) > 0.985f) sky = Rgb(1f, 1f, 1f);
                return sky;
            });
            // Glowing crystal in the art.
            var cr = ac + new Vector2(0f, 0.03f);
            cv.Shape(p => Mathf.Max(RoundBox(p, ac, ah, 0.015f), Circle(p, cr, 0.13f)), p => Rgb(0.4f, 0.8f, 1f, Mathf.Clamp01(0.45f - (p - cr).magnitude * 3.2f)));
            float Diamond(Vector2 p) { var q = p - cr; return (Mathf.Abs(q.x) * 1.7f + Mathf.Abs(q.y) * 0.9f) * 0.7f - 0.09f; }
            cv.Shape(Diamond, p => (p.x < cr.x) ^ (p.y > cr.y) ? Rgb(0.45f, 0.95f, 1f) : Rgb(0.2f, 0.55f, 0.95f));
            cv.Shape(p => Mathf.Max(Diamond(p), Mathf.Abs(p.x - cr.x) - 0.003f), p => Rgb(0.9f, 1f, 1f, 0.8f));
            // Mountains in the art.
            cv.Shape(p => Mathf.Max(RoundBox(p, ac, ah, 0.015f), p.y - (0.5f + 0.06f * Mathf.Abs(Mathf.Sin(p.x * 14f)) + 0.03f * Mathf.Sin(p.x * 37f))), p => Rgb(0.06f, 0.05f, 0.14f));
            cv.Shape(p => Mathf.Abs(RoundBox(p, ac, ah, 0.015f)) - 0.004f, p => Rgb(0.95f, 0.8f, 0.45f));
            // Title bar.
            var tc = new Vector2(aw * 0.5f, 0.37f);
            cv.Shape(p => RoundBox(p, tc, new Vector2(aw * 0.5f - 0.05f, 0.035f), 0.01f), p => Rgb(0.18f, 0.12f, 0.08f));
            cv.Shape(p => Mathf.Abs(RoundBox(p, tc, new Vector2(aw * 0.5f - 0.05f, 0.035f), 0.01f)) - 0.003f, p => Rgb(0.95f, 0.8f, 0.45f));
            cv.Shape(p => RoundBox(p, tc - new Vector2(0.05f, 0f), new Vector2(0.15f, 0.009f), 0.009f), p => Rgb(0.98f, 0.92f, 0.75f));
            // Text box with fake text lines.
            var bc = new Vector2(aw * 0.5f, 0.19f);
            var bh = new Vector2(aw * 0.5f - 0.06f, 0.12f);
            cv.Shape(p => RoundBox(p, bc, bh, 0.01f), p => Rgb(0.82f, 0.8f, 0.72f));
            for (int k = 0; k < 4; k++)
            {
                float y = 0.27f - k * 0.045f;
                float len = k == 3 ? 0.12f : 0.2f - Hash(k * 3.1f) * 0.03f;
                cv.Shape(p => RoundBox(p, new Vector2(0.09f + len * 0.5f, y), new Vector2(len * 0.5f, 0.006f), 0.006f), p => Rgb(0.35f, 0.32f, 0.3f));
            }
            // Cost gem and rarity star.
            var gc = new Vector2(aw - 0.07f, 0.93f);
            cv.Shape(p => Circle(p, gc, 0.038f), p => Rgb(0.95f, 0.8f, 0.45f));
            cv.Shape(p => Circle(p, gc, 0.028f), p => Lerp(Rgb(0.1f, 0.2f, 0.7f), Rgb(0.5f, 0.8f, 1f), (p.y - gc.y) * 20f + 0.5f));
            cv.Shape(p => Star5(p - new Vector2(aw * 0.5f, 0.045f), 0.022f, 0.45f), p => Rgb(1f, 0.85f, 0.35f));
            return cv;
        }

        // ------------------------------------------------------------------ dungeon floor map

        public static Canvas2D DungeonMap(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            float px = cv.PixelSize;
            cv.Set(p =>
            {
                const float tiles = 10f;
                float tx = p.x * tiles, ty = p.y * tiles;
                // Running bond: offset every other row.
                float row = Mathf.Floor(ty);
                tx += (row % 2f) * 0.5f;
                float cx = Mathf.Floor(tx);
                float fx = Sdf.Frac(tx), fy = Sdf.Frac(ty);
                float h = Hash(cx, row);
                float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy));
                float mortar = Smooth(0.035f, 0.07f, edge);
                float n = Mathf.PerlinNoise(p.x * 30f, p.y * 30f);
                var stone = Lerp(Rgb(0.32f, 0.33f, 0.38f), Rgb(0.5f, 0.48f, 0.45f), h);
                stone = Mul(stone, 0.8f + n * 0.35f);
                // Bevel light on stones.
                stone = Mul(stone, 1f + (fy - 0.5f) * 0.25f - (fx - 0.5f) * 0.1f);
                // Moss.
                float moss = Smooth(0.6f, 0.75f, Mathf.PerlinNoise(p.x * 6f + 3f, p.y * 6f));
                stone = Lerp(stone, Rgb(0.22f, 0.38f, 0.16f), moss * 0.7f);
                // Cracks.
                float crack = Mathf.Abs(Mathf.PerlinNoise(p.x * 18f, p.y * 18f) - 0.5f);
                stone = Lerp(stone, Rgb(0.1f, 0.1f, 0.12f), Smooth(0.012f, 0.0f, crack) * 0.8f);
                var col = Lerp(Rgb(0.08f, 0.07f, 0.08f), stone, mortar);
                // Red carpet runner across the room.
                float carpet = Mathf.Abs(p.y - 0.42f) - 0.07f;
                if (carpet < 0f)
                {
                    var cc = Rgb(0.55f, 0.08f, 0.1f);
                    if (Mathf.Abs(Mathf.Abs(p.y - 0.42f) - 0.055f) < 0.006f) cc = Rgb(0.9f, 0.7f, 0.25f);
                    col = Lerp(col, cc, Mathf.Clamp01(0.5f - carpet / px));
                }
                // Pool.
                float pool = (p - new Vector2(0.78f, 0.78f)).magnitude - 0.11f;
                col = Lerp(col, Rgb(0.45f, 0.42f, 0.4f), Mathf.Clamp01(0.5f - (pool - 0.02f) / px));
                col = Lerp(col, Lerp(Rgb(0.05f, 0.25f, 0.4f), Rgb(0.2f, 0.6f, 0.8f), 0.5f + (p.y - 0.78f) * 4f), Mathf.Clamp01(0.5f - pool / px));
                col.a = 1f;
                return col;
            });
            // Pillars with shadows.
            foreach (var c in new[] { new Vector2(0.2f, 0.2f), new Vector2(0.2f, 0.66f), new Vector2(0.55f, 0.2f), new Vector2(0.55f, 0.66f) })
            {
                cv.Shape(p => Circle(p, c + new Vector2(0.02f, -0.02f), 0.055f), p => Rgb(0f, 0f, 0f, 0.5f));
                cv.Shape(p => Circle(p, c, 0.05f), p => Lerp(Rgb(0.35f, 0.33f, 0.36f), Rgb(0.75f, 0.72f, 0.7f), Vector2.Dot((p - c).normalized, new Vector2(-0.7f, 0.7f)) * 0.5f + 0.5f));
                cv.Shape(p => Mathf.Abs(Circle(p, c, 0.035f)) - 0.003f, p => Rgb(0.25f, 0.24f, 0.27f));
            }
            // Treasure chest.
            var tc = new Vector2(0.86f, 0.2f);
            cv.Shape(p => RoundBox(p, tc + new Vector2(0.01f, -0.01f), new Vector2(0.06f, 0.045f), 0.008f), p => Rgb(0f, 0f, 0f, 0.5f));
            cv.Shape(p => RoundBox(p, tc, new Vector2(0.06f, 0.045f), 0.008f), p => Rgb(0.45f, 0.25f, 0.1f));
            cv.Shape(p => Box(p, tc, new Vector2(0.06f, 0.008f)), p => Rgb(0.95f, 0.75f, 0.25f));
            cv.Shape(p => Box(p, tc, new Vector2(0.008f, 0.045f)), p => Rgb(0.95f, 0.75f, 0.25f));
            // Scattered gems and coins.
            Random.InitState(5);
            for (int k = 0; k < 18; k++)
            {
                var g = new Vector2(Random.Range(0.05f, 0.95f), Random.Range(0.05f, 0.95f));
                var gcCol = Color.HSVToRGB(Random.value, 0.75f, 1f);
                if (k % 3 == 0) gcCol = Rgb(1f, 0.82f, 0.3f);
                cv.Shape(p => Circle(p, g, 0.011f), p => Lerp(Mul(gcCol, 0.55f), gcCol, (p.y - g.y) * 50f + 0.5f));
            }
            return cv;
        }

        // ------------------------------------------------------------------ sword

        static float SwordBlade(Vector2 p)
        {
            const float y0 = 0.32f, y1 = 0.90f;
            if (p.y >= y1) return (p - new Vector2(0.5f, y1)).magnitude;
            float t = Mathf.Clamp01((p.y - y0) / (y1 - y0));
            float halfW = Mathf.Lerp(0.05f, 0.0f, t);
            float dx = Mathf.Abs(p.x - 0.5f) - halfW;
            if (p.y < y0) return Mathf.Max(dx, y0 - p.y);
            return dx;
        }

        public static Canvas2D Sword(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            cv.Draw(p =>
            {
                float d = SwordBlade(p);
                float edge = Mathf.Abs(p.x - 0.5f) / 0.05f;
                var steel = Lerp(Rgb(0.78f, 0.84f, 0.92f), Rgb(0.28f, 0.32f, 0.4f), Mathf.Clamp01(edge));
                steel = Lerp(steel, Rgb(0.55f, 0.6f, 0.7f), Smooth(0.32f, 0.9f, p.y) * 0.35f);
                return (d, steel);
            });
            // Cutting edge.
            cv.Draw(p =>
            {
                float d = Mathf.Abs(SwordBlade(p)) - 0.0035f;
                float clip = Mathf.Max(0.34f - p.y, p.y - 0.885f);
                return (Mathf.Max(d, clip), Rgb(0.92f, 0.96f, 1f, 0.85f));
            });
            // Fuller.
            cv.Draw(p =>
            {
                float d = Mathf.Abs(p.x - 0.5f) - 0.007f;
                float clip = Mathf.Max(0.4f - p.y, p.y - 0.78f);
                return (Mathf.Max(d, clip), Rgb(0.12f, 0.14f, 0.18f, 0.7f));
            });
            // Crossguard, grip, pommel, gem.
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.315f), new Vector2(0.16f, 0.02f), 0.012f),
                p => Lerp(Rgb(0.55f, 0.32f, 0.08f), Rgb(1f, 0.82f, 0.35f), (p.y - 0.29f) * 8f));
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.24f), new Vector2(0.026f, 0.055f), 0.01f),
                p => Lerp(Rgb(0.28f, 0.12f, 0.06f), Rgb(0.45f, 0.22f, 0.1f), Mathf.PerlinNoise(p.y * 40f, 0.2f)));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.205f + i * 0.024f;
                cv.Shape(p => Mathf.Max(Mathf.Abs(p.y - y) - 0.0035f, Mathf.Abs(p.x - 0.5f) - 0.027f),
                    p => Rgb(0.85f, 0.65f, 0.25f, 0.9f));
            }
            cv.Shape(p => Circle(p, new Vector2(0.5f, 0.165f), 0.042f),
                p => Lerp(Rgb(0.45f, 0.28f, 0.08f), Rgb(1f, 0.86f, 0.4f), (p.y - 0.14f) * 6f));
            cv.Shape(p => Circle(p, new Vector2(0.5f, 0.165f), 0.016f), p => Rgb(0.75f, 0.08f, 0.1f));
            cv.Shape(p => Circle(p, new Vector2(0.494f, 0.172f), 0.005f), p => Rgb(1f, 0.7f, 0.7f, 0.8f));
            return cv;
        }

        // ------------------------------------------------------------------ potion

        static float PotionBody(Vector2 p) => Ellipse(p, new Vector2(0.5f, 0.40f), new Vector2(0.20f, 0.26f));
        static float PotionNeck(Vector2 p) => RoundBox(p, new Vector2(0.5f, 0.68f), new Vector2(0.055f, 0.09f), 0.02f);
        static float PotionBottle(Vector2 p) => Mathf.Min(PotionBody(p), PotionNeck(p));

        public static Canvas2D Potion(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            const float fill = 0.50f;
            float Liquid(Vector2 p) => Mathf.Max(PotionBody(p) + 0.016f, p.y - fill);

            cv.Draw(p =>
            {
                float d = Liquid(p);
                float t = Mathf.Clamp01((fill - p.y) / 0.32f);
                var col = Lerp(Rgb(0.25f, 0.95f, 0.45f), Rgb(0.02f, 0.28f, 0.12f), t);
                col = Mul(col, 0.9f + Mathf.PerlinNoise(p.x * 12f, p.y * 12f) * 0.2f);
                return (d, col);
            });
            // Meniscus.
            cv.Shape(p => Mathf.Max(Mathf.Abs(p.y - fill) - 0.005f, PotionBody(p) + 0.02f),
                p => Rgb(0.7f, 1f, 0.8f, 0.85f));
            // Bubbles inside the liquid.
            cv.Shape(p => Mathf.Max(Circle(p, new Vector2(0.44f, 0.36f), 0.018f), Liquid(p)), p => Rgb(0.75f, 1f, 0.85f, 0.55f));
            cv.Shape(p => Mathf.Max(Circle(p, new Vector2(0.56f, 0.30f), 0.012f), Liquid(p)), p => Rgb(0.8f, 1f, 0.9f, 0.45f));
            cv.Shape(p => Mathf.Max(Circle(p, new Vector2(0.48f, 0.26f), 0.008f), Liquid(p)), p => Rgb(0.85f, 1f, 0.92f, 0.4f));
            // Glass body and neck, then the rim, cork and label.
            cv.Shape(p => PotionBottle(p) + 0.008f, p => Rgb(0.72f, 0.88f, 1f, 0.2f));
            cv.Shape(p => Mathf.Abs(PotionBottle(p)) - 0.006f, p => Rgb(0.88f, 0.96f, 1f, 0.9f));
            cv.Shape(p => RoundBox(p, new Vector2(0.5f, 0.80f), new Vector2(0.07f, 0.028f), 0.01f),
                p => Lerp(Rgb(0.35f, 0.18f, 0.08f), Rgb(0.62f, 0.38f, 0.18f), (p.y - 0.77f) * 10f));
            cv.Shape(p => Ellipse(p, new Vector2(0.40f, 0.52f), new Vector2(0.018f, 0.07f)), p => Rgb(1f, 1f, 1f, 0.55f));
            cv.Draw(p =>
            {
                float d = Mathf.Max(RoundBox(p, new Vector2(0.5f, 0.38f), new Vector2(0.09f, 0.055f), 0.012f), PotionBody(p));
                return (d, Rgb(0.93f, 0.9f, 0.8f, 0.92f));
            });
            cv.Shape(p => Mathf.Max(Circle(p, new Vector2(0.5f, 0.39f), 0.018f), PotionBody(p)), p => Rgb(0.15f, 0.55f, 0.3f));
            return cv;
        }

        // ------------------------------------------------------------------ hero
        // Value bands are deliberate: the gradient-map shader recolours by luminance.

        public static Canvas2D Hero(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            cv.Shape(p => Ellipse(p, new Vector2(0.48f, 0.42f), new Vector2(0.2f, 0.26f)), p => Rgb(0.07f, 0.09f, 0.22f));
            cv.Shape(p => RoundBox(p, new Vector2(0.46f, 0.27f), new Vector2(0.032f, 0.09f), 0.018f), p => Rgb(0.2f, 0.16f, 0.24f));
            cv.Shape(p => RoundBox(p, new Vector2(0.56f, 0.27f), new Vector2(0.032f, 0.09f), 0.018f), p => Rgb(0.2f, 0.16f, 0.24f));
            cv.Shape(p => RoundBox(p, new Vector2(0.46f, 0.18f), new Vector2(0.046f, 0.028f), 0.012f), p => Rgb(0.1f, 0.06f, 0.05f));
            cv.Shape(p => RoundBox(p, new Vector2(0.56f, 0.18f), new Vector2(0.046f, 0.028f), 0.012f), p => Rgb(0.1f, 0.06f, 0.05f));
            cv.Shape(p => Ellipse(p, new Vector2(0.51f, 0.45f), new Vector2(0.115f, 0.15f)), p => Rgb(0.62f, 0.13f, 0.16f));
            cv.Shape(p => RoundBox(p, new Vector2(0.64f, 0.48f), new Vector2(0.055f, 0.026f), 0.018f), p => Rgb(0.82f, 0.58f, 0.44f));
            cv.Shape(p => Circle(p, new Vector2(0.51f, 0.66f), 0.082f), p => Rgb(0.93f, 0.7f, 0.52f));
            cv.Draw(p =>
            {
                float d = Mathf.Max(Circle(p, new Vector2(0.51f, 0.71f), 0.088f), 0.68f - p.y);
                return (d, Rgb(0.28f, 0.12f, 0.08f));
            });
            cv.Shape(p => Circle(p, new Vector2(0.545f, 0.665f), 0.012f), p => Rgb(0.04f, 0.03f, 0.05f));
            cv.Shape(p => Circle(p, new Vector2(0.549f, 0.67f), 0.004f), p => Rgb(1f, 1f, 1f));
            cv.Shape(p => RoundBox(p, new Vector2(0.51f, 0.35f), new Vector2(0.11f, 0.016f), 0.008f), p => Rgb(0.95f, 0.74f, 0.22f));
            cv.Draw(p =>
            {
                var a = new Vector2(0.66f, 0.5f);
                var b = new Vector2(0.82f, 0.86f);
                float t;
                float d = Segment(p, a, b, out t) - Mathf.Lerp(0.016f, 0.002f, t);
                return (d, Rgb(0.86f, 0.9f, 0.96f));
            });
            cv.Shape(p => Circle(p, new Vector2(0.645f, 0.48f), 0.02f), p => Rgb(0.9f, 0.68f, 0.22f));
            return cv;
        }

        // ------------------------------------------------------------------ hex mosaic

        public static Canvas2D HexMosaic(int size = 512)
        {
            var cv = new Canvas2D(size, size);
            const float scale = 11f;
            var r = new Vector2(1f, 1.7320508f);
            cv.Set(p =>
            {
                var q = p * scale;
                // Nearest hex centre from two offset grids.
                var a = new Vector2(Mod(q.x, r.x), Mod(q.y, r.y)) - r * 0.5f;
                var b = new Vector2(Mod(q.x - r.x * 0.5f, r.x), Mod(q.y - r.y * 0.5f, r.y)) - r * 0.5f;
                var g = a.sqrMagnitude < b.sqrMagnitude ? a : b;
                var id = q - g;
                // Hex distance from centre (0 centre, 0.5 edge).
                var ag = new Vector2(Mathf.Abs(g.x), Mathf.Abs(g.y));
                float hd = Mathf.Max(Vector2.Dot(ag, new Vector2(0.5f, 0.8660254f)), ag.x);
                float h = Hash(Mathf.Round(id.x * 2f), Mathf.Round(id.y * 2f));
                float hue = Sdf.Frac(0.55f + id.x / scale * 0.35f + id.y / scale * 0.2f + h * 0.08f);
                var col = Color.HSVToRGB(hue, 0.65f, 0.55f + h * 0.4f);
                col = Mul(col, 1.1f - hd * 0.6f);
                float gap = Smooth(0.47f, 0.44f, hd);
                col = Lerp(Rgb(0.03f, 0.03f, 0.06f), col, gap);
                // Inner bevel highlight.
                col += Mul(Rgb(1f, 1f, 1f), Smooth(0.36f, 0.42f, hd) * gap * 0.15f * (g.y > 0 ? 1f : 0.3f));
                col.a = 1f;
                return col;
            });
            return cv;
        }

        static float Mod(float x, float m) => x - m * Mathf.Floor(x / m);
    }
}
