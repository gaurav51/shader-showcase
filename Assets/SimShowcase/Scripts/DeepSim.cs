using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// A shoal of 131,072 fish that nobody leads, with sharks hunting it and whales passing by. The
    /// fish live in Deep.compute, the sea is drawn by Deep.shader. The mood changes every so often,
    /// or when you press Space.
    /// </summary>
    public class DeepSim : Sim
    {
        // FishCount, Schools, BeastCount and Sea must match Deep.compute and DeepCommon.hlsl
        const int W = 1920, H = 1080, FishCount = 131072, Schools = 5, BeastCount = 6, Sharks = 4, Kelp = 900, KelpSteps = 24;
        static readonly Vector3Int Sea = new Vector3Int(128, 48, 128);
        const float CellsPerUnit = 8f, Middle = 22f, MoodSeconds = 24f;

        static readonly string[] Moods = { "Morning on the reef", "The bait ball", "Living light" };

        [StructLayout(LayoutKind.Sequential)]
        struct Beast { public Vector4 place, speed, look; }

        readonly GraphicsBuffer _shoal, _tally, _smallBody, _bigBody, _smallTris, _bigTris, _beastBuffer;
        readonly RenderTexture _crowd, _bed, _ripple, _behind, _image;
        readonly Material _mat;
        readonly MaterialPropertyBlock _small = new MaterialPropertyBlock(), _big = new MaterialPropertyBlock();
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Deep" };
        readonly int _count, _average, _swim, _waves;
        readonly Beast[] _beasts = new Beast[BeastCount];
        readonly Vector4[] _goals = new Vector4[Schools], _hunters = new Vector4[BeastCount];
        int _mood;
        float _moodAge, _day = 1f, _swirl, _bait;
        Vector3 _baitAt;

        public DeepSim(ComputeShader cs, Material mat) : base(cs)
        {
            _mat = mat;
            title = "The Deep"; subtitle = Moods[0];
            notes = "131,072 fish and no leader. Each one only matches its neighbours, stays in company and flees what hunts it; the streams, the wheels and the flashes of silver come from that. Move: scare them. Hold: feed them. Let go: scatter. Space: next mood.";
            _count = cs.FindKernel("Count"); _average = cs.FindKernel("Average"); _swim = cs.FindKernel("Swim"); _waves = cs.FindKernel("Waves");
            _shoal = new GraphicsBuffer(GraphicsBuffer.Target.Structured, FishCount, 32);
            _tally = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Sea.x * Sea.y * Sea.z * 4, 4);
            _tally.SetData(new int[Sea.x * Sea.y * Sea.z * 4]);
            _beastBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, BeastCount, 48);
            Body(6, 6, out _smallBody, out _smallTris);
            Body(26, 18, out _bigBody, out _bigTris);

            const GraphicsFormat half = GraphicsFormat.R16G16B16A16_SFloat;
            _crowd = new RenderTexture(Sea.x, Sea.y, 0, half)
            {
                dimension = TextureDimension.Tex3D, volumeDepth = Sea.z, enableRandomWrite = true,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            _crowd.Create();
            _bed = Tex(1024, 1024, half); _bed.wrapMode = TextureWrapMode.Repeat;
            _ripple = Tex(256, 256, half); _ripple.wrapMode = TextureWrapMode.Repeat;
            _image = Tex(W, H, half);
            _behind = new RenderTexture(W, H, 32, half) { hideFlags = HideFlags.HideAndDontSave };
            _behind.Create();

            int bed = cs.FindKernel("Seabed"), init = cs.FindKernel("Init");
            cs.SetTexture(bed, "_BedOut", _bed);
            Run(bed, 1024, 1024);
            cs.SetBuffer(init, "_Shoal", _shoal);
            Run(init, FishCount);

            for (int k = 0; k < BeastCount; k++)
            {
                bool whale = k >= Sharks;
                _beasts[k] = new Beast
                {
                    place = whale ? new Vector4(10f - 26f * (k - Sharks), 33f - 4f * (k - Sharks), 96f, k == Sharks ? 46f : 21f) : new Vector4(20f + 28f * k, 16f, 24f + 70f * (k & 1), 8.5f + 1.2f * k),
                    speed = new Vector4(5f, 0f, 1f, k), look = new Vector4(whale ? 1f : 0f, 0f, 0f, 0f),
                };
            }
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(3f, 8.2f);
        public override float Stay => 74f;

        /// <summary>
        /// A fish one unit long facing +x: rings around an oval body, then fins. Two float4 per vertex:
        /// place and whether it is fin, then the normal.
        /// </summary>
        static void Body(int rings, int around, out GraphicsBuffer verts, out GraphicsBuffer tris)
        {
            var v = new List<Vector4>();
            var t = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                float s = Mathf.Pow(r / (rings - 1f), 1.5f), x = 0.5f - s * 0.86f;
                float tall = 0.128f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(s * 0.95f, 0.62f))), 0.85f) + (r == 0 ? 0.0005f : 0.008f);
                float wide = tall * Mathf.Lerp(0.80f, 0.42f, s);
                for (int a = 0; a < around; a++)
                {
                    float w = a * 2f * Mathf.PI / around, c = Mathf.Cos(w), n = Mathf.Sin(w);
                    v.Add(new Vector4(x, tall * c, wide * n, 0f));
                    v.Add(new Vector3((0.36f - s) * 0.5f, c / tall * 0.1f, n / wide * 0.1f).normalized);
                    if (r == 0) continue;
                    int i = r * around + a, j = r * around + (a + 1) % around;
                    t.AddRange(new[] { i - around, i, j, i - around, j, j - around });
                }
            }
            // a swept blade: both edges curve from the root (front, back) to the tip
            void Fin(Vector3 front, Vector3 tip, Vector3 back, Vector3 normal)
            {
                int steps = rings > 8 ? 9 : 1, n = v.Count / 2;
                Vector3 mid = (front + tip) * 0.5f, bulge = (mid - (back + tip) * 0.5f) * 0.45f;
                for (int k = 0; k <= steps; k++)
                {
                    float u = k / (float)steps, w = 4f * u * (1f - u);
                    foreach (var c in new[] { Vector3.Lerp(front, tip, u) + bulge * w, Vector3.Lerp(back, tip, u) + bulge * w * 0.7f })
                    {
                        v.Add(new Vector4(c.x, c.y, c.z, 1f));
                        v.Add(normal);
                    }
                    if (k > 0) { int j = n + k * 2; t.AddRange(new[] { j - 2, j, j - 1, j - 1, j, j + 1 }); }
                }
            }
            var side = Vector3.forward;
            Fin(new Vector3(-0.32f, 0.01f, 0f), new Vector3(-0.54f, 0.16f, 0f), new Vector3(-0.41f, -0.01f, 0f), side);
            Fin(new Vector3(-0.32f, -0.01f, 0f), new Vector3(-0.51f, -0.12f, 0f), new Vector3(-0.41f, 0.01f, 0f), side);
            Fin(new Vector3(0.10f, 0.09f, 0f), new Vector3(-0.07f, 0.215f, 0f), new Vector3(-0.07f, 0.08f, 0f), side);
            if (rings > 8)
                foreach (float z in new[] { -1f, 1f })
                {
                    Fin(new Vector3(0.18f, -0.045f, z * 0.05f), new Vector3(-0.05f, -0.115f, z * 0.27f), new Vector3(0.05f, -0.055f, z * 0.05f), new Vector3(0f, 0.9f, z * 0.4f).normalized);
                    Fin(new Vector3(-0.17f, -0.05f, z * 0.02f), new Vector3(-0.28f, -0.10f, z * 0.08f), new Vector3(-0.24f, -0.04f, z * 0.02f), new Vector3(0f, 0.9f, z * 0.4f).normalized);
                }
            verts = new GraphicsBuffer(GraphicsBuffer.Target.Structured, v.Count, 16);
            verts.SetData(v);
            tris = new GraphicsBuffer(GraphicsBuffer.Target.Index, t.Count, 4);
            tris.SetData(t);
        }

        static Vector3 ToCells(Vector3 world) => world * CellsPerUnit + new Vector3(Sea.x * 0.5f, Middle, Sea.z * 0.5f);

        protected override void Advance(in SimInput i)
        {
            _moodAge += i.dt;
            if (i.next || _moodAge > MoodSeconds) { _mood = (_mood + 1) % Moods.Length; _moodAge = 0f; subtitle = Moods[_mood]; }
            float blend = 1f - Mathf.Exp(-i.dt * 0.9f);
            _day = Mathf.Lerp(_day, _mood == 2 ? 0f : 1f, blend);
            _swirl = Mathf.Lerp(_swirl, _mood == 1 ? 1f : 0f, blend);
            _bait = Mathf.MoveTowards(_bait, i.hold ? 1f : 0f, i.dt * 3f);

            var c = new Vector3(Sea.x * 0.5f, 0f, Sea.z * 0.5f);
            // while the bait ball turns, everyone else keeps to the far side of it
            var behind = c - ToCells(i.view.inverse.GetColumn(3));
            float back = Mathf.Atan2(behind.z, behind.x);
            for (int s = 0; s < Schools; s++)
            {
                float a = time * (0.115f + 0.021f * s) * (s % 2 == 0 ? 1f : -1f) + s * 1.7f, r = s == 0 ? 20f : 27f + 3f * s;
                var on = c + new Vector3(Mathf.Cos(a) * r, 21f + 8f * Mathf.Sin(a * 1.7f + s), Mathf.Sin(a * 1.27f) * r);
                if (s == 0) on = Vector3.Lerp(on, c + Vector3.up * (23f + 2f * Mathf.Sin(time * 0.3f)), _swirl);
                else on = Vector3.Lerp(on, Aside(c, back + (s - 2.5f) * 0.62f, 46f, 20f + 3f * s), _swirl);
                _goals[s] = new Vector4(on.x, on.y, on.z, s == 0 ? _swirl : 0f);
            }
            Hunt(i.dt, c, back, ToCells(i.view.inverse.GetColumn(3)));

            var ro = ToCells(i.ray.origin);
            var rd = i.ray.direction;
            var at = ro + rd * Mathf.Max(4f, Vector3.Dot(c + Vector3.up * Middle - ro, rd));
            if (i.hold) _baitAt = Vector3.Max(Vector3.Min(at, new Vector3(108f, 38f, 108f)), new Vector3(20f, 10f, 20f));
            float sweep = i.dt > 0f ? i.delta.magnitude / i.dt : 0f;
            var sun = new Vector3(0.36f, 0.86f, 0.34f).normalized;

            cs.SetVector("_Eye", ToCells(i.view.inverse.GetColumn(3)));
            cs.SetVector("_RayO", ro);
            cs.SetVector("_RayD", rd);
            cs.SetVector("_Bait", new Vector4(_baitAt.x, _baitAt.y, _baitAt.z, _bait));
            cs.SetFloat("_Shy", i.hold ? 0f : Mathf.Clamp01(sweep * 1.2f));
            cs.SetFloat("_Swirl", _swirl);
            cs.SetVectorArray("_Goals", _goals);
            cs.SetVectorArray("_Hunters", _hunters);

            cs.SetBuffer(_count, "_Shoal", _shoal); cs.SetBuffer(_count, "_Tally", _tally);
            Run(_count, FishCount);
            cs.SetBuffer(_average, "_Tally", _tally); cs.SetTexture(_average, "_CrowdOut", _crowd);
            Run(_average, Sea.x, Sea.y, Sea.z);
            cs.SetBuffer(_swim, "_Shoal", _shoal); cs.SetTexture(_swim, "_Crowd", _crowd); cs.SetTexture(_swim, "_Bed", _bed);
            Run(_swim, FishCount);
            cs.SetTexture(_waves, "_RippleOut", _ripple);
            Run(_waves, 256, 256);

            var eye = i.view.inverse;
            var toWorld = Matrix4x4.TRS(new Vector3(-Sea.x * 0.5f, -Middle, -Sea.z * 0.5f) / CellsPerUnit, Quaternion.identity, Vector3.one / CellsPerUnit);
            _mat.SetVector("_EyeO", ToCells(eye.GetColumn(3)));
            _mat.SetVector("_EyeX", (Vector3)eye.GetColumn(0) / i.proj.m00);
            _mat.SetVector("_EyeY", (Vector3)eye.GetColumn(1) / i.proj.m11);
            _mat.SetVector("_EyeZ", -(Vector3)eye.GetColumn(2));
            _mat.SetMatrix("_ViewProj", GL.GetGPUProjectionMatrix(i.proj, true) * i.view * toWorld);
            _mat.SetFloat("_T", time);
            _mat.SetFloat("_Day", _day);
            _mat.SetFloat("_Seed", time * 60f % 64f);
            _mat.SetVector("_Sun", sun);
            _mat.SetTexture("_Crowd", _crowd);
            _mat.SetTexture("_Bed", _bed);
            _mat.SetTexture("_Ripple", _ripple);
            _mat.SetTexture("_Behind", _behind);
            _mat.SetBuffer("_Fishes", _shoal);
            _mat.SetBuffer("_Beasts", _beastBuffer);
            _small.SetBuffer("_Body", _smallBody);
            _big.SetBuffer("_Body", _bigBody);
            _cmd.Clear();
            _cmd.SetRenderTarget(_behind);
            _cmd.ClearRenderTarget(true, true, Color.clear);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 0, MeshTopology.Triangles, 3);
            _cmd.DrawProcedural(_smallTris, Matrix4x4.identity, _mat, 2, MeshTopology.Triangles, _smallTris.count, FishCount, _small);
            _cmd.DrawProcedural(_bigTris, Matrix4x4.identity, _mat, 3, MeshTopology.Triangles, _bigTris.count, BeastCount, _big);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 1, MeshTopology.Triangles, KelpSteps * 6, Kelp);
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 4, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        static Vector3 Aside(Vector3 c, float angle, float far, float height) => c + new Vector3(Mathf.Cos(angle) * far, height, Mathf.Sin(angle) * far);

        // sharks chase a school, overshoot and come round again; whales keep to a wide slow circle
        void Hunt(float dt, Vector3 c, float back, Vector3 eye)
        {
            for (int k = 0; k < BeastCount; k++)
            {
                var b = _beasts[k];
                Vector3 p = b.place, v = b.speed, to;
                bool whale = k >= Sharks;
                float pace;
                if (whale)
                {
                    float a = time * 0.075f + 2.2f - 0.42f * (k - Sharks);
                    to = c + new Vector3(Mathf.Cos(a) * 47f, 31f - 5f * (k - Sharks) + 3f * Mathf.Sin(time * 0.2f + k), Mathf.Sin(a) * 47f);
                    to = Vector3.Lerp(to, Aside(c, back + 0.5f * Mathf.Sin(time * 0.12f + k), 50f, 31f - 5f * (k - Sharks)), _swirl);
                    pace = Mathf.Clamp((to - p).magnitude * 0.5f, 2.5f, 7f);
                }
                else
                {
                    int prey = k < 2 || _swirl > 0.5f ? 0 : k;
                    float wide = Mathf.Lerp(25f, 13f, _swirl);
                    float w = time * 0.31f + k * 2.1f;
                    to = (Vector3)_goals[prey] + new Vector3(Mathf.Cos(w) * wide, 7f * Mathf.Sin(w * 0.83f), Mathf.Sin(w * 1.21f) * wide);
                    pace = 8.5f + 5f * Mathf.Max(0f, Mathf.Sin(time * 0.7f + k * 1.9f));
                }
                var want = (to - p).normalized * pace;
                float clear = whale ? 50f : 24f, near = (p - eye).magnitude;
                if (near < clear) want += (p - eye) / near * (pace * 1.6f * (1f - near / clear));      // room for the lens
                v = Vector3.Lerp(v, want, 1f - Mathf.Exp(-dt * (whale ? 0.5f : 1.1f)));
                p += v * dt;
                p.y = Mathf.Clamp(p.y, whale ? 22f : 9f, whale ? 38f : 40f);
                b.place = new Vector4(p.x, p.y, p.z, b.place.w);
                b.speed = new Vector4(v.x, v.y, v.z, b.speed.w + dt * (whale ? 1.3f : 2.2f + v.magnitude * 0.42f));
                _beasts[k] = b;
                _hunters[k] = new Vector4(p.x, p.y, p.z, whale ? b.place.w * 0.27f : 9.5f);
            }
            _beastBuffer.SetData(_beasts);
        }

        public override void Dispose()
        {
            Free(_crowd, _bed, _ripple, _behind, _image);
            foreach (var b in new[] { _shoal, _tally, _smallBody, _bigBody, _smallTris, _bigTris, _beastBuffer }) b.Dispose();
            _cmd.Dispose();
        }
    }
}
