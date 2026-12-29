using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>What the pointer did this step, in the simulation's own 0..1 space.</summary>
    public struct SimInput
    {
        public float dt;
        public Vector2 uv, delta;
        public bool hold, burst, next; // next: the extra key, for simulations with something to change
        public Ray ray;               // the pointer in the world
        public Matrix4x4 view, proj;  // the camera, for simulations that live in 3D
        public float focus;
    }

    /// <summary>One GPU simulation. State lives in textures or buffers and is freed by Dispose.</summary>
    public abstract class Sim : IDisposable
    {
        public string title, subtitle, notes;
        protected readonly ComputeShader cs;
        protected float time;

        protected Sim(ComputeShader cs) { this.cs = cs; }

        /// <summary>The texture to show, and how SimDisplay.shader should read it.</summary>
        public abstract RenderTexture Output { get; }
        public virtual int DisplayMode => 0;
        /// <summary>Camera pitch and distance to start from, and how long the auto tour stays (0: as long as usual).</summary>
        public virtual Vector2 View => new Vector2(24f, 8.2f);
        public virtual float Stay => 0f;
        /// <summary>Degrees per second the idle camera turns.</summary>
        public virtual float Drift => 5f;
        public abstract void Dispose();
        protected abstract void Advance(in SimInput i);

        public void Step(in SimInput i)
        {
            time += i.dt;
            cs.SetFloat("_Dt", i.dt);
            cs.SetFloat("_T", time);
            cs.SetVector("_Pointer", new Vector4(i.uv.x, i.uv.y, i.delta.x, i.delta.y));
            cs.SetFloat("_Hold", i.hold ? 1f : 0f);
            cs.SetFloat("_Burst", i.burst ? 1f : 0f);
            Advance(i);
        }

        protected void Run(int kernel, int width, int height = 1, int depth = 1)
        {
            cs.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z);
            cs.Dispatch(kernel, (width + (int)x - 1) / (int)x, (height + (int)y - 1) / (int)y, (depth + (int)z - 1) / (int)z);
        }

        protected static RenderTexture Tex(int w, int h, GraphicsFormat format)
        {
            var t = new RenderTexture(w, h, 0, format)
            { enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.Create();
            var prev = RenderTexture.active;
            RenderTexture.active = t;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = prev;
            return t;
        }

        protected static void Free(params RenderTexture[] textures)
        {
            foreach (var t in textures)
            {
                if (t == null) continue;
                t.Release();
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }

        protected static void Swap<T>(ref T a, ref T b) => (a, b) = (b, a);
    }

    public class FluidSim : Sim
    {
        const int W = 480, H = 270, InkW = 1920, InkH = 1080, Splats = 7, PressureSteps = 28;
        static readonly float[] Hues = { 0.02f, 0.58f, 0.07f, 0.53f, 0.93f, 0.66f };   // embers against deep sea
        RenderTexture _vel, _velB, _p, _pB, _div, _ink, _inkB;
        readonly int _advect, _force, _divergence, _jacobi, _project, _inkK;
        readonly Vector4[] _splats = new Vector4[Splats], _splatInk = new Vector4[Splats];

        public FluidSim(ComputeShader cs) : base(cs)
        {
            title = "Living Ink"; subtitle = "Navier-Stokes, solved 60 times a second";
            notes = "Six jets pour ink into a real incompressible fluid. Each step carries the flow along itself, restores small eddies, then runs 28 pressure sweeps so nothing can compress.";
            _advect = cs.FindKernel("Advect"); _force = cs.FindKernel("Force"); _divergence = cs.FindKernel("Divergence");
            _jacobi = cs.FindKernel("Jacobi"); _project = cs.FindKernel("Project"); _inkK = cs.FindKernel("Ink");
            _vel = Tex(W, H, GraphicsFormat.R16G16_SFloat); _velB = Tex(W, H, GraphicsFormat.R16G16_SFloat);
            _p = Tex(W, H, GraphicsFormat.R32_SFloat); _pB = Tex(W, H, GraphicsFormat.R32_SFloat); _div = Tex(W, H, GraphicsFormat.R32_SFloat);
            _ink = Tex(InkW, InkH, GraphicsFormat.R16G16B16A16_SFloat); _inkB = Tex(InkW, InkH, GraphicsFormat.R16G16B16A16_SFloat);
        }

        public override RenderTexture Output => _ink;

        protected override void Advance(in SimInput i)
        {
            for (int k = 0; k < Splats - 1; k++)
            {
                // jets wander on Lissajous curves and push along their own path
                float ph = k * 1.047f, a = time * (0.31f + 0.05f * k) + ph * 2f, b = time * (0.43f - 0.04f * k) + ph;
                var pos = new Vector2(0.5f + 0.40f * Mathf.Sin(a), 0.5f + 0.38f * Mathf.Sin(b * 1.3f));
                var dir = new Vector2(Mathf.Cos(a + time * 0.7f), Mathf.Sin(b * 1.7f + ph)) * (1700f * i.dt);
                Color c = Color.HSVToRGB(Mathf.Repeat(Hues[k] + 0.035f * Mathf.Sin(time * 0.2f + k), 1f), 0.92f, 1f).linear * 9f;
                _splats[k] = new Vector4(pos.x, pos.y, dir.x, dir.y);
                _splatInk[k] = new Vector4(c.r, c.g, c.b, 0.022f);
            }
            float moved = Mathf.Clamp01(i.delta.magnitude * 60f);
            Color mine = Color.HSVToRGB(Mathf.Repeat(time * 0.13f, 1f), 0.7f, 1f).linear * (i.hold ? 16f : 9f * moved);
            _splats[Splats - 1] = new Vector4(i.uv.x, i.uv.y, i.delta.x * W * 9f, i.delta.y * H * 9f);
            _splatInk[Splats - 1] = new Vector4(mine.r, mine.g, mine.b, 0.035f);

            cs.SetVector("_Size", new Vector2(W, H));
            cs.SetVector("_DyeSize", new Vector2(InkW, InkH));
            cs.SetFloat("_Aspect", (float)W / H);
            cs.SetFloat("_Vorticity", 5f);
            cs.SetVectorArray("_Splats", _splats);
            cs.SetVectorArray("_SplatInk", _splatInk);

            VelocityPass(_advect);
            VelocityPass(_force);
            cs.SetTexture(_divergence, "_Vel", _vel);
            cs.SetTexture(_divergence, "_ScalarOut", _div);
            Run(_divergence, W, H);
            cs.SetTexture(_jacobi, "_Div", _div);
            for (int k = 0; k < PressureSteps; k++)
            {
                cs.SetTexture(_jacobi, "_Pressure", _p);
                cs.SetTexture(_jacobi, "_ScalarOut", _pB);
                Run(_jacobi, W, H);
                Swap(ref _p, ref _pB);
            }
            cs.SetTexture(_project, "_Pressure", _p);
            VelocityPass(_project);

            cs.SetTexture(_inkK, "_Vel", _vel);
            cs.SetTexture(_inkK, "_Dye", _ink);
            cs.SetTexture(_inkK, "_DyeOut", _inkB);
            Run(_inkK, InkW, InkH);
            Swap(ref _ink, ref _inkB);
        }

        void VelocityPass(int kernel)
        {
            cs.SetTexture(kernel, "_Vel", _vel);
            cs.SetTexture(kernel, "_VelOut", _velB);
            Run(kernel, W, H);
            Swap(ref _vel, ref _velB);
        }

        public override void Dispose() => Free(_vel, _velB, _p, _pB, _div, _ink, _inkB);
    }

    public class SlimeSim : Sim
    {
        const int W = 1920, H = 1080, Count = 1 << 20;
        RenderTexture _trail, _trailB;
        readonly GraphicsBuffer _agents, _counts;
        readonly int _move, _diffuse;

        public SlimeSim(ComputeShader cs) : base(cs)
        {
            title = "Slime Minds"; subtitle = "A million blind agents, three rival tribes";
            notes = "Every agent only smells three spots ahead, turns toward its own tribe's scent and away from the others', and leaves more scent behind. The networks are nobody's plan.";
            _move = cs.FindKernel("Move"); _diffuse = cs.FindKernel("Diffuse");
            _trail = Tex(W, H, GraphicsFormat.R16G16B16A16_SFloat); _trailB = Tex(W, H, GraphicsFormat.R16G16B16A16_SFloat);
            _agents = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Count, 16);
            _counts = new GraphicsBuffer(GraphicsBuffer.Target.Structured, W * H * 3, 4);
            _counts.SetData(new uint[W * H * 3]);
            int init = cs.FindKernel("Init");
            cs.SetInts("_Size", W, H);
            cs.SetBuffer(init, "_Agents", _agents);
            Run(init, Count);
        }

        public override RenderTexture Output => _trail;
        public override int DisplayMode => 1;

        protected override void Advance(in SimInput i)
        {
            cs.SetInts("_Size", W, H);
            cs.SetFloat("_Speed", 78f);
            cs.SetFloat("_Turn", 26f);
            // the senses drift, so the networks keep reorganising instead of settling
            cs.SetFloat("_SenseAngle", 0.52f + 0.22f * Mathf.Sin(time * 0.11f));
            cs.SetFloat("_SenseDistance", 17f + 8f * Mathf.Sin(time * 0.17f + 1f));
            cs.SetBuffer(_move, "_Agents", _agents);
            cs.SetBuffer(_move, "_Counts", _counts);
            cs.SetTexture(_move, "_Trail", _trail);
            Run(_move, Count);
            cs.SetBuffer(_diffuse, "_Counts", _counts);
            cs.SetTexture(_diffuse, "_Trail", _trail);
            cs.SetTexture(_diffuse, "_TrailOut", _trailB);
            Run(_diffuse, W, H);
            Swap(ref _trail, ref _trailB);
        }

        public override void Dispose()
        {
            Free(_trail, _trailB);
            _agents.Dispose();
            _counts.Dispose();
        }
    }

    public class ReactionSim : Sim
    {
        const int W = 640, H = 360;
        RenderTexture _state, _stateB;
        readonly int _react;
        float _owed;

        public ReactionSim(ComputeShader cs) : base(cs)
        {
            title = "Turing Metal"; subtitle = "How the leopard gets its spots";
            notes = "Two chemicals, one eating the other, spreading at different speeds. That is all it takes for spots, worms and mazes to grow. The recipe drifts across the surface, so patterns migrate.";
            _react = cs.FindKernel("React");
            _state = Tex(W, H, GraphicsFormat.R32G32_SFloat); _stateB = Tex(W, H, GraphicsFormat.R32G32_SFloat);
            int init = cs.FindKernel("Init");
            cs.SetInts("_Size", W, H);
            cs.SetTexture(init, "_StateOut", _state);
            Run(init, W, H);
        }

        public override RenderTexture Output => _state;
        public override int DisplayMode => 2;

        protected override void Advance(in SimInput i)
        {
            cs.SetInts("_Size", W, H);
            _owed += i.dt * 960f;                               // reaction steps per second, whatever the frame rate
            int steps = Mathf.Min((int)_owed, 32);
            _owed = Mathf.Min(_owed - steps, 32f);
            for (int k = 0; k < steps; k++)
            {
                cs.SetTexture(_react, "_State", _state);
                cs.SetTexture(_react, "_StateOut", _stateB);
                Run(_react, W, H);
                Swap(ref _state, ref _stateB);
            }
        }

        public override void Dispose() => Free(_state, _stateB);
    }

    public class ParticleSim : Sim
    {
        const int W = 1920, H = 1080, Count = 1 << 20, Forms = 6;
        const float FormSeconds = 11f, MorphSeconds = 4f;
        readonly GraphicsBuffer _particles;
        readonly Material _mat;
        readonly RenderTexture _image;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Sparks" };
        readonly int _step;

        public ParticleSim(ComputeShader cs, Material mat) : base(cs)
        {
            _mat = mat;
            title = "A Million Sparks"; subtitle = "Galaxy, star, knot, DNA, hidden dimensions, chaos";
            notes = "A million particles on springs, flowing between six shapes, including a slice of a Calabi-Yau space (string theory's curled-up dimensions) and the Lorenz butterfly.";
            _step = cs.FindKernel("Step");
            _image = Tex(W, H, GraphicsFormat.R16G16B16A16_SFloat);
            _particles = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Count, 32);
            int init = cs.FindKernel("Init");
            cs.SetBuffer(init, "_Particles", _particles);
            Run(init, Count);
        }

        protected override void Advance(in SimInput i)
        {
            float t = time / FormSeconds;
            int form = (int)t;
            cs.SetInt("_FormA", (form + Forms - 1) % Forms);
            cs.SetInt("_FormB", form % Forms);
            cs.SetFloat("_Morph", form == 0 ? 1f : Mathf.Clamp01((t - form) * FormSeconds / MorphSeconds));
            cs.SetVector("_RayO", i.ray.origin);
            cs.SetVector("_RayD", i.ray.direction);
            cs.SetBuffer(_step, "_Particles", _particles);
            Run(_step, Count);

            _mat.SetBuffer("_Particles", _particles);
            _mat.SetFloat("_Focus", i.focus);
            _mat.SetFloat("_Hue", time * 0.013f);
            _mat.SetVector("_Target", new Vector2(W, H));
            _mat.SetMatrix("_ViewProj", GL.GetGPUProjectionMatrix(i.proj, true) * i.view);
            _cmd.Clear();
            _cmd.SetRenderTarget(_image);
            _cmd.ClearRenderTarget(false, true, Color.clear);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 0, MeshTopology.Triangles, Count * 6);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 3;

        public override void Dispose()
        {
            Free(_image);
            _particles.Dispose();
            _cmd.Dispose();
        }
    }
}
