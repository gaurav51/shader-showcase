using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// A living world on a floating slab: rain carves the land, forests and towns spread over it, a
    /// volcano remakes it. Simulated in Genesis.compute, drawn by GenesisTrace.shader. An age passes
    /// every so often, or when you press Space.
    /// </summary>
    public class GenesisSim : Sim
    {
        // Size and Air must match GenesisCommon.hlsl and Genesis.compute
        const int Size = 1024, Air = 256, NoiseSize = 96, W = 1920, H = 1080;
        const float CellsPerUnit = 128f, Middle = 26f, StepsPerSecond = 300f, RiseSeconds = 9f, DaySeconds = 60f;

        struct Age { public string name; public float seconds, warmth, sea, cloudy, rain, settle, erupt; }

        static readonly Age[] Ages =
        {
            new Age { name = "Genesis", seconds = 15f, warmth = 1f, sea = 44f, cloudy = 0.10f, rain = 1.6f, erupt = 0.7f },
            new Age { name = "Age of life", seconds = 30f, warmth = 1.05f, sea = 44f, cloudy = 0f, rain = 1f, settle = 1f },
            new Age { name = "Age of fire", seconds = 18f, warmth = 1.05f, sea = 44f, cloudy = -0.03f, rain = 0.8f, settle = 1f, erupt = 1f },
            new Age { name = "Ice age", seconds = 20f, warmth = 0.04f, sea = 33f, cloudy = 0.02f, rain = 0.3f, settle = 0.3f },
            new Age { name = "The great flood", seconds = 18f, warmth = 1.05f, sea = 62f, cloudy = 0.17f, rain = 3.5f, settle = 0.5f },
        };

        static readonly Vector2 Volcano = new Vector2(452f, 590f);

        RenderTexture _ground, _groundB, _flux, _fluxB, _lava, _lavaB, _life, _lifeB, _sky, _skyB, _glow, _glowB;
        readonly RenderTexture _plan, _height, _relief, _slope, _matter, _image;
        readonly Texture3D _noise;
        readonly GraphicsBuffer _spots;
        readonly Material _trace;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Genesis" };
        readonly int _aim, _flow, _move, _grow, _airK, _survey, _shade, _spread;
        readonly System.Random _rnd = new System.Random(3);
        int _age, _frame;
        float _ageTime, _owed, _erupt, _handFire, _bolt;
        bool _held;
        Vector2 _boltAt;
        Age _now = Ages[0];

        public GenesisSim(ComputeShader cs, Material trace) : base(cs)
        {
            _trace = trace;
            title = "Genesis"; subtitle = Ages[0].name;
            notes = "A world that makes itself. Rain falls under the clouds, runs downhill and carves the valleys; plants follow the water; towns follow the plants and light up at night. Move: carry a rainstorm. Hold: raise a mountain. Let go: it erupts. Space: next age.";
            const GraphicsFormat full = GraphicsFormat.R32G32B32A32_SFloat, half = GraphicsFormat.R16G16B16A16_SFloat;
            _ground = Tex(Size, Size, full); _groundB = Tex(Size, Size, full);
            _flux = Tex(Size, Size, full); _fluxB = Tex(Size, Size, full);
            _lava = Tex(Size, Size, half); _lavaB = Tex(Size, Size, half);
            _life = Tex(Size, Size, half); _lifeB = Tex(Size, Size, half);
            _plan = Tex(Size, Size, GraphicsFormat.R32_SFloat);
            _height = Tex(Size, Size, full);
            _relief = Tex(Size, Size, half); _slope = Tex(Size, Size, half); _matter = Tex(Size, Size, half);
            _sky = Tex(Air, Air, half); _skyB = Tex(Air, Air, half);
            _glow = Tex(Air, Air, half); _glowB = Tex(Air, Air, half);
            _image = Tex(W, H, half);
            _noise = MakeNoise();
            _spots = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
            _spots.SetData(new Vector4[2]);

            _aim = cs.FindKernel("Aim"); _flow = cs.FindKernel("Flow"); _move = cs.FindKernel("Move"); _grow = cs.FindKernel("Grow");
            _airK = cs.FindKernel("Air"); _survey = cs.FindKernel("Survey"); _shade = cs.FindKernel("Shade"); _spread = cs.FindKernel("Spread");

            int init = cs.FindKernel("Init");
            cs.SetFloat("_Sea", _now.sea);
            cs.SetVector("_Mouth", Volcano);
            cs.SetTexture(init, "_PlanOut", _plan);
            cs.SetTexture(init, "_GroundOut", _ground);
            cs.SetTexture(init, "_FluxOut", _flux);
            cs.SetTexture(init, "_LavaOut", _lava);
            cs.SetTexture(init, "_LifeOut", _life);
            Run(init, Size, Size);
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(27f, 8.5f);
        public override float Stay => 105f;            // long enough to see every age

        static Vector3 ToCells(Vector3 world) => world * CellsPerUnit + new Vector3(Size * 0.5f, Middle, Size * 0.5f);

        static float Risen(float t) => Mathf.SmoothStep(0f, 1f, t / RiseSeconds);

        protected override void Advance(in SimInput i)
        {
            _frame++;
            _ageTime += i.dt;
            bool turned = i.next || _ageTime > Ages[_age].seconds;
            if (turned) { _age = _age + 1 < Ages.Length ? _age + 1 : 1; _ageTime = 0f; subtitle = Ages[_age].name; }
            var goal = Ages[_age];
            float blend = 1f - Mathf.Exp(-i.dt * 0.6f);
            _now.warmth = Mathf.Lerp(_now.warmth, goal.warmth, blend);
            _now.sea = Mathf.Lerp(_now.sea, goal.sea, blend);
            _now.cloudy = Mathf.Lerp(_now.cloudy, goal.cloudy, blend);
            _now.rain = Mathf.Lerp(_now.rain, goal.rain, blend);
            _now.settle = goal.settle;

            // a mountain raised by hand erupts when it is let go
            bool press = i.hold && !_held;
            _held = i.hold;
            if (i.burst) _handFire = 7f;
            _handFire = Mathf.Max(0f, _handFire - i.dt);
            bool own = goal.erupt > 0f && _handFire <= 0f && !i.hold;
            float fire = _handFire > 0f ? 1.3f : own && (_age != 0 || time > RiseSeconds * 0.6f) && _ageTime < goal.seconds - 5f ? goal.erupt : 0f;
            _erupt = Mathf.MoveTowards(_erupt, fire, i.dt * 1.5f);

            Sunlight(i.dt);
            cs.SetInt("_Frame", _frame);
            cs.SetFloat("_Sea", _now.sea);
            cs.SetFloat("_Warmth", _now.warmth);
            cs.SetFloat("_Cloudy", _now.cloudy);
            cs.SetFloat("_Settle", _now.settle);
            cs.SetVector("_Drift", Drift);
            cs.SetVector("_RayO", ToCells(i.ray.origin));
            cs.SetVector("_RayD", i.ray.direction);
            cs.SetFloat("_Press", press ? 1f : 0f);
            cs.SetFloat("_OwnMouth", own && _erupt < 0.05f ? 1f : 0f);
            cs.SetTexture(_aim, "_Height", _height);
            cs.SetBuffer(_aim, "_Spots", _spots);
            Run(_aim, 1);

            _owed = Mathf.Min(_owed + i.dt * StepsPerSecond, 10f);
            int steps = (int)_owed;
            _owed -= steps;
            float per = 1f / Mathf.Max(steps, 1);
            cs.SetFloat("_Rise", (Risen(time) - Risen(time - i.dt)) * per);
            cs.SetFloat("_Raise", i.hold ? 62f * i.dt * per : 0f);
            cs.SetFloat("_Rain", 0.00042f * _now.rain);
            cs.SetFloat("_Erupt", _erupt * 0.11f);
            for (int k = 0; k < steps; k++)
            {
                In(_flow, "_Ground", _ground); In(_flow, "_Flux", _flux);
                In(_flow, "_FluxOut", _fluxB); In(_flow, "_LavaOut", _lavaB);
                Run(_flow, Size, Size);
                Swap(ref _flux, ref _fluxB); Swap(ref _lava, ref _lavaB);

                In(_move, "_Ground", _ground); In(_move, "_Flux", _flux); In(_move, "_Lava", _lava); In(_move, "_Life", _life);
                In(_move, "_Plan", _plan); In(_move, "_Sky", _sky); In(_move, "_Noise", _noise); In(_move, "_GroundOut", _groundB);
                cs.SetBuffer(_move, "_Spots", _spots);
                Run(_move, Size, Size);
                Swap(ref _ground, ref _groundB);
            }

            cs.SetFloat("_Erupt", _erupt);
            In(_grow, "_Ground", _ground); In(_grow, "_Life", _life); In(_grow, "_Noise", _noise); In(_grow, "_Sky", _sky); In(_grow, "_LifeOut", _lifeB);
            Run(_grow, Size, Size);
            Swap(ref _life, ref _lifeB);

            In(_airK, "_Ground", _ground); In(_airK, "_Sky", _sky); In(_airK, "_Noise", _noise); In(_airK, "_SkyOut", _skyB);
            cs.SetBuffer(_airK, "_Spots", _spots);
            Run(_airK, Air, Air);
            Swap(ref _sky, ref _skyB);

            In(_survey, "_Ground", _ground); In(_survey, "_Life", _life); In(_survey, "_HeightOut", _height);
            Run(_survey, Size, Size);

            In(_shade, "_Ground", _ground); In(_shade, "_Life", _life); In(_shade, "_Height", _height); In(_shade, "_Sky", _sky);
            In(_shade, "_ReliefOut", _relief); In(_shade, "_SlopeOut", _slope); In(_shade, "_MatterOut", _matter);
            Run(_shade, Size, Size);

            In(_spread, "_Ground", _ground); In(_spread, "_Life", _life); In(_spread, "_Glow", _glow); In(_spread, "_GlowOut", _glowB);
            Run(_spread, Air, Air);
            Swap(ref _glow, ref _glowB);

            Trace(i);
        }

        // Kept in an ordinary texture: Unity empties a 3D render texture that was made while Play mode is starting
        Texture3D MakeNoise()
        {
            var made = new RenderTexture(NoiseSize, NoiseSize, 0, GraphicsFormat.R8G8B8A8_UNorm)
            { dimension = TextureDimension.Tex3D, volumeDepth = NoiseSize, enableRandomWrite = true, hideFlags = HideFlags.HideAndDontSave };
            made.Create();
            int make = cs.FindKernel("MakeNoise");
            cs.SetTexture(make, "_NoiseOut", made);
            Run(make, NoiseSize, NoiseSize, NoiseSize);
            var read = AsyncGPUReadback.Request(made);
            read.WaitForCompletion();
            var kept = new Texture3D(NoiseSize, NoiseSize, NoiseSize, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            const int layer = NoiseSize * NoiseSize;
            var all = new Color32[layer * NoiseSize];
            for (int z = 0; z < NoiseSize; z++) Unity.Collections.NativeArray<Color32>.Copy(read.GetData<Color32>(z), 0, all, z * layer, layer);
            kept.SetPixelData(all, 0);
            kept.Apply(false, true);
            Free(made);
            return kept;
        }

        void In(int kernel, string name, Texture t) => cs.SetTexture(kernel, name, t);

        Vector4 Drift => new Vector2(time * 15f, time * 6f);

        // day and night; the moon takes over when the sun is down
        void Sunlight(float dt)
        {
            float turn = time / DaySeconds * 2f * Mathf.PI + 0.55f;
            var sun = new Vector3(-Mathf.Cos(turn), Mathf.Sin(turn) + 0.22f, -0.42f).normalized;
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.02f, 0.18f, sun.y));
            float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, -0.14f, sun.y));
            bool up = sun.y > -0.02f;
            var moon = new Vector3(0.45f, 0.62f, -0.55f).normalized;
            var light = up ? new Vector3(sun.x, Mathf.Max(sun.y, 0.07f), sun.z).normalized : moon;
            var low = Color.Lerp(new Color(1f, 0.36f, 0.12f), new Color(1f, 0.90f, 0.74f), Mathf.InverseLerp(0f, 0.55f, sun.y));
            Color key = up ? low * (2.5f * day) : new Color(0.34f, 0.46f, 0.78f) * night;
            Color ambient = Color.Lerp(new Color(0.045f, 0.062f, 0.125f), new Color(0.25f, 0.34f, 0.52f), day);

            // lightning, more of it the heavier the sky
            _bolt *= Mathf.Exp(-dt * 7f);
            if (_rnd.NextDouble() < dt * Mathf.Clamp01(_now.cloudy * 6f) * 1.1f)
            {
                _bolt = 1.5f + 2f * (float)_rnd.NextDouble();
                _boltAt = new Vector2(200f + 624f * (float)_rnd.NextDouble(), 200f + 624f * (float)_rnd.NextDouble());
            }

            cs.SetVector("_Light", light);
            cs.SetFloat("_Night", night);
            _trace.SetVector("_Light", light);
            _trace.SetVector("_LightCol", key);
            _trace.SetVector("_Ambient", ambient);
            _trace.SetFloat("_Night", night);
            _trace.SetVector("_Sun", sun);
            _trace.SetVector("_Bolt", new Vector3(_boltAt.x, _boltAt.y, _bolt));
        }

        void Trace(in SimInput i)
        {
            var eye = i.view.inverse;
            _trace.SetVector("_EyeO", ToCells(eye.GetColumn(3)));
            _trace.SetVector("_EyeX", (Vector3)eye.GetColumn(0) / i.proj.m00);
            _trace.SetVector("_EyeY", (Vector3)eye.GetColumn(1) / i.proj.m11);
            _trace.SetVector("_EyeZ", -(Vector3)eye.GetColumn(2));
            _trace.SetFloat("_T", time);
            _trace.SetFloat("_Sea", _now.sea);
            _trace.SetFloat("_Fire", _erupt);
            _trace.SetVector("_Drift", Drift);
            _trace.SetTexture("_Relief", _relief);
            _trace.SetTexture("_Slope", _slope);
            _trace.SetTexture("_Matter", _matter);
            _trace.SetTexture("_Sky", _sky);
            _trace.SetTexture("_Glow", _glow);
            _trace.SetTexture("_Noise", _noise);
            _trace.SetBuffer("_Mouths", _spots);
            _cmd.Clear();
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _trace, 0, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        public override void Dispose()
        {
            Free(_ground, _groundB, _flux, _fluxB, _lava, _lavaB, _life, _lifeB, _sky, _skyB, _glow, _glowB, _plan, _height, _relief, _slope, _matter, _image);
            if (Application.isPlaying) Object.Destroy(_noise);
            else Object.DestroyImmediate(_noise);
            _spots.Dispose();
            _cmd.Dispose();
        }
    }
}
