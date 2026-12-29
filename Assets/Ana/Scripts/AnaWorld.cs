using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Ana
{
    /// <summary>
    /// The four-dimensional world on the CPU: the same ground as AnaWorld.hlsl, plus everything you can bump into.
    /// Ground positions are Vector3(x, ana, z). Height is a separate number, because the ground itself has three dimensions.
    /// </summary>
    public static class AnaWorld
    {
        public const int N = 128, Cells = 16;
        public const float TreeCell = 11f, TowerHeight = 34f, TowerRun = 70f, TowerRadius = 7f, BridgeHalf = 36f, BridgeRadius = 2.4f;

        public static readonly Vector4 Lake = new(40, 150, 190, 0);
        public static readonly Vector4 Tower = new(-60, 20, 95, 3);
        public static readonly Vector4 Vault = new(55, 0, 70, 3);
        public static readonly Vector4 Bridge = new(40, 108, 190, 2.7f);

        // Level ground: x, ana, z, half length along ana
        public static readonly Vector4[] Pads =
        {
            new(0, 0, 0, 0), new(0, 0, 38, 0), new(55, 0, 70, 8), new(-60, 20, 95, 80), new(-70, -75, 30, 26),
        };

        static Vector4[] _noise;
        static readonly Matrix4x4 Rot = Rows(new(0, 0.80f, 0.60f), new(-0.80f, 0.36f, -0.48f), new(-0.60f, -0.48f, 0.64f));

        static Matrix4x4 Rows(Vector3 a, Vector3 b, Vector3 c)
        {
            var m = Matrix4x4.identity; m.SetRow(0, a); m.SetRow(1, b); m.SetRow(2, c); return m;
        }

        // ---- noise volume: value and gradient of smooth lattice noise that tiles every 16 cells ----

        public static Texture3D MakeNoise()
        {
            var rng = new System.Random(4);
            var lattice = new float[Cells * Cells * Cells];
            for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)rng.NextDouble() * 2f - 1f;
            float At(int x, int y, int z) => lattice[(x & 15) + (y & 15) * Cells + (z & 15) * Cells * Cells];

            _noise = new Vector4[N * N * N];
            Parallel.For(0, N, z =>
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        Vector3 p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * Cells / N;
                        int ix = (int)p.x, iy = (int)p.y, iz = (int)p.z;
                        Vector3 f = p - new Vector3(ix, iy, iz);
                        Vector3 u = new(Ease(f.x), Ease(f.y), Ease(f.z)), du = new(Slope(f.x), Slope(f.y), Slope(f.z));
                        float a = At(ix, iy, iz), b = At(ix + 1, iy, iz), c = At(ix, iy + 1, iz), d = At(ix + 1, iy + 1, iz);
                        float e = At(ix, iy, iz + 1), g = At(ix + 1, iy, iz + 1), h = At(ix, iy + 1, iz + 1), k = At(ix + 1, iy + 1, iz + 1);
                        float k1 = b - a, k2 = c - a, k3 = e - a, k4 = a - b - c + d, k5 = a - c - e + h, k6 = a - b - e + g, k7 = -a + b + c - d + e - g - h + k;
                        _noise[x + N * (y + N * z)] = new Vector4(
                            a + k1 * u.x + k2 * u.y + k3 * u.z + k4 * u.x * u.y + k5 * u.y * u.z + k6 * u.z * u.x + k7 * u.x * u.y * u.z,
                            du.x * (k1 + k4 * u.y + k6 * u.z + k7 * u.y * u.z),
                            du.y * (k2 + k5 * u.z + k4 * u.x + k7 * u.z * u.x),
                            du.z * (k3 + k6 * u.x + k5 * u.y + k7 * u.x * u.y));
                    }
            });
            return Volume(N, _noise, TextureWrapMode.Repeat, FilterMode.Trilinear);
        }

        static float Ease(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Slope(float t) => 30f * t * t * (t * (t - 2f) + 1f);

        static Texture3D Volume(int n, Vector4[] data, TextureWrapMode wrap, FilterMode filter)
        {
            var half = new ushort[data.Length * 4];
            Parallel.For(0, data.Length, i => { for (int c = 0; c < 4; c++) half[i * 4 + c] = Mathf.FloatToHalf(data[i][c]); });
            var t = new Texture3D(n, n, n, TextureFormat.RGBAHalf, false) { wrapMode = wrap, filterMode = filter, hideFlags = HideFlags.DontSave };
            t.SetPixelData(half, 0);
            t.Apply(false, true);
            return t;
        }

        static Vector4 Noise(Vector3 p)
        {
            p = p * ((float)N / Cells) - Vector3.one * 0.5f;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            Vector4 T(int i, int j, int k) => _noise[((x + i) & 127) + N * (((y + j) & 127) + N * ((z + k) & 127))];
            Vector4 L(int j, int k) => Vector4.LerpUnclamped(T(0, j, k), T(1, j, k), fx);
            return Vector4.LerpUnclamped(Vector4.LerpUnclamped(L(0, 0), L(1, 0), fy), Vector4.LerpUnclamped(L(0, 1), L(1, 1), fy), fz);
        }

        public static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        // ---- ground ----

        static Vector3 Mask(Vector3 q)
        {
            float D = new Vector3(q.x, Mathf.Max(Mathf.Abs(q.y - 40f) - 110f, 0f), q.z - 80f).magnitude, m = Smooth(100f, 300f, D);
            Vector3 v = new(5f + 85f * m, 4f, 5f + 24f * m);
            foreach (Vector4 pad in Pads)
            {
                Vector3 e = q - (Vector3)pad; e.y = Mathf.Max(Mathf.Abs(e.y) - pad.w, 0f);
                float s = Smooth(34f, 13f, e.magnitude);
                v *= 1f - s; v.z += 3f * s;
            }
            float r = (q - (Vector3)Lake).magnitude, s1 = Smooth(100f, 72f, r);
            v *= 1f - s1; v.z += 2.5f * s1;
            v.z = Mathf.Lerp(v.z, -9f, Smooth(68f, 50f, r));
            v.z = Mathf.Lerp(v.z, 2.6f, Smooth(21f, 12f, r));
            return v;
        }

        public static float Ground(Vector3 q, int octaves = 8)
        {
            Vector3 p = q / 130f, d = Vector3.zero; float a = 0f, b = 1f;
            for (int i = 0; i < octaves; i++)
            {
                Vector4 n = Noise(p);
                d += new Vector3(n.y, n.z, n.w) * 0.7f; a += b * n.x / (1f + Vector3.Dot(d, d)); b *= 0.5f;
                p = 2f * Rot.MultiplyVector(p);
            }
            Vector3 m = Mask(q);
            return m.x * a + m.y * Noise(q / 47f + Vector3.one * 5.3f).x + m.z;
        }

        public static float TowerTop(Vector3 q, float margin = 0f)
        {
            float x = q.x - Tower.x, z = q.z - Tower.z;
            return x * x + z * z < (TowerRadius + margin) * (TowerRadius + margin) ? Tower.w + TowerHeight * Mathf.Clamp01(1f - Mathf.Abs(q.y - Tower.y) / TowerRun) : -99f;
        }

        /// <summary>What you stand on: ground, tower or bridge.</summary>
        public static float Floor(Vector3 q)
        {
            float g = Mathf.Max(Ground(q), TowerTop(q)), x = q.x - Bridge.x, z = q.z - Bridge.z;
            return x * x + z * z < BridgeRadius * BridgeRadius && Mathf.Abs(q.y - Bridge.y) < BridgeHalf ? Mathf.Max(g, Bridge.w) : g;
        }

        /// <summary>True inside the dome's wall. The wall has an end along ana, which is the only way past it.</summary>
        public static bool InWall(Vector3 q, float height)
        {
            float r = new Vector3(q.x - Vault.x, height + 0.9f - Vault.w, q.z - Vault.z).magnitude;
            return Mathf.Abs(r - 9f) < 1.5f && Mathf.Abs(q.y - Vault.y) < 5.5f;
        }

        public static Texture3D MakeTrees()
        {
            const int n = 64;
            var data = new Vector4[n * n * n];
            Parallel.For(-n / 2, n / 2, z =>
            {
                var rng = new System.Random(z * 7919 + 13);
                float R() => (float)rng.NextDouble();
                for (int y = -n / 2; y < n / 2; y++)
                    for (int x = -n / 2; x < n / 2; x++)
                    {
                        Vector3 jitter = new(R() * 5f - 2.5f, R() * 5f - 2.5f, R() * 5f - 2.5f);
                        float luck = R();
                        Vector3 q = (new Vector3(x, y, z) + Vector3.one * 0.5f) * TreeCell + jitter;
                        float h = -99f;
                        if (luck < 0.50f + 1.1f * Noise(q / 38f).x && !Reserved(q))
                        {
                            h = Ground(q);
                            float slope = Mathf.Max(Mathf.Abs(Ground(q + Vector3.right) - h), Mathf.Max(Mathf.Abs(Ground(q + Vector3.up) - h), Mathf.Abs(Ground(q + Vector3.forward) - h)));
                            if (h < 0.9f || h > 38f || slope > 0.55f) h = -99f;
                        }
                        data[(x & 63) + n * ((y & 63) + n * (z & 63))] = new Vector4(jitter.x, jitter.y, jitter.z, h);
                    }
            });
            return Volume(n, data, TextureWrapMode.Repeat, FilterMode.Point);
        }

        static bool Reserved(Vector3 q)
        {
            foreach (Vector4 pad in Pads)
            {
                Vector3 e = q - (Vector3)pad; e.y = Mathf.Max(Mathf.Abs(e.y) - pad.w, 0f);
                if (e.magnitude < 15f) return true;
            }
            Vector3 b = q - (Vector3)Bridge; b.y = Mathf.Max(Mathf.Abs(b.y) - BridgeHalf - 6f, 0f);
            return b.magnitude < 9f;
        }

        // ---- the six regular polytopes, as the directions of their cells ----

        /// <summary>first normal, count, inradius / circumradius, folded (1 when all signs of the listed normals are cells too)</summary>
        public static readonly Vector4[] PolytopeInfo = new Vector4[6];

        public static Vector4[] MakeNormals()
        {
            var all = new List<Vector4>();
            float phi = (1f + Mathf.Sqrt(5f)) / 2f, r5 = Mathf.Sqrt(5f);
            int start = 0;
            void Close(int id, float ratio, bool folded)
            {
                for (int i = start; i < all.Count; i++) all[i] = all[i].normalized;
                PolytopeInfo[id] = new Vector4(start, all.Count - start, ratio, folded ? 1 : 0);
                start = all.Count;
            }
            void Permute(float a, float b, float c, float d, bool evenOnly)
            {
                float[] v = { a, b, c, d };
                for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) for (int k = 0; k < 4; k++)
                        {
                            if (i == j || j == k || i == k) continue;
                            int l = 6 - i - j - k, swaps = (i > j ? 1 : 0) + (i > k ? 1 : 0) + (i > l ? 1 : 0) + (j > k ? 1 : 0) + (j > l ? 1 : 0) + (k > l ? 1 : 0);
                            if (evenOnly && swaps % 2 == 1) continue;
                            var n = new Vector4(v[i], v[j], v[k], v[l]);
                            if (all.FindIndex(start, o => (o - n).sqrMagnitude < 1e-6f) < 0) all.Add(n);
                        }
            }
            all.Add(new(1, 1, 1, -1 / r5)); all.Add(new(1, -1, -1, -1 / r5)); all.Add(new(-1, 1, -1, -1 / r5)); all.Add(new(-1, -1, 1, -1 / r5)); all.Add(new(0, 0, 0, 1));
            Close(0, 0.25f, false);                                       // 5-cell
            Permute(1, 0, 0, 0, false); Close(1, 0.5f, true);             // tesseract
            all.Add(Vector4.one); Close(2, 0.5f, true);                   // 16-cell
            Permute(1, 0, 0, 0, false); all.Add(Vector4.one * 0.5f); Close(3, Mathf.Sqrt(0.5f), true);   // 24-cell
            float round = phi * phi / Mathf.Sqrt(8f);
            Permute(2, 0, 0, 0, false); all.Add(Vector4.one); Permute(phi, 1, 1 / phi, 0, true); Close(4, round, true);   // 120-cell
            float p2 = phi * phi;
            Permute(0, 0, 2, 2, false); Permute(1, 1, 1, r5, false); Permute(1 / p2, phi, phi, phi, false); Permute(1 / phi, 1 / phi, 1 / phi, p2, false);
            Permute(0, 1 / p2, 1, p2, true); Permute(0, 1 / phi, phi, r5, true); Permute(1 / phi, 1, phi, 2, true);
            Close(5, round, true);                                        // 600-cell
            return all.ToArray();
        }

        /// <summary>Hands the world to the shader. Called every frame, because the editor drops these when it reloads the shader.</summary>
        public static void Bind(Material m, Texture noise, Texture trees, Vector4[] normals)
        {
            m.SetTexture("_Noise", noise);
            m.SetTexture("_Trees", trees);
            m.SetVectorArray("_Normals", normals);
            m.SetVectorArray("_ShapeInfo", PolytopeInfo);
            m.SetVectorArray("_Pads", Pads);
            m.SetVector("_Lake", Lake); m.SetVector("_Tower", Tower); m.SetVector("_Vault", Vault); m.SetVector("_Bridge", Bridge);
            m.SetVector("_TowerSize", new Vector4(TowerHeight, TowerRun, TowerRadius, BridgeHalf));
        }
    }
}
