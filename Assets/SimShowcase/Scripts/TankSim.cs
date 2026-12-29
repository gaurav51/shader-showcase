using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// A ray-traced tank of water with jelly ducks in it. Physics in Tank.compute, picture in
    /// TankTrace.shader. The laws of nature change every so often, or when you press Space.
    /// </summary>
    public class TankSim : Sim
    {
        // GRID, FINE and REST must match TankCommon.hlsl and Tank.compute
        static readonly Vector3Int Grid = new Vector3Int(128, 64, 64);
        const int Fine = 2, PerCell = 4, Count = 512 * 1024;
        const int W = 1920, H = 1080, PhotonW = 1152, PhotonH = 768, CausticW = 576, CausticH = 384;
        const float CellsPerUnit = 16f, Substep = 0.12f, StepsPerSecond = 230f, LawSeconds = 17f;

        [StructLayout(LayoutKind.Sequential)]
        struct Particle { public Vector4 x, v, c0, c1, c2, f0, f1, f2; }

        struct Law { public string name; public Vector3 gravity; public float slosh, spin, gather, jet; }

        static readonly Law[] Laws =
        {
            new Law { name = "Rough sea", gravity = new Vector3(0f, -0.075f, 0f), slosh = 0.013f },
            new Law { name = "Maelstrom", gravity = new Vector3(0f, -0.075f, 0f), spin = 1.4f },
            new Law { name = "No gravity", gather = 1f },
            new Law { name = "Fountain", gravity = new Vector3(0f, -0.075f, 0f), jet = 0.32f },
        };

        readonly GraphicsBuffer _particles, _momentum, _nodes, _amounts, _photons;
        readonly RenderTexture _image;
        RenderTexture _volA, _volB, _caustic, _causticB;
        readonly Material _trace;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Tank" };
        readonly int _p2g, _grid, _g2p, _splat, _softX, _softY, _softZ, _causticsK, _develop;
        Law _now = Laws[0];
        int _law;
        float _lawAge, _owed, _clock;

        public TankSim(ComputeShader cs, Material trace) : base(cs)
        {
            _trace = trace;
            title = "The Impossible Aquarium"; subtitle = Laws[0].name;
            notes = "Water and jelly simulated together from 524,288 particles, then ray traced: real refraction, and caustics cast by the moving surface itself. The laws of physics change every 17 seconds. Space: change them now.";
            _p2g = cs.FindKernel("P2G"); _grid = cs.FindKernel("Grid"); _g2p = cs.FindKernel("G2P"); _splat = cs.FindKernel("Splat");
            _softX = cs.FindKernel("SoftenX"); _softY = cs.FindKernel("SoftenY"); _softZ = cs.FindKernel("SoftenZ");
            _causticsK = cs.FindKernel("Caustics"); _develop = cs.FindKernel("Develop");

            int nodes = Grid.x * Grid.y * Grid.z, voxels = nodes * Fine * Fine * Fine;
            _particles = Buffer(Count, 128);
            _momentum = Buffer(nodes * 4, 4, true);
            _nodes = Buffer(nodes, 16);
            _amounts = Buffer(voxels * 4, 4, true);
            _photons = Buffer(CausticW * CausticH * 3, 4);
            _particles.SetData(Fill());
            _volA = Volume(); _volB = Volume();
            _caustic = Tex(CausticW, CausticH, GraphicsFormat.R16G16B16A16_SFloat);
            _causticB = Tex(CausticW, CausticH, GraphicsFormat.R16G16B16A16_SFloat);
            _image = Tex(W, H, GraphicsFormat.R16G16B16A16_SFloat);
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;

        static GraphicsBuffer Buffer(int count, int stride, bool zero = false)
        {
            var b = new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, stride);
            if (zero) b.SetData(new int[count * stride / 4]);
            return b;
        }

        static RenderTexture Volume()
        {
            var t = new RenderTexture(Grid.x * Fine, Grid.y * Fine, 0, GraphicsFormat.R16G16B16A16_SFloat)
            {
                dimension = TextureDimension.Tex3D, volumeDepth = Grid.z * Fine, enableRandomWrite = true,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            t.Create();
            return t;
        }

        // ------------------------------------------------------------------ starting arrangement

        static float Ball(Vector3 p, Vector3 centre, Vector3 radii)
        {
            p -= centre;
            return new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z).magnitude - 1f;
        }

        /// <summary>A rubber duck about 20 cells long facing +x. False outside it; otherwise its hue and paint.</summary>
        static bool Duck(Vector3 p, float body, out float hue, out float paint)
        {
            hue = body; paint = 0f;
            var head = new Vector3(5.2f, 7.4f, 0f);
            if (Ball(p, head + new Vector3(3.6f, 2.0f, 2.6f), Vector3.one * 1.45f) < 0f || Ball(p, head + new Vector3(3.6f, 2.0f, -2.6f), Vector3.one * 1.45f) < 0f) paint = 1f;
            if (Ball(p, head, Vector3.one * 5.0f) < 0f) return true;
            if (Ball(p, head + new Vector3(5.6f, -0.9f, 0f), new Vector3(3.4f, 1.8f, 2.6f)) < 0f) { hue = 0.055f; paint = 0f; return true; }
            if (Ball(p, Vector3.zero, new Vector3(9.4f, 5.6f, 6.6f)) < 0f) { paint = 0f; return true; }
            if (Ball(p, new Vector3(4.2f, 3.8f, 0f), new Vector3(4.8f, 4.2f, 4.6f)) < 0f) { paint = 0f; return true; }      // a strong neck
            return Ball(p, new Vector3(-8.4f, 3.6f, 0f), new Vector3(3.4f, 2.6f, 2.6f)) < 0f;
        }

        static Particle[] Fill()
        {
            var all = new Particle[Count];
            var rnd = new System.Random(5);
            float R() => (float)rnd.NextDouble();
            int n = 0;
            void Add(Vector3 at, float jelly, float hue, float paint, float mass) => all[n++] = new Particle
            {
                x = new Vector4(at.x, at.y, at.z, jelly), v = new Vector4(0f, 0f, 0f, PerCell),
                c0 = new Vector4(0f, 0f, 0f, paint), c1 = new Vector4(0f, 0f, 0f, hue), c2 = new Vector4(0f, 0f, 0f, mass),
                f0 = new Vector4(1f, 0f, 0f, 0f), f1 = new Vector4(0f, 1f, 0f, 0f), f2 = new Vector4(0f, 0f, 1f, 0f),
            };
            // four of a cell's eight corners, a little shaken: even, but not a crystal. Jelly gets all eight, so it cannot tear.
            IEnumerable<Vector3> Cell(int x, int y, int z, bool all8 = false)
            {
                for (int k = 0; k < 8; k++)
                {
                    int a = k & 1, b = k >> 1 & 1, c = k >> 2;
                    if (all8 || ((a + b + c + x + y + z) & 1) == 0)
                        yield return new Vector3(x + a * 0.5f + 0.25f + (R() - 0.5f) * 0.2f, y + b * 0.5f + 0.25f + (R() - 0.5f) * 0.2f, z + c * 0.5f + 0.25f + (R() - 0.5f) * 0.2f);
                }
            }

            var ducks = new (Vector3 at, float yaw, float hue)[]
            {
                (new Vector3(84f, 26f, 20f), 20f, 0.135f), (new Vector3(108f, 38f, 44f), 200f, 0.93f), (new Vector3(80f, 48f, 44f), -60f, 0.42f),
            };
            foreach (var d in ducks)
            {
                var turn = Quaternion.Euler(0f, d.yaw, 0f);
                for (int z = -14; z < 14; z++)
                    for (int y = -8; y < 14; y++)
                        for (int x = -14; x < 16; x++)
                            foreach (var c in Cell(x, y, z, true))
                                if (Duck(c, d.hue, out float hue, out float paint)) Add(d.at + turn * c, 1f, hue, paint, 0.225f);
            }

            // everything left is water, stacked against one end and about to fall
            for (int x = 3; x < Grid.x - 4; x++)
                for (int y = 3; y < 48; y++)
                    for (int z = 3; z < Grid.z - 4; z++)
                        foreach (var c in Cell(x, y, z))
                        {
                            if (n == Count) return all;
                            Add(c, 0f, 0f, 0f, 1f);
                        }
            throw new System.InvalidOperationException("The tank is too small for the water.");   // unused particles would sit in a corner
        }

        // ------------------------------------------------------------------ stepping

        static Vector3 ToCells(Vector3 world) => world * CellsPerUnit + (Vector3)Grid * 0.5f;

        protected override void Advance(in SimInput i)
        {
            _lawAge += i.dt;
            if (i.next || _lawAge > LawSeconds) { _law = (_law + 1) % Laws.Length; _lawAge = 0f; subtitle = Laws[_law].name; }
            float blend = 1f - Mathf.Exp(-i.dt * 2.5f);
            _now.gravity = Vector3.Lerp(_now.gravity, Laws[_law].gravity, blend);
            _now.slosh = Mathf.Lerp(_now.slosh, Laws[_law].slosh, blend);
            _now.spin = Mathf.Lerp(_now.spin, Laws[_law].spin, blend);
            _now.gather = Mathf.Lerp(_now.gather, Laws[_law].gather, blend);
            _now.jet = Mathf.Lerp(_now.jet, Laws[_law].jet, blend);

            // the pointer's ray in cells, and how far it swept across the middle of the tank
            Vector3 mid = (Vector3)Grid * 0.5f, ro = ToCells(i.ray.origin), rd = i.ray.direction;
            Vector3 right = i.view.inverse.GetColumn(0), up = i.view.inverse.GetColumn(1);
            float reach = Vector3.Dot(mid - ro, rd);
            var sweep = (right * (i.delta.x / i.proj.m00) + up * (i.delta.y / i.proj.m11)) * (2f * reach);
            Vector3 grab = Vector3.Max(ro + rd * reach, new Vector3(14f, 12f, 14f));
            grab = Vector3.Min(grab, new Vector3(Grid.x - 14f, 46f, Grid.z - 14f));

            _owed = Mathf.Min(_owed + i.dt * StepsPerSecond, 8f);
            int steps = (int)_owed;
            _owed -= steps;
            cs.SetInt("_Count", Count);
            cs.SetFloat("_Step", Substep);
            cs.SetFloat("_Spin", _now.spin);
            cs.SetFloat("_Gather", _now.gather);
            cs.SetFloat("_Jet", _now.jet);
            cs.SetVector("_RayO", ro);
            cs.SetVector("_RayD", rd);
            cs.SetVector("_Grab", grab);
            cs.SetVector("_Push", Vector3.ClampMagnitude(sweep / (Substep * Mathf.Max(steps, 1)), 3f));
            foreach (int k in new[] { _p2g, _grid, _g2p })
            {
                cs.SetBuffer(k, "_Particles", _particles);
                cs.SetBuffer(k, "_Momentum", _momentum);
                cs.SetBuffer(k, "_Nodes", _nodes);
            }
            for (int k = 0; k < steps; k++)
            {
                _clock += Substep;
                // rocking at the tank's own rhythm, which is what builds a wave
                cs.SetVector("_Gravity", _now.gravity + new Vector3(Mathf.Sin(_clock * 0.028f), 0f, 0.35f * Mathf.Sin(_clock * 0.052f)) * _now.slosh);
                Run(_p2g, Count);
                Run(_grid, Grid.x, Grid.y, Grid.z);
                Run(_g2p, Count);
                cs.SetFloat("_Burst", 0f);
            }

            Pour();
            Light();
            Trace(i);
        }

        void Pour()
        {
            cs.SetBuffer(_splat, "_Particles", _particles);
            cs.SetBuffer(_splat, "_Amounts", _amounts);
            Run(_splat, Count);
            cs.SetBuffer(_softX, "_Amounts", _amounts);
            cs.SetBuffer(_softZ, "_Amounts", _amounts);
            foreach (int k in new[] { _softX, _softY, _softZ })
            {
                cs.SetTexture(k, "_VolumeIn", _volA);
                cs.SetTexture(k, "_VolumeOut", _volB);
                Run(k, Grid.x * Fine, Grid.y * Fine, Grid.z * Fine);
                Swap(ref _volA, ref _volB);
            }
        }

        void Light()
        {
            cs.SetInts("_PhotonSize", PhotonW, PhotonH);
            cs.SetInts("_CausticSize", CausticW, CausticH);
            _cmd.Clear();
            _cmd.SetBufferData(_photons, NoPhotons);
            Graphics.ExecuteCommandBuffer(_cmd);
            cs.SetTexture(_causticsK, "_Volume", _volA);
            cs.SetBuffer(_causticsK, "_Photons", _photons);
            Run(_causticsK, PhotonW, PhotonH);
            cs.SetBuffer(_develop, "_Photons", _photons);
            cs.SetTexture(_develop, "_CausticIn", _caustic);
            cs.SetTexture(_develop, "_CausticOut", _causticB);
            Run(_develop, CausticW, CausticH);
            Swap(ref _caustic, ref _causticB);
        }

        static readonly uint[] NoPhotons = new uint[CausticW * CausticH * 3];

        void Trace(in SimInput i)
        {
            var eye = i.view.inverse;
            _trace.SetVector("_EyeO", ToCells(eye.GetColumn(3)));
            _trace.SetVector("_EyeX", (Vector3)eye.GetColumn(0) / i.proj.m00);
            _trace.SetVector("_EyeY", (Vector3)eye.GetColumn(1) / i.proj.m11);
            _trace.SetVector("_EyeZ", -(Vector3)eye.GetColumn(2));
            _trace.SetFloat("_Seed", time * 60f % 64f);
            _trace.SetTexture("_Volume", _volA);
            _trace.SetTexture("_Caustics", _caustic);
            _cmd.Clear();
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _trace, 0, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        public override void Dispose()
        {
            Free(_volA, _volB, _caustic, _causticB, _image);
            foreach (var b in new[] { _particles, _momentum, _nodes, _amounts, _photons }) b.Dispose();
            _cmd.Dispose();
        }
    }
}
