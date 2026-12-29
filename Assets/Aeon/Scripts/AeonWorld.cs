using System.Threading.Tasks;
using UnityEngine;

namespace Aeon
{
    /// <summary>The island: its shape in every age, and the field that says which age each spot is in.</summary>
    public class AeonWorld
    {
        public const int Land = 512, Times = 256;
        public const float Radius = 20f, Extent = 21f, End = 12f;
        public static readonly Vector2 Town = new(6.6f, -3.6f), Peak = new(-7.5f, 6.5f);
        public const float TownRadius = 5.4f, Block = 1.4f;

        /// <summary>Sea level at each whole age. It starts as lava and ends as nothing.</summary>
        public static readonly float[] Sea = { -0.15f, -0.32f, 0.75f, 0.32f, 0.10f, -0.22f, 0f, 0f, 0f, 0.05f, 0.12f, -1.15f, -2.2f };

        static readonly Vector2[] River = { new(-5f, 4.2f), new(-2.4f, 2.2f), new(-0.6f, -1.4f), new(1f, -5f), new(-0.4f, -9f), new(1.8f, -13.5f), new(3f, -20f) };

        readonly Vector4[] _land = new Vector4[Land * Land];
        public readonly float[] time = new float[Times * Times];
        readonly float[] _motion = new float[Times * Times];
        readonly ushort[] _upload = new ushort[Times * Times * 2];
        public Texture2D landTex, timeTex;
        public int version;          // goes up whenever any time changes

        public AeonWorld()
        {
            Parallel.For(0, Land, j => { for (int i = 0; i < Land; i++) _land[i + j * Land] = Shape((i + 0.5f) / Land * 2f * Extent - Extent, (j + 0.5f) / Land * 2f * Extent - Extent); });
            landTex = new Texture2D(Land, Land, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var half = new ushort[_land.Length * 4];
            for (int i = 0; i < _land.Length; i++) for (int c = 0; c < 4; c++) half[i * 4 + c] = Mathf.FloatToHalf(_land[i][c]);
            landTex.SetPixelData(half, 0); landTex.Apply(false, true);
            timeTex = new Texture2D(Times, Times, TextureFormat.RGHalf, false, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            Upload(0f);
        }

        public void Dispose() { Object.Destroy(landTex); Object.Destroy(timeTex); }

        // ---- shape ----

        static float Noise(float x, float y) => Mathf.PerlinNoise(x + 100.3f, y + 57.7f) * 2f - 1f;
        static float Fbm(float x, float y, int n) { float a = 0f, b = 0.55f; for (int i = 0; i < n; i++) { a += b * Noise(x, y); x = x * 2.03f + 11f; y = y * 2.03f + 5f; b *= 0.5f; } return a; }
        static float Ridge(float x, float y, int n) { float a = 0f, b = 0.55f; for (int i = 0; i < n; i++) { float r = 1f - Mathf.Abs(Noise(x, y)); a += b * r * r; x = x * 2.1f + 3f; y = y * 2.1f + 8f; b *= 0.5f; } return a; }
        public static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        static float ToRiver(Vector2 p)
        {
            float best = 99f; p.x += 0.5f * Mathf.Sin(p.y * 1.1f);
            for (int i = 0; i + 1 < River.Length; i++)
            {
                Vector2 a = River[i], d = River[i + 1] - a; float k = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                best = Mathf.Min(best, (p - a - d * k).magnitude);
            }
            return best;
        }

        static Vector4 Shape(float x, float z)
        {
            var p = new Vector2(x, z); float r = p.magnitude / Radius;
            float land = Smooth(0.90f, 0.66f, r + 0.13f * Fbm(x * 0.13f, z * 0.13f, 4) * 1.6f);
            float town = Smooth(TownRadius + 0.6f, TownRadius - 0.9f, (p - Town).magnitude + 0.7f * Noise(x * 0.4f, z * 0.4f)) * Smooth(0.55f, 0.95f, ToRiver(p));
            float m = Mathf.Exp(-(p - Peak).sqrMagnitude / 17f), m2 = Mathf.Exp(-(p - new Vector2(3.5f, 11f)).sqrMagnitude / 11f);
            float ridge = Ridge(x * 0.22f, z * 0.22f, 5);
            float hills = Mathf.Max(0f, 0.30f + 0.55f * Fbm(x * 0.21f + 3f, z * 0.21f, 4));

            float old = -1.75f + land * 1.92f + land * hills * 0.9f + 4.4f * m * (0.45f + 0.75f * ridge) + 1.7f * m2 * (0.3f + ridge);
            old = Mathf.Lerp(old, 0.32f, town);
            float river = Smooth(0.62f, 0.14f, ToRiver(p)) * Smooth(1.9f, 0.9f, old);
            old = Mathf.Lerp(old, -0.30f, river);

            float young = -1.75f + land * 1.80f + land * 0.45f * Fbm(x * 0.5f, z * 0.5f, 4) + 5.6f * m * (0.2f + 1.05f * ridge) + 2.9f * m2 * ridge + land * 0.55f * ridge;
            float cone = Mathf.Max(0f, 1f - (p - Peak).magnitude / 5.2f), hole = Smooth(0.9f, 0.3f, (p - Peak).magnitude);
            float molten = -0.12f + 0.34f * Fbm(x * 0.45f, z * 0.45f, 4) + 3.0f * cone * cone + 0.8f * cone - 1.0f * hole;
            return new Vector4(molten, young, old, town);
        }

        Vector4 LandAt(float x, float z)
        {
            float u = Mathf.Clamp((x / (2f * Extent) + 0.5f) * Land - 0.5f, 0f, Land - 1.001f), v = Mathf.Clamp((z / (2f * Extent) + 0.5f) * Land - 0.5f, 0f, Land - 1.001f);
            int i = (int)u, j = (int)v; u -= i; v -= j; int k = i + j * Land;
            return Vector4.LerpUnclamped(Vector4.LerpUnclamped(_land[k], _land[k + 1], u), Vector4.LerpUnclamped(_land[k + Land], _land[k + Land + 1], u), v);
        }

        public float TownAt(float x, float z) => LandAt(x, z).w;

        /// <summary>Ground height here at age t. Mirrored by HeightOf in Aeon.hlsl.</summary>
        public float Height(float x, float z, float t)
        {
            Vector4 h = LandAt(x, z);
            float y = Mathf.Lerp(Mathf.Lerp(h.x, h.y, Smooth(0.6f, 1.8f, t)), h.z, Smooth(2.8f, 6f, t)), sand = Smooth(10.7f, 11.6f, t);
            return y * (1f - 0.28f * sand) + sand * 0.12f * Mathf.Sin(x * 1.7f + 1.3f * Mathf.Sin(z * 0.8f)) * Mathf.Clamp01(y * 2f);
        }

        public static float Water(float t) { t = Mathf.Clamp(t, 0f, 11.999f); int i = (int)t; return Mathf.Lerp(Sea[i], Sea[i + 1], Smooth(0f, 1f, t - i)); }

        // ---- time ----

        public float TimeAt(float x, float z)
        {
            float u = Mathf.Clamp((x / (2f * Extent) + 0.5f) * Times - 0.5f, 0f, Times - 1.001f), v = Mathf.Clamp((z / (2f * Extent) + 0.5f) * Times - 0.5f, 0f, Times - 1.001f);
            int i = (int)u, j = (int)v; u -= i; v -= j; int k = i + j * Times;
            float a = time[k], b = time[k + 1], c = time[k + Times], d = time[k + Times + 1];
            if (Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d)) - Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)) > 6f) return v < 0.5f ? (u < 0.5f ? a : b) : (u < 0.5f ? c : d);     // torn: see TimeAt in Aeon.hlsl
            return Mathf.LerpUnclamped(Mathf.LerpUnclamped(time[k], time[k + 1], u), Mathf.LerpUnclamped(time[k + Times], time[k + Times + 1], u), v);
        }

        /// <summary>Calls f(x, z, age) for every cell within r of a point and stores what it returns.</summary>
        public void Paint(float x, float z, float r, System.Func<float, float, float, float> f)
        {
            float cell = 2f * Extent / Times;
            int i0 = Mathf.Max(0, (int)((x - r + Extent) / cell)), i1 = Mathf.Min(Times - 1, (int)((x + r + Extent) / cell) + 1);
            int j0 = Mathf.Max(0, (int)((z - r + Extent) / cell)), j1 = Mathf.Min(Times - 1, (int)((z + r + Extent) / cell) + 1);
            Parallel.For(j0, j1 + 1, j =>
            {
                for (int i = i0; i <= i1; i++)
                {
                    int k = i + j * Times; float t = time[k], n = Mathf.Clamp(f((i + 0.5f) * cell - Extent, (j + 0.5f) * cell - Extent, t), 0f, End);
                    if (n == t) continue;
                    time[k] = n; _motion[k] = Mathf.Min(1f, _motion[k] + Mathf.Abs(n - t) * 2.2f);
                }
            });
            version++;
        }

        public void Upload(float dt)
        {
            float fade = Mathf.Exp(-dt * 2.6f);
            Parallel.For(0, Times, j =>
            {
                for (int k = j * Times; k < (j + 1) * Times; k++) { _motion[k] *= fade; _upload[k * 2] = Mathf.FloatToHalf(time[k]); _upload[k * 2 + 1] = Mathf.FloatToHalf(_motion[k]); }
            });
            timeTex.SetPixelData(_upload, 0); timeTex.Apply(false);
        }
    }
}
