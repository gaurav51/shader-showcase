using UnityEngine;

namespace UIShaders.EditorTools
{
    /// <summary>Tiny signed-distance painter for the showcase. Nothing is imported.</summary>
    static class UIShaderArt
    {
        public static Texture2D White()
        {
            var t = New(16, 16);
            var px = new Color[16 * 16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        public static Texture2D Sword() => Paint(256, 256, SwordAt);
        public static Texture2D Heart() => Paint(256, 256, HeartAt);
        public static Texture2D Bolt() => Paint(256, 256, BoltAt);
        public static Texture2D Shield() => Paint(256, 256, ShieldAt);
        public static Texture2D Gem() => Paint(256, 256, GemAt);
        public static Texture2D Chest() => Paint(256, 256, ChestAt);
        public static Texture2D Card() => Paint(512, 768, CardAt);
        public static Texture2D Ring() => Paint(512, 768, RingAt);
        public static Texture2D Banner() => Paint(640, 160, BannerAt);

        static Texture2D New(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        static Texture2D Paint(int w, int h, System.Func<Vector2, Color> fn)
        {
            var t = New(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var uv = new Vector2((x + 0.5f) / w, (y + 0.5f) / h);
                px[y * w + x] = fn(uv);
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // -------------------------------------------------------------- shapes

        static float SdCircle(Vector2 p, float r) => p.magnitude - r;

        static float SdBox(Vector2 p, Vector2 h)
        {
            var q = Abs(p) - h;
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + Vector2.Max(q, Vector2.zero).magnitude;
        }

        static float SdRoundBox(Vector2 p, Vector2 h, float r)
        {
            var q = Abs(p) - h + Vector2.one * r;
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + Vector2.Max(q, Vector2.zero).magnitude - r;
        }

        static float SdHeart(Vector2 p)
        {
            p.x = Mathf.Abs(p.x);
            if (p.y + p.x > 1f)
                return Vector2.Distance(p, new Vector2(0.25f, 0.75f)) - 0.353553f;
            float da = (p - new Vector2(0f, 1f)).sqrMagnitude;
            var m = p - Vector2.one * (0.5f * Mathf.Max(p.x + p.y, 0f));
            return Mathf.Sqrt(Mathf.Min(da, m.sqrMagnitude)) * Mathf.Sign(p.x - p.y);
        }

        static float SdTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var e0 = b - a; var e1 = c - b; var e2 = a - c;
            var v0 = p - a; var v1 = p - b; var v2 = p - c;
            var pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            var pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            var pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var d = Min2(new Vector2(pq0.sqrMagnitude, s * (v0.x * e0.y - v0.y * e0.x)),
                    Min2(new Vector2(pq1.sqrMagnitude, s * (v1.x * e1.y - v1.y * e1.x)),
                         new Vector2(pq2.sqrMagnitude, s * (v2.x * e2.y - v2.y * e2.x))));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        static Vector2 Rot(Vector2 p, float a)
        {
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }

        static Vector2 Abs(Vector2 p) => new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
        static Vector2 Min2(Vector2 a, Vector2 b) => new Vector2(Mathf.Min(a.x, b.x), a.y < b.y ? a.y : b.y);

        static Color Rgb(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

        static Color Over(Color dst, Color src)
        {
            float a = src.a + dst.a * (1f - src.a);
            if (a < 1e-4f) return new Color(0, 0, 0, 0);
            float inv = 1f - src.a;
            return new Color(
                (src.r * src.a + dst.r * dst.a * inv) / a,
                (src.g * src.a + dst.g * dst.a * inv) / a,
                (src.b * src.a + dst.b * dst.a * inv) / a,
                a);
        }

        static Color Ink(float d, Color c, float aa = 0.0045f)
        {
            c.a *= Mathf.Clamp01(0.5f - d / aa);
            return c;
        }

        static Color Lit(Color c, Vector2 uv, float lift = 0.35f)
        {
            float k = 1f + (uv.y - uv.x) * lift;
            return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
        }

        // -------------------------------------------------------------- icons

        static Color SwordAt(Vector2 uv)
        {
            var p = uv;
            float blade = SdRoundBox(p - new Vector2(0.50f, 0.56f), new Vector2(0.030f, 0.24f), 0.02f);
            float tip = SdTri(p, new Vector2(0.50f, 0.90f), new Vector2(0.42f, 0.74f), new Vector2(0.58f, 0.74f));
            float guard = SdRoundBox(p - new Vector2(0.50f, 0.32f), new Vector2(0.15f, 0.018f), 0.012f);
            float grip = SdRoundBox(p - new Vector2(0.50f, 0.22f), new Vector2(0.026f, 0.07f), 0.012f);
            float pom = SdCircle(p - new Vector2(0.50f, 0.125f), 0.038f);

            Color metal = Color.Lerp(Rgb(0.55f, 0.72f, 0.86f), Rgb(0.95f, 0.98f, 1f), Mathf.Clamp01((uv.y - 0.3f) * 1.4f));
            Color gold = Rgb(0.95f, 0.74f, 0.28f);
            var px = Ink(Mathf.Min(blade, tip), Lit(metal, uv, 0.45f));
            px = Over(px, Ink(guard, Lit(gold, uv, 0.2f)));
            px = Over(px, Ink(grip, Rgb(0.35f, 0.18f, 0.10f)));
            px = Over(px, Ink(pom, Lit(gold, uv, 0.3f)));
            // Fuller down the blade.
            float fuller = SdBox(p - new Vector2(0.50f, 0.56f), new Vector2(0.006f, 0.18f));
            px = Over(px, Ink(fuller, Rgb(0.75f, 0.88f, 1f, 0.55f)));
            return px;
        }

        static Color HeartAt(Vector2 uv)
        {
            var p = (uv - new Vector2(0.50f, 0.30f)) * new Vector2(2.35f, 2.15f);
            float d = SdHeart(p);
            Color body = Color.Lerp(Rgb(0.55f, 0.04f, 0.14f), Rgb(1f, 0.32f, 0.42f), Mathf.Clamp01(uv.y * 1.1f));
            var px = Ink(d, Lit(body, uv, 0.4f), 0.012f);
            float gloss = SdCircle(p - new Vector2(-0.28f, 0.72f), 0.16f);
            px = Over(px, Ink(Mathf.Max(gloss, d), Rgb(1f, 0.85f, 0.88f, 0.45f), 0.02f));
            return px;
        }

        static Color BoltAt(Vector2 uv)
        {
            float a = SdTri(uv, new Vector2(0.62f, 0.90f), new Vector2(0.30f, 0.46f), new Vector2(0.55f, 0.50f));
            float b = SdTri(uv, new Vector2(0.38f, 0.10f), new Vector2(0.72f, 0.54f), new Vector2(0.46f, 0.48f));
            float d = Mathf.Min(a, b);
            Color col = Color.Lerp(Rgb(1f, 0.55f, 0.05f), Rgb(1f, 0.95f, 0.55f), uv.y);
            return Ink(d, Lit(col, uv, 0.25f));
        }

        static Color ShieldAt(Vector2 uv)
        {
            float top = SdCircle(uv - new Vector2(0.50f, 0.60f), 0.30f);
            float point = SdTri(uv, new Vector2(0.50f, 0.10f), new Vector2(0.18f, 0.58f), new Vector2(0.82f, 0.58f));
            float d = Mathf.Min(top, point);
            // Clip the circle so it doesn't balloon past the shoulders.
            d = Mathf.Max(d, SdBox(uv - new Vector2(0.50f, 0.55f), new Vector2(0.32f, 0.48f)));
            Color body = Color.Lerp(Rgb(0.10f, 0.28f, 0.62f), Rgb(0.35f, 0.72f, 1f), uv.y);
            var px = Ink(d, Lit(body, uv, 0.35f));
            float crossV = Mathf.Max(SdBox(uv - new Vector2(0.50f, 0.52f), new Vector2(0.028f, 0.16f)), d);
            float crossH = Mathf.Max(SdBox(uv - new Vector2(0.50f, 0.56f), new Vector2(0.12f, 0.026f)), d);
            px = Over(px, Ink(crossV, Rgb(0.95f, 0.86f, 0.45f)));
            px = Over(px, Ink(crossH, Rgb(0.95f, 0.86f, 0.45f)));
            float rim = Mathf.Abs(d + 0.02f) - 0.008f;
            px = Over(px, Ink(rim, Rgb(0.85f, 0.92f, 1f, 0.8f)));
            return px;
        }

        static Color GemAt(Vector2 uv)
        {
            var g = Rot(uv - new Vector2(0.50f, 0.48f), Mathf.PI * 0.25f);
            float d = SdBox(g, new Vector2(0.16f, 0.20f));
            Color body = Color.Lerp(Rgb(0.10f, 0.75f, 0.62f), Rgb(0.75f, 1f, 0.9f), Mathf.Clamp01(0.2f + uv.y));
            var px = Ink(d, Lit(body, uv, 0.3f));
            px = Over(px, Ink(Mathf.Max(Mathf.Abs(g.y) - 0.007f, d), Rgb(1f, 1f, 1f, 0.4f)));
            px = Over(px, Ink(Mathf.Max(Mathf.Abs(g.x) - 0.007f, d), Rgb(1f, 1f, 1f, 0.28f)));
            float spec = SdCircle(g - new Vector2(-0.05f, 0.06f), 0.035f);
            px = Over(px, Ink(Mathf.Max(spec, d), Rgb(1f, 1f, 1f, 0.7f), 0.01f));
            return px;
        }

        static Color ChestAt(Vector2 uv)
        {
            float body = SdRoundBox(uv - new Vector2(0.50f, 0.38f), new Vector2(0.30f, 0.16f), 0.03f);
            float lid = SdRoundBox(Rot(uv - new Vector2(0.50f, 0.58f), -0.06f), new Vector2(0.30f, 0.11f), 0.035f);
            Color wood = Rgb(0.45f, 0.24f, 0.10f);
            Color woodL = Rgb(0.62f, 0.36f, 0.16f);
            var px = Ink(body, Lit(Color.Lerp(wood, woodL, uv.y), uv, 0.2f));
            px = Over(px, Ink(lid, Lit(woodL, uv, 0.25f)));
            float band = Mathf.Min(
                SdBox(uv - new Vector2(0.50f, 0.40f), new Vector2(0.30f, 0.018f)),
                SdBox(uv - new Vector2(0.32f, 0.46f), new Vector2(0.02f, 0.20f)));
            band = Mathf.Min(band, SdBox(uv - new Vector2(0.68f, 0.46f), new Vector2(0.02f, 0.20f)));
            px = Over(px, Ink(band, Rgb(0.95f, 0.76f, 0.28f)));
            float clasp = SdRoundBox(uv - new Vector2(0.50f, 0.46f), new Vector2(0.045f, 0.055f), 0.015f);
            px = Over(px, Ink(clasp, Rgb(0.98f, 0.86f, 0.4f)));
            px = Over(px, Ink(SdCircle(uv - new Vector2(0.50f, 0.44f), 0.018f), Rgb(0.25f, 0.12f, 0.05f)));
            return px;
        }

        static Color CardAt(Vector2 uv)
        {
            float aa = 0.0035f;
            float plate = SdRoundBox(uv - new Vector2(0.5f, 0.5f), new Vector2(0.46f, 0.47f), 0.045f);
            Color bg = Color.Lerp(Rgb(0.07f, 0.04f, 0.14f), Rgb(0.28f, 0.10f, 0.42f), Mathf.Clamp01(uv.y * 1.05f));
            float vig = Mathf.Clamp01(1f - Vector2.Distance(uv, new Vector2(0.5f, 0.58f)) * 1.15f);
            bg *= Mathf.Lerp(0.55f, 1f, vig);
            var px = Ink(plate, bg, aa);

            float frame = Mathf.Abs(SdRoundBox(uv - new Vector2(0.5f, 0.5f), new Vector2(0.40f, 0.425f), 0.035f)) - 0.007f;
            px = Over(px, Ink(frame, Rgb(0.93f, 0.75f, 0.34f), aa));
            float hair = Mathf.Abs(SdRoundBox(uv - new Vector2(0.5f, 0.5f), new Vector2(0.375f, 0.40f), 0.03f)) - 0.0025f;
            px = Over(px, Ink(hair, Rgb(1f, 0.94f, 0.75f, 0.7f), aa));

            var g = Rot(uv - new Vector2(0.5f, 0.58f), 0.15f);
            float gem = SdBox(g, new Vector2(0.105f, 0.15f));
            Color gemCol = Color.Lerp(Rgb(0.15f, 0.45f, 0.95f), Rgb(0.75f, 0.95f, 1f), Mathf.Clamp01(g.y * 3f + 0.5f));
            px = Over(px, Ink(gem, gemCol, aa));
            px = Over(px, Ink(Mathf.Max(Mathf.Abs(g.y) - 0.004f, gem), Rgb(1, 1, 1, 0.45f), aa));
            px = Over(px, Ink(Mathf.Max(Mathf.Abs(g.x * 0.6f) - 0.004f, gem), Rgb(1, 1, 1, 0.28f), aa));
            px = Over(px, Ink(Mathf.Max(SdCircle(g - new Vector2(-0.03f, 0.05f), 0.03f), gem), Rgb(1, 1, 1, 0.75f), 0.008f));

            // Orbiting chips so the foil has bright pixels to catch.
            Vector2[] chips =
            {
                new Vector2(0.28f, 0.72f), new Vector2(0.72f, 0.70f),
                new Vector2(0.24f, 0.42f), new Vector2(0.76f, 0.40f),
                new Vector2(0.38f, 0.30f), new Vector2(0.62f, 0.28f)
            };
            for (int i = 0; i < chips.Length; i++)
            {
                float star = SdBox(Rot(uv - chips[i], 0.6f + i), new Vector2(0.012f, 0.012f));
                px = Over(px, Ink(Mathf.Max(star, plate), Rgb(1f, 0.9f, 0.55f), aa));
            }

            float name = SdRoundBox(uv - new Vector2(0.5f, 0.16f), new Vector2(0.26f, 0.035f), 0.016f);
            px = Over(px, Ink(name, Rgb(0.04f, 0.03f, 0.07f, 0.9f), aa));
            // Three pips on the nameplate, standing in for a title.
            for (int i = -1; i <= 1; i++)
            {
                float pip = SdRoundBox(uv - new Vector2(0.5f + i * 0.07f, 0.16f), new Vector2(0.02f, 0.006f), 0.004f);
                px = Over(px, Ink(pip, Rgb(0.95f, 0.82f, 0.45f), aa));
            }
            return px;
        }

        static Color RingAt(Vector2 uv)
        {
            float d = SdRoundBox(uv - new Vector2(0.5f, 0.5f), new Vector2(0.40f, 0.44f), 0.05f);
            float stroke = Mathf.Abs(d) - 0.012f;
            return Ink(stroke, Rgb(0.95f, 0.80f, 0.42f), 0.0035f);
        }

        static Color BannerAt(Vector2 uv)
        {
            float plate = SdRoundBox(uv - new Vector2(0.5f, 0.5f), new Vector2(0.48f, 0.38f), 0.12f);
            float stripe = Mathf.Repeat(uv.x * 10f + uv.y * 2f, 1f);
            Color a = Rgb(0.45f, 0.05f, 0.12f);
            Color b = Rgb(0.18f, 0.03f, 0.08f);
            var px = Ink(plate, stripe < 0.5f ? a : b, 0.01f);
            float rim = Mathf.Abs(plate + 0.02f) - 0.012f;
            px = Over(px, Ink(rim, Rgb(1f, 0.35f, 0.45f), 0.01f));
            px = Over(px, AlertWord(uv));
            return px;
        }

        static Color AlertWord(Vector2 uv)
        {
            const string word = "ALERT";
            // 5x7 glyphs, 1 column of gap. Cell is square in pixels on a 640x160 banner.
            const int gw = 5, gh = 7, gap = 1;
            int cols = word.Length * (gw + gap) - gap;
            const float cellX = 0.022f;
            float cellY = cellX * (640f / 160f);
            float originX = 0.5f - cols * cellX * 0.5f;
            float originY = 0.5f + gh * cellY * 0.5f;
            int col = Mathf.FloorToInt((uv.x - originX) / cellX);
            int row = Mathf.FloorToInt((originY - uv.y) / cellY);
            if (col < 0 || row < 0 || row >= gh) return Color.clear;
            int gi = col / (gw + gap);
            int lx = col % (gw + gap);
            if (gi < 0 || gi >= word.Length || lx >= gw) return Color.clear;
            if (!On(word[gi], lx, row)) return Color.clear;
            return Rgb(1f, 0.92f, 0.9f);
        }

        static bool On(char c, int x, int y)
        {
            // 7 rows, top to bottom, 5 bits stored in the low bits... use strings, left is x=0.
            string[] rows = Rows(c);
            if (rows == null || y < 0 || y >= rows.Length) return false;
            return rows[y][x] == '1';
        }

        static string[] Rows(char c)
        {
            switch (c)
            {
                case 'A': return new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" };
                case 'L': return new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" };
                case 'E': return new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" };
                case 'R': return new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" };
                case 'T': return new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" };
                default: return null;
            }
        }
    }
}
