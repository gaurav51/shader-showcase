using System.Collections.Generic;
using UnityEngine;

namespace Aeon
{
    /// <summary>Low-poly models built in code. Colour alpha: 0 matte, 0.25 leaf, 0.5 facade with windows, 1 light.</summary>
    public class MeshKit
    {
        readonly List<Vector3> _v = new(), _n = new(); readonly List<Color> _c = new(); readonly List<Vector2> _uv = new(); readonly List<int> _t = new();
        public Color color = Color.white; public Vector2 uv; System.Random _rng = new(3);
        public MeshKit Paint(float r, float g, float b, float a = 0f) { color = new Color(r, g, b, a); return this; }
        float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        public MeshKit Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            foreach (var p in new[] { a, b, c }) { _t.Add(_v.Count); _v.Add(p); _n.Add(n); _c.Add(color); _uv.Add(uv); }
            return this;
        }
        public MeshKit Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Tri(a, b, c).Tri(a, c, d);

        /// <summary>Tapered prism from a to b.</summary>
        public MeshKit Tube(Vector3 a, Vector3 b, float ra, float rb, int sides, bool cap = true, float turn = 0f)
        {
            Vector3 d = (b - a).normalized, s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, u = Vector3.Cross(s, d);
            Vector3 P(Vector3 o, float r, int i) { float k = (i + turn) * Mathf.PI * 2f / sides; return o + (s * Mathf.Cos(k) + u * Mathf.Sin(k)) * r; }
            for (int i = 0; i < sides; i++)
            {
                if (rb > 0.0001f) Quad(P(a, ra, i), P(b, rb, i), P(b, rb, i + 1), P(a, ra, i + 1)); else Tri(P(a, ra, i), b, P(a, ra, i + 1));
                if (cap && rb > 0.0001f) Tri(b, P(b, rb, i + 1), P(b, rb, i));
            }
            return this;
        }
        public MeshKit Box(Vector3 lo, Vector3 hi)
        {
            Vector3 P(int i) => new((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z);
            return Quad(P(0), P(2), P(3), P(1)).Quad(P(5), P(7), P(6), P(4)).Quad(P(4), P(6), P(2), P(0)).Quad(P(1), P(3), P(7), P(5)).Quad(P(2), P(6), P(7), P(3)).Quad(P(0), P(1), P(5), P(4));
        }
        public MeshKit Block(float x, float z, float w, float d, float y0, float y1) => Box(new(x - w / 2, y0, z - d / 2), new(x + w / 2, y1, z + d / 2));
        public MeshKit Roof(float w, float d, float y0, float y1)
        {
            Vector3 a = new(-w / 2, y0, -d / 2), b = new(w / 2, y0, -d / 2), c = new(w / 2, y0, d / 2), e = new(-w / 2, y0, d / 2), f = new(0, y1, -d / 2), g = new(0, y1, d / 2);
            return Quad(a, e, g, f).Quad(b, f, g, c).Tri(a, f, b).Tri(c, g, e);
        }
        public MeshKit Blob(Vector3 o, Vector3 r, float rough, int split = 0)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3> { new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1) };
            int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            for (int s = 0; s < split; s++)
            {
                var mid = new Dictionary<(int, int), int>(); var g = new List<int>();
                int M(int a, int b) { var k = (Mathf.Min(a, b), Mathf.Max(a, b)); if (!mid.TryGetValue(k, out int m)) { m = v.Count; v.Add(((v[a].normalized + v[b].normalized) / 2f).normalized); mid[k] = m; } return m; }
                for (int i = 0; i < f.Length; i += 3) { int a = f[i], b = f[i + 1], c = f[i + 2], x = M(a, b), y = M(b, c), z = M(c, a); g.AddRange(new[] { a, x, z, b, y, x, c, z, y, x, y, z }); }
                f = g.ToArray();
            }
            var p = new Vector3[v.Count]; for (int i = 0; i < p.Length; i++) p[i] = o + Vector3.Scale(v[i].normalized * R(1f - rough, 1f + rough), r);
            for (int i = 0; i < f.Length; i += 3) Tri(p[f[i]], p[f[i + 1]], p[f[i + 2]]);
            return this;
        }
        public Mesh Done(string name)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.DontSave }; m.SetVertices(_v); m.SetNormals(_n); m.SetColors(_c); m.SetUVs(0, _uv); m.SetTriangles(_t, 0); return m;
        }
    }

    public static class AeonMeshes
    {
        static Vector3 V(float x, float y, float z) => new(x, y, z);

        static MeshKit Fronds(MeshKit k, float y, int n, float len, float drop, float wide)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + 0.3f * (i % 2); Vector3 d = V(Mathf.Cos(a), 0, Mathf.Sin(a)), s = V(-d.z, 0, d.x) * wide;
                Vector3 o = V(0, y, 0), m = o + d * len * 0.55f + Vector3.up * len * 0.28f, e = o + d * len - Vector3.up * drop;
                k.Tri(o, m + s, m).Tri(o, m, m - s).Tri(m + s, e, m).Tri(m, e, m - s);
            }
            return k;
        }

        public static Mesh Cycad() => Fronds(Fronds(new MeshKit().Paint(0.20f, 0.13f, 0.08f).Tube(V(0, -0.05f, 0), V(0.02f, 0.45f, 0), 0.075f, 0.05f, 5).Paint(0.16f, 0.36f, 0.08f, 0.25f), 0.44f, 7, 0.55f, 0.22f, 0.09f).Paint(0.28f, 0.46f, 0.12f, 0.25f), 0.47f, 5, 0.34f, -0.12f, 0.06f).Done("Cycad");
        public static Mesh Giant() => Fronds(Fronds(new MeshKit().Paint(0.27f, 0.18f, 0.11f).Tube(V(0, -0.05f, 0), V(0.05f, 0.92f, 0.02f), 0.05f, 0.028f, 5).Paint(0.10f, 0.30f, 0.10f, 0.25f), 0.90f, 9, 0.40f, 0.20f, 0.06f).Paint(0.20f, 0.42f, 0.13f, 0.25f), 0.95f, 6, 0.27f, -0.05f, 0.05f).Done("Giant");
        public static Mesh Conifer() => new MeshKit().Paint(0.20f, 0.13f, 0.09f).Tube(V(0, -0.05f, 0), V(0, 0.25f, 0), 0.035f, 0.03f, 4, false).Paint(0.055f, 0.17f, 0.10f, 0.25f).Tube(V(0, 0.16f, 0), V(0, 0.58f, 0), 0.24f, 0f, 6).Paint(0.075f, 0.21f, 0.12f, 0.25f).Tube(V(0, 0.38f, 0), V(0, 0.80f, 0), 0.18f, 0f, 6, false, 0.5f).Paint(0.10f, 0.26f, 0.14f, 0.25f).Tube(V(0, 0.60f, 0), V(0, 1f, 0), 0.12f, 0f, 6).Done("Conifer");
        public static Mesh Broadleaf() => new MeshKit().Paint(0.24f, 0.16f, 0.10f).Tube(V(0, -0.05f, 0), V(0.02f, 0.45f, 0), 0.05f, 0.03f, 5, false).Paint(0.20f, 0.33f, 0.09f, 0.25f).Blob(V(0, 0.62f, 0), V(0.32f, 0.30f, 0.32f), 0.12f).Paint(0.27f, 0.41f, 0.11f, 0.25f).Blob(V(0.17f, 0.80f, 0.08f), V(0.20f, 0.19f, 0.20f), 0.12f).Paint(0.16f, 0.28f, 0.08f, 0.25f).Blob(V(-0.18f, 0.56f, -0.12f), V(0.20f, 0.18f, 0.20f), 0.12f).Done("Broadleaf");
        public static Mesh Reef()
        {
            var k = new MeshKit();
            for (int i = 0; i < 6; i++) { float a = i * 1.05f, r = i == 0 ? 0f : 0.2f; k.Paint(0.75f - 0.1f * i, 0.28f + 0.07f * i, 0.36f + 0.05f * i).Tube(V(Mathf.Cos(a) * r * 0.4f, -0.1f, Mathf.Sin(a) * r * 0.4f), V(Mathf.Cos(a) * r, 0.5f + 0.12f * (i % 3), Mathf.Sin(a) * r), 0.05f, 0.075f, 5); }
            return k.Paint(0.4f, 1.1f, 0.9f, 1f).Blob(V(0, 0.60f, 0), Vector3.one * 0.05f, 0f).Done("Reef");
        }
        public static Mesh Shard() => new MeshKit().Paint(0.05f, 0.04f, 0.05f).Tube(V(0, -0.2f, 0), V(0.12f, 1f, 0.05f), 0.20f, 0f, 5).Tube(V(0.16f, -0.2f, 0.1f), V(0.42f, 0.55f, 0.22f), 0.12f, 0f, 5).Tube(V(-0.14f, -0.2f, -0.05f), V(-0.34f, 0.65f, -0.18f), 0.13f, 0f, 4).Done("Shard");
        public static Mesh Arch()
        {
            var k = new MeshKit().Paint(0.62f, 0.33f, 0.17f); Vector3 P(int i) { float a = Mathf.PI * i / 7f; return V(-Mathf.Cos(a) * 0.55f, Mathf.Sin(a) * 0.85f - 0.08f, 0.06f * Mathf.Sin(a * 3f)); }
            for (int i = 0; i < 7; i++) k.Tube(P(i), P(i + 1), 0.17f - 0.022f * Mathf.Min(i, 6 - i), 0.17f - 0.022f * Mathf.Min(i + 1, 5 - i < 0 ? 0 : 5 - i), 6, false, i * 0.2f);
            return k.Done("Arch");
        }
        public static Mesh Hut() => new MeshKit().Paint(0.38f, 0.28f, 0.18f).Tube(V(0, -0.1f, 0), V(0, 0.30f, 0), 0.30f, 0.28f, 8, false).Paint(0.52f, 0.41f, 0.20f).Tube(V(0, 0.26f, 0), V(0, 0.80f, 0), 0.42f, 0f, 8).Paint(1.9f, 0.85f, 0.25f, 1f).Box(V(-0.07f, 0, 0.26f), V(0.07f, 0.19f, 0.31f)).Done("Hut");
        public static Mesh House() => new MeshKit().Paint(0.72f, 0.66f, 0.56f).Block(0, 0, 0.56f, 0.76f, -0.1f, 0.46f).Paint(0.52f, 0.20f, 0.12f).Roof(0.68f, 0.86f, 0.44f, 0.86f).Paint(0.34f, 0.28f, 0.25f).Block(0.14f, 0.18f, 0.10f, 0.10f, 0.6f, 0.98f)
            .Paint(1.7f, 0.95f, 0.36f, 1f).Box(V(-0.285f, 0.18f, -0.18f), V(-0.275f, 0.32f, -0.06f)).Box(V(0.275f, 0.18f, 0.06f), V(0.285f, 0.32f, 0.18f)).Box(V(-0.06f, 0.18f, 0.375f), V(0.06f, 0.32f, 0.385f)).Done("House");
        public static Mesh Keep()
        {
            var k = new MeshKit().Paint(0.50f, 0.47f, 0.43f).Block(0, 0, 0.46f, 0.46f, -0.1f, 0.74f);
            for (int i = 0; i < 4; i++) { float x = (i & 1) * 0.5f - 0.25f, z = (i >> 1) * 0.5f - 0.25f; k.Paint(0.45f, 0.42f, 0.39f).Tube(V(x, -0.1f, z), V(x, 0.86f, z), 0.11f, 0.10f, 8).Paint(0.18f, 0.23f, 0.36f).Tube(V(x, 0.84f, z), V(x, 1.16f, z), 0.14f, 0f, 8, false); }
            k.Paint(0.45f, 0.42f, 0.39f).Tube(V(0, 0.7f, 0), V(0, 1.15f, 0), 0.14f, 0.13f, 8).Paint(0.18f, 0.23f, 0.36f).Tube(V(0, 1.13f, 0), V(0, 1.6f, 0), 0.17f, 0f, 8, false).Paint(1.8f, 1.0f, 0.4f, 1f);
            for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0, i * 90, 0); Vector3 d = q * V(0, 0, 0.233f), s = q * V(0.03f, 0, 0); k.Quad(d - s + V(0, 0.4f, 0), d - s + V(0, 0.54f, 0), d + s + V(0, 0.54f, 0), d + s + V(0, 0.4f, 0)); }
            return k.Done("Keep");
        }
        public static Mesh Mill()
        {
            var k = new MeshKit().Paint(0.76f, 0.72f, 0.64f).Tube(V(0, -0.1f, 0), V(0, 0.80f, 0), 0.24f, 0.15f, 8, false).Paint(0.36f, 0.20f, 0.14f).Tube(V(0, 0.78f, 0), V(0, 1.06f, 0), 0.19f, 0f, 8).Paint(0.86f, 0.80f, 0.68f);
            k.uv = new Vector2(0, 1);
            for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2f; Vector3 d = V(Mathf.Cos(a), Mathf.Sin(a), 0), s = V(-d.y, d.x, 0) * 0.09f, o = V(0, 0.86f, 0.24f); k.Quad(o + d * 0.06f, o + d * 0.62f, o + d * 0.62f + s, o + d * 0.06f + s); }
            return k.Done("Mill");
        }
        public static Mesh Tower(int kind)
        {
            var k = new MeshKit().Paint(0.36f, 0.38f, 0.42f, 0.5f);
            if (kind == 0) k.Block(0, 0, 1, 1, 0, 0.62f).Block(0, 0, 0.74f, 0.74f, 0.62f, 0.86f).Block(0, 0, 0.46f, 0.46f, 0.86f, 1f).Paint(0.3f, 0.3f, 0.32f).Tube(V(0, 1f, 0), V(0, 1.14f, 0), 0.05f, 0f, 4).Paint(2f, 0.2f, 0.12f, 1f).Blob(V(0, 1.14f, 0), V(0.035f, 0.007f, 0.035f), 0f);
            else if (kind == 1) k.Paint(0.46f, 0.40f, 0.35f, 0.5f).Block(0, 0, 1, 0.62f, 0, 0.94f).Block(0.12f, 0, 0.56f, 0.9f, 0, 0.72f).Paint(0.24f, 0.24f, 0.25f).Block(-0.2f, 0, 0.3f, 0.3f, 0.94f, 1f);
            else k.Paint(0.27f, 0.33f, 0.40f, 0.5f).Block(-0.14f, -0.1f, 0.7f, 0.76f, 0, 1f).Block(0.28f, 0.2f, 0.44f, 0.56f, 0, 0.7f);
            return k.Done("Tower" + kind);
        }
        public static Mesh Spire()
        {
            var k = new MeshKit(); const int n = 12;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n, b = (i + 1f) / n; float R(float t) => 0.30f * Mathf.Pow(1f - t, 0.7f) + 0.035f + 0.10f * Mathf.Exp(-Mathf.Pow((t - 0.62f) * 9f, 2f));
                k.Paint(0.62f, 0.70f, 0.78f).Tube(V(0, a - 0.02f, 0), V(0, b - 0.02f, 0), R(a), R(b), 7, false, i * 0.16f);
                if (i % 3 == 1) k.Paint(0.15f, 1.1f, 1.7f, 1f).Tube(V(0, a - 0.012f, 0), V(0, a - 0.003f, 0), R(a) + 0.05f, R(a) + 0.05f, 14);
            }
            return k.Paint(0.7f, 1.3f, 2f, 1f).Tube(V(0, 0.98f, 0), V(0, 1.18f, 0), 0.03f, 0f, 5).Done("Spire");
        }
        public static Mesh Halo()
        {
            var k = new MeshKit(); const int n = 28; Vector3 P(float i, float r, float y) { float a = i * Mathf.PI * 2f / n; return V(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            for (int i = 0; i < n; i++) k.Paint(0.5f, 0.58f, 0.66f).Quad(P(i, 1f, 0.05f), P(i, 0.86f, 0.05f), P(i + 1, 0.86f, 0.05f), P(i + 1, 1f, 0.05f)).Quad(P(i, 0.86f, 0f), P(i, 1f, 0f), P(i + 1, 1f, 0f), P(i + 1, 0.86f, 0f)).Paint(0.2f, 1.2f, 1.6f, 1f).Quad(P(i, 1f, 0f), P(i, 1f, 0.05f), P(i + 1, 1f, 0.05f), P(i + 1, 1f, 0f));
            return k.Done("Halo");
        }

        static MeshKit Legs(MeshKit k, float x, float z0, float z1, float top, float r)
        {
            for (int i = 0; i < 4; i++) { float lx = (i & 1) == 0 ? -x : x, lz = (i & 2) == 0 ? z0 : z1; k.uv = new Vector2((i == 1 || i == 2) ? 0.5f : 0f, 1f); k.Tube(V(lx, 0f, lz), V(lx, top * 0.6f, lz), r * 0.85f, r, 5); k.uv = Vector2.zero; k.Tube(V(lx, top * 0.55f, lz), V(lx * 0.8f, top, lz), r, r * 1.2f, 5); }
            return k;
        }
        public static Mesh Sauropod()
        {
            var k = Legs(new MeshKit().Paint(0.34f, 0.33f, 0.24f), 0.13f, -0.24f, 0.24f, 0.42f, 0.065f).Paint(0.40f, 0.38f, 0.27f).Blob(V(0, 0.52f, 0), V(0.21f, 0.20f, 0.42f), 0.04f, 1);
            Vector3[] n = { V(0, 0.56f, 0.30f), V(0, 0.80f, 0.55f), V(0, 1.08f, 0.72f), V(0, 1.30f, 0.84f) }, t = { V(0, 0.52f, -0.32f), V(0, 0.44f, -0.62f), V(0, 0.30f, -0.94f), V(0.05f, 0.24f, -1.25f) };
            for (int i = 0; i < 3; i++) { k.Tube(n[i], n[i + 1], 0.12f - 0.03f * i, 0.09f - 0.03f * i + 0.01f, 6, false); k.Tube(t[i], t[i + 1], 0.12f - 0.04f * i, Mathf.Max(0.08f - 0.04f * i, 0f), 6, false); }
            return k.Blob(V(0, 1.33f, 0.92f), V(0.055f, 0.05f, 0.11f), 0f).Done("Sauropod");
        }
        public static Mesh Mammoth() => Legs(new MeshKit().Paint(0.24f, 0.14f, 0.09f), 0.15f, -0.22f, 0.20f, 0.36f, 0.075f).Paint(0.29f, 0.17f, 0.10f).Blob(V(0, 0.55f, 0), V(0.25f, 0.27f, 0.38f), 0.08f, 1).Blob(V(0, 0.78f, 0.36f), V(0.17f, 0.20f, 0.17f), 0.05f)
            .Tube(V(0, 0.72f, 0.50f), V(0, 0.36f, 0.62f), 0.06f, 0.04f, 5, false).Tube(V(0, 0.38f, 0.61f), V(0, 0.18f, 0.55f), 0.04f, 0.025f, 5).Paint(0.86f, 0.80f, 0.66f)
            .Tube(V(0.09f, 0.60f, 0.50f), V(0.17f, 0.42f, 0.74f), 0.03f, 0.022f, 5, false).Tube(V(0.17f, 0.42f, 0.74f), V(0.10f, 0.56f, 0.90f), 0.022f, 0f, 5).Tube(V(-0.09f, 0.60f, 0.50f), V(-0.17f, 0.42f, 0.74f), 0.03f, 0.022f, 5, false).Tube(V(-0.17f, 0.42f, 0.74f), V(-0.10f, 0.56f, 0.90f), 0.022f, 0f, 5).Done("Mammoth");
        public static Mesh Deer() => Legs(new MeshKit().Paint(0.38f, 0.23f, 0.13f), 0.07f, -0.16f, 0.16f, 0.36f, 0.026f).Paint(0.46f, 0.28f, 0.16f).Blob(V(0, 0.46f, 0), V(0.11f, 0.12f, 0.26f), 0.04f).Tube(V(0, 0.50f, 0.18f), V(0, 0.76f, 0.30f), 0.06f, 0.04f, 5, false).Blob(V(0, 0.80f, 0.36f), V(0.045f, 0.045f, 0.09f), 0f).Paint(0.30f, 0.22f, 0.14f).Tube(V(0.02f, 0.83f, 0.32f), V(0.13f, 1.05f, 0.28f), 0.012f, 0f, 3).Tube(V(-0.02f, 0.83f, 0.32f), V(-0.13f, 1.05f, 0.28f), 0.012f, 0f, 3).Done("Deer");
        public static Mesh Bird() => new MeshKit().Paint(0.9f, 0.9f, 0.88f).Tri(V(0, 0, 0.18f), V(0, 0, -0.16f), V(0.55f, 0.05f, -0.08f)).Tri(V(0, 0, 0.18f), V(-0.55f, 0.05f, -0.08f), V(0, 0, -0.16f)).Tri(V(0, 0.03f, 0.3f), V(0.05f, 0, -0.25f), V(-0.05f, 0, -0.25f)).Done("Bird");
        public static Mesh Whale() => new MeshKit().Paint(0.10f, 0.16f, 0.22f).Blob(V(0, 0, 0), V(0.20f, 0.18f, 0.55f), 0.03f, 1).Tube(V(0, 0, -0.42f), V(0, 0.06f, -0.85f), 0.11f, 0.03f, 6, false).Tri(V(0, 0.06f, -0.78f), V(0.24f, 0.10f, -1.0f), V(0, 0.07f, -0.92f)).Tri(V(0, 0.06f, -0.78f), V(0, 0.07f, -0.92f), V(-0.24f, 0.10f, -1.0f)).Paint(0.7f, 0.74f, 0.76f).Blob(V(0, -0.07f, 0.06f), V(0.16f, 0.13f, 0.44f), 0.03f).Done("Whale");
        public static Mesh Boat() => new MeshKit().Paint(0.34f, 0.20f, 0.12f).Tube(V(0, 0.02f, -0.32f), V(0, 0.02f, 0.14f), 0.11f, 0.12f, 6).Tube(V(0, 0.02f, 0.14f), V(0, 0.08f, 0.40f), 0.12f, 0f, 6, false).Tube(V(0, 0, 0), V(0, 0.80f, 0), 0.015f, 0.01f, 4, false).Paint(0.92f, 0.86f, 0.74f).Tri(V(0, 0.76f, 0.01f), V(0, 0.18f, -0.34f), V(0.10f, 0.18f, 0.02f)).Tri(V(0, 0.70f, 0.03f), V(0.05f, 0.16f, 0.05f), V(0, 0.16f, 0.34f)).Done("Boat");
        public static Mesh Car() => new MeshKit().Paint(1f, 1f, 1f, 1f).Block(0, 0, 0.5f, 1f, 0, 0.4f).Done("Car");
        public static Mesh Ship() => new MeshKit().Paint(0.55f, 0.62f, 0.70f).Tube(V(0, 0, -0.4f), V(0, 0, 0.1f), 0.10f, 0.14f, 6).Tube(V(0, 0, 0.1f), V(0, 0, 0.6f), 0.14f, 0f, 6, false).Paint(0.3f, 1.3f, 2f, 1f).Tube(V(0, 0, -0.46f), V(0, 0, -0.38f), 0.07f, 0.09f, 6).Done("Ship");
        public static Mesh Cloud()
        {
            var k = new MeshKit().Paint(1, 1, 1); Vector3 squash = V(0.62f, 0.30f, 0.44f);
            foreach (Vector4 b in new Vector4[] { new(0, 0.02f, 0, 1f), new(0.52f, -0.05f, 0.08f, 0.74f), new(-0.50f, -0.04f, -0.06f, 0.78f), new(0.20f, 0.16f, -0.10f, 0.66f), new(-0.20f, 0.13f, 0.12f, 0.62f), new(0.90f, -0.09f, 0f, 0.46f), new(-0.88f, -0.08f, 0.04f, 0.5f), new(0.1f, -0.04f, 0.34f, 0.6f) }) k.Blob(b, squash * b.w, 0f, 2);
            Mesh m = k.Done("Cloud"); Vector3[] v = m.vertices, n = m.normals; for (int i = 0; i < v.Length; i++) { v[i].y = Mathf.Max(v[i].y, -0.10f + 0.3f * v[i].y); n[i] = V(v[i].x * 0.7f, v[i].y * 3f + 0.1f, v[i].z).normalized; }
            m.vertices = v; m.normals = n; return m;     // soft normals: vapour, not stone
        }
        public static Mesh Rocket() => new MeshKit().Paint(0.85f, 0.87f, 0.9f).Tube(V(0, 0.1f, 0), V(0, 1.1f, 0), 0.13f, 0.12f, 10).Tube(V(0, 1.1f, 0), V(0, 1.6f, 0), 0.12f, 0f, 10, false).Paint(0.7f, 0.2f, 0.14f).Tri(V(0.1f, 0.45f, 0), V(0.34f, 0f, 0), V(0.1f, 0.1f, 0)).Tri(V(-0.1f, 0.45f, 0), V(-0.1f, 0.1f, 0), V(-0.34f, 0f, 0)).Tri(V(0, 0.45f, 0.1f), V(0, 0.1f, 0.1f), V(0, 0f, 0.34f)).Tri(V(0, 0.45f, -0.1f), V(0, 0f, -0.34f), V(0, 0.1f, -0.1f)).Paint(0.4f, 1.2f, 1.8f, 1f).Tube(V(0, 1.0f, 0), V(0, 1.05f, 0), 0.127f, 0.126f, 10, false).Done("Rocket");
        public static Mesh Quad() { var m = new Mesh { hideFlags = HideFlags.DontSave, vertices = new[] { V(-1, -1, 0), V(-1, 1, 0), V(1, 1, 0), V(1, -1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; return m; }

        public static Mesh Disc(int n)
        {
            // A square grid pressed into a circle, so the rim is clean.
            var v = new Vector3[(n + 1) * (n + 1)]; var t = new int[n * n * 6];
            for (int j = 0, k = 0; j <= n; j++) for (int i = 0; i <= n; i++, k++)
                { float x = i * 2f / n - 1f, y = j * 2f / n - 1f; v[k] = V(x * Mathf.Sqrt(1f - y * y / 2f), 0, y * Mathf.Sqrt(1f - x * x / 2f)) * AeonWorld.Radius; }
            for (int j = 0, k = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = i + j * (n + 1); t[k++] = a; t[k++] = a + n + 1; t[k++] = a + 1; t[k++] = a + 1; t[k++] = a + n + 1; t[k++] = a + n + 2; }
            var m = new Mesh { name = "Disc", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, triangles = t }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 60f); return m;
        }
        public static Mesh Rim(int n, int rows)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rows; j++) for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; v.Add(V(Mathf.Cos(a), 0, Mathf.Sin(a)) * AeonWorld.Radius); uv.Add(new Vector2(0.5f - 0.5f * Mathf.Cos(a), j == 0 ? 0f : Mathf.Pow(j / (float)rows, 1.3f))); }
            for (int j = 0; j < rows; j++) for (int i = 0; i < n; i++) { int a = i + j * (n + 1); t.AddRange(new[] { a, a + 1, a + n + 1, a + 1, a + n + 2, a + n + 1 }); }
            var m = new Mesh { name = "Rim", hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 60f); return m;
        }
    }
}
