using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// A black hole's life in seven chapters: it bends the sky, tears a star apart, feeds on it, merges with
    /// another, and swallows the camera. Horizon.compute holds the gas and follows the light.
    /// Lengths are in horizon radii, the speed of light is 1.
    /// </summary>
    public class HorizonSim : Sim
    {
        // must match Horizon.compute
        const int W = 1600, H = 900, Gas = 1 << 20, GR = 128, GP = 384, GH = 32;
        const float Closest = 4.3f, PathStep = 0.05f;

        static readonly string[] Ages = { "The quiet giant", "A star comes too close", "Torn apart", "The feast", "The dance of two", "The fall", "The other side" };
        static readonly float[] AgeSeconds = { 9f, 13f, 15f, 16f, 22f, 15f, 14f };

        struct Shot { public float age, power, pitch, turn, look; public Shot(float a, float p, float t, float y, float l = 0f) { age = a; power = p; pitch = t; turn = y; look = l; } }
        // age, camera distance as a power of ten, pitch, turn round the hole, and how far to look away from it
        static readonly Shot[] Shots =
        {
            new Shot(0f, 1.15f, 6f, 0f), new Shot(1f, 1.24f, 8f, 22f), new Shot(1.6f, 1.32f, 20f, 30f), new Shot(2.05f, 1.18f, 30f, 95f), new Shot(2.9f, 1.32f, 34f, 150f),
            new Shot(3.3f, 1.28f, 18f, 190f), new Shot(3.95f, 1.24f, 12f, 235f), new Shot(4.2f, 1.44f, 46f, 262f), new Shot(4.75f, 1.36f, 40f, 300f), new Shot(4.98f, 1.36f, 26f, 318f),
            new Shot(5.3f, 0.90f, 10f, 345f), new Shot(5.55f, 0.45f, 13f, 370f, 12f), new Shot(5.75f, 0.0f, 14f, 380f, 70f), new Shot(5.97f, -1.0f, 14f, 385f, 95f),
            new Shot(6.0f, -0.6f, 14f, 385f, 180f), new Shot(6.2f, 0.7f, 20f, 398f, 130f), new Shot(6.42f, 1.22f, 30f, 412f, 0f), new Shot(6.75f, 1.30f, 26f, 380f, 0f), new Shot(7f, 1.15f, 6f, 360f),
        };

        readonly GraphicsBuffer _place, _speed, _cells;
        readonly RenderTexture _noise, _image;
        readonly RenderTexture[] _sky = new RenderTexture[2], _flow = new RenderTexture[2], _heat = new RenderTexture[2];
        readonly int _move, _clear, _splat, _merge, _trace;
        readonly Vector3[] _path, _pathSpeed;            // the star's way in, last point first

        float _age, _power, _pitch, _yaw, _look, _turn, _phase, _flash;
        int _frame, _side;
        bool _begun;

        public HorizonSim(ComputeShader cs) : base(cs)
        {
            title = "Event Horizon"; subtitle = Ages[0];
            notes = "Every ray of light here is followed back through curved space, so the ring, the doubled sky and the disc bent over the top are not drawn, they happen. Hold: pull the gas. Let go: blast it. Space: next chapter.";
            _move = cs.FindKernel("Move"); _clear = cs.FindKernel("Clear"); _splat = cs.FindKernel("Splat"); _merge = cs.FindKernel("Merge"); _trace = cs.FindKernel("Trace");
            const GraphicsBuffer.Target data = GraphicsBuffer.Target.Structured;
            _place = new GraphicsBuffer(data, Gas, 16); _speed = new GraphicsBuffer(data, Gas, 16);
            _cells = new GraphicsBuffer(data, GR * GP * GH * 5, 4);
            const GraphicsFormat half = GraphicsFormat.R16G16B16A16_SFloat;
            _noise = Volume(64, 64, 64, half);
            for (int k = 0; k < 2; k++)
            {
                _flow[k] = Volume(GR, GP, GH, half); _heat[k] = Volume(GR, GP, GH, GraphicsFormat.R16_SFloat);
                _sky[k] = Tex(2048, 1024, half);
                _sky[k].wrapModeU = TextureWrapMode.Repeat;
            }
            _image = Tex(W, H, half);

            int noise = cs.FindKernel("Noise"), sky = cs.FindKernel("Sky");
            cs.SetTexture(noise, "_NoiseOut", _noise);
            Run(noise, 64, 64, 64);
            for (int k = 0; k < 2; k++)
            {
                cs.SetFloat("_SkyKind", k);
                cs.SetTexture(sky, "_SkyOut", _sky[k]);
                Run(sky, 2048, 1024);
            }

            // start the star at its closest point and run time backwards: now it is sure to arrive when it should
            _path = new Vector3[6000]; _pathSpeed = new Vector3[6000];
            var tilt = Quaternion.Euler(5f, 0f, 0f);
            Vector3 p = new Vector3(Closest, 0f, 0f), v = new Vector3(0f, 0f, 0.985f * Mathf.Sqrt(1f / (Closest - 1f)));
            for (int i = 0; i < _path.Length; i++)
            {
                _path[i] = tilt * p; _pathSpeed[i] = tilt * v;
                float r = p.magnitude;
                v += p / r * (0.5f / ((r - 1f) * (r - 1f))) * PathStep;
                p -= v * PathStep;
            }
        }

        static RenderTexture Volume(int w, int h, int d, GraphicsFormat format)
        {
            var t = new RenderTexture(w, h, 0, format) { dimension = UnityEngine.Rendering.TextureDimension.Tex3D, volumeDepth = d, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            t.Create();
            return t;
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(0f, 8.2f);
        public override float Stay => 104f;
        public override float Drift => 0f;

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        // gravity of a hole, measured from its horizon
        static Vector3 Tug(Vector3 to, float mass) { float r = to.magnitude, d = Mathf.Max(r - mass, 0.3f); return to / r * (0.5f * mass / (d * d)); }

        protected override void Advance(in SimInput i)
        {
            int was = (int)_age;
            _age = i.next ? was + 1f : _age + i.dt / AgeSeconds[was];
            if (_age >= Ages.Length) _age = 0f;
            int age = (int)_age;
            bool reset = !_begun || (age == 0 && was != 0);
            if (i.next && age == 6) _flash = 1f;
            _frame++;

            // seconds since the star was closest
            float after = age < 2 ? -((1f - (_age - age)) * AgeSeconds[age] + (age == 0 ? AgeSeconds[1] : 0f)) : (_age - 2f) * AgeSeconds[2];
            float pace = age < 2 ? 7f : Mathf.Lerp(7f, 13f, Smooth(0f, 5f, after));
            int at = Mathf.Min((int)(-after * 7f / PathStep), _path.Length - 1);
            Vector3 star = at >= 0 ? _path[at] : _path[0], starSpeed = at >= 0 ? _pathSpeed[at] : _pathSpeed[0];
            float starSize = age < 2 ? 1.5f * Mathf.Pow(Smooth(4.6f, 11.5f, star.magnitude), 0.6f) : 0f;

            // the second hole: it spirals in the way orbits that lose energy to gravitational waves do
            float spiral = Mathf.Clamp01((_age - 4f) / 0.8f), sinceMerge = (_age - 4.8f) * AgeSeconds[4];
            bool two = age == 4 && spiral < 1f, merged = _age >= 4.8f && age < 6;
            float gap = 12f * Mathf.Pow(1f - spiral, 0.27f), below = 60f * (1f - Smooth(0f, 0.30f, spiral));      // it rises from below, well clear of the camera
            float orbit = 40f * (1f - Mathf.Pow(1f - spiral, 0.625f)) + 0.6f;
            var holeB = two ? new Vector4(Mathf.Cos(orbit) * gap, 0.04f * gap - below, Mathf.Sin(orbit) * gap, 0.62f * Smooth(0f, 0.06f, spiral)) : new Vector4(0f, 900f, 0f, 1e-6f);
            float mass = merged ? 1f + 0.5f * Smooth(0f, 0.5f, sinceMerge) + 0.10f * Mathf.Sin(sinceMerge * 16f) * Mathf.Exp(-sinceMerge * 2.2f) : 1f;
            if (age == 6) mass = Mathf.Lerp(1.5f, 1f, Smooth(6.3f, 6.95f, _age));
            float wavePace = two ? Mathf.Lerp(0.6f, 1.5f, spiral) : 1.5f;
            if (two) _phase = 2f * orbit;
            else if (merged) _phase += i.dt * 14f;
            var wave = age == 4 ? new Vector4(two ? Mathf.Lerp(0.10f, 1f, spiral * spiral * spiral) * Smooth(0.1f, 0.3f, spiral) : 1f, _phase, wavePace, two ? 0f : sinceMerge * 9.3f) : Vector4.zero;

            // camera: turns round the hole and may look away from it
            int shot = 0;
            while (shot < Shots.Length - 2 && Shots[shot + 1].age <= _age) shot++;
            Shot s0 = Shots[shot], s1 = Shots[shot + 1];
            float mix = Mathf.InverseLerp(s0.age, s1.age, _age);
            if (age < 5) mix = Mathf.SmoothStep(0f, 1f, mix);
            float power = Mathf.Lerp(s0.power, s1.power, mix), pitch = Mathf.Lerp(s0.pitch, s1.pitch, mix), yaw = Mathf.Lerp(s0.turn, s1.turn, mix), look = Mathf.Lerp(s0.look, s1.look, mix);
            bool cut = !_begun || (age == 6 && was == 5);
            float quick = cut ? 1f : 1f - Mathf.Exp(-i.dt * (age == 5 ? 9f : 4f));
            _power = Mathf.Lerp(_power, power, quick); _pitch = Mathf.Lerp(_pitch, pitch, quick); _look = Mathf.Lerp(_look, look, quick);
            _yaw += Mathf.DeltaAngle(_yaw, yaw) * quick;
            var stage = i.view.inverse;
            if (!_begun) { var f = -(Vector3)stage.GetColumn(2); _turn = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg - 100f; }
            _begun = true;
            var spin = Quaternion.AngleAxis(_yaw - _turn, Vector3.up);
            Vector3 right = spin * stage.GetColumn(0);
            var tip = Quaternion.AngleAxis(_pitch, right);
            Vector3 up = tip * (spin * stage.GetColumn(1)), ahead = tip * (spin * -stage.GetColumn(2));
            float far = Mathf.Pow(10f, _power) * i.focus / View.y;
            var eye = -ahead * far;
            var aside = Quaternion.AngleAxis(_look, up);
            right = aside * right; ahead = aside * ahead;
            float hover = age == 5 ? Smooth(5.35f, 5.1f, _age) : age == 6 ? Smooth(6.35f, 6.6f, _age) : 1f;

            float white = age == 5 ? Smooth(5.93f, 5.995f, _age) : 0f;
            _flash = Mathf.Max(white, _flash * Mathf.Exp(-i.dt * 2.4f));

            // the pointer, on the plane of the disc
            var uv = i.uv * 2f - Vector2.one;
            Vector3 eyeX = right / i.proj.m00, eyeY = up / i.proj.m11, ray = (ahead + eyeX * uv.x + eyeY * uv.y).normalized;
            float hit = Mathf.Abs(ray.y) > 1e-3f ? -eye.y / ray.y : -1f;
            var spot = eye + ray * hit;
            var touch = hit > 0f && spot.magnitude < 30f && (i.hold || i.burst) ? new Vector4(spot.x, 0f, spot.z, 2.6f) : Vector4.zero;

            float step = i.dt * pace;
            cs.SetInt("_Frame", _frame);
            cs.SetVector("_HoleA", new Vector4(0f, 0f, 0f, mass)); cs.SetVector("_HoleB", holeB);
            cs.SetVector("_Pull", two ? Tug(holeB, holeB.w) : Vector3.zero);
            cs.SetVector("_Star", new Vector4(star.x, star.y, star.z, starSize)); cs.SetVector("_StarSpeed", starSpeed);
            cs.SetFloat("_Way", age == 6 ? -1f : 1f);
            cs.SetFloat("_Step", step);
            cs.SetFloat("_Settle", age < 2 || age == 6 ? 0f : age == 2 ? Smooth(4f, 12f, after) : 2f);
            cs.SetFloat("_Feed", age == 3 || age == 4 ? 0.8f : age == 5 ? 0.4f : 0f);
            cs.SetFloat("_Erupt", age == 6 ? 1f : 0f);
            cs.SetFloat("_Reset", reset ? 1f : 0f);
            cs.SetFloat("_Bright", age == 5 ? Mathf.Lerp(0.8f, 0.16f, Smooth(5f, 5.5f, _age)) : 0.8f);
            cs.SetFloat("_Jet", age == 3 ? Smooth(3.15f, 3.6f, _age) : age == 4 ? 1f - 0.75f * Smooth(4f, 4.2f, _age) + 1.6f * Smooth(4.8f, 4.83f, _age) * Smooth(5.1f, 4.85f, _age) : age == 5 ? 0.35f : 0f);
            cs.SetFloat("_Fabric", age == 4 ? Smooth(4.12f, 4.3f, _age) * Smooth(5f, 4.93f, _age) * 0.5f : 0f);
            cs.SetFloat("_Glow", age == 6 ? Smooth(7f, 6.45f, _age) : 0f);
            cs.SetFloat("_Flash", _flash);
            cs.SetFloat("_Hover", hover);
            cs.SetVector("_Wave", wave);
            cs.SetVector("_Touch", touch);
            cs.SetFloat("_Draw", i.hold ? 1f : 0f); cs.SetFloat("_Blast", i.burst ? 1f : 0f);

            foreach (int k in new[] { _move, _splat }) { cs.SetBuffer(k, "_PlaceRW", _place); cs.SetBuffer(k, "_SpeedRW", _speed); }
            cs.SetTexture(_move, "_Flow", _flow[0]);
            Run(_move, Gas);
            cs.SetBuffer(_clear, "_CellsRW", _cells);
            Run(_clear, GR * GP * GH);
            cs.SetBuffer(_splat, "_CellsRW", _cells);
            Run(_splat, Gas);
            cs.SetBuffer(_merge, "_CellsRW", _cells);
            cs.SetTexture(_merge, "_Flow", _flow[0]); cs.SetTexture(_merge, "_Heat", _heat[0]);
            cs.SetTexture(_merge, "_FlowRW", _flow[1]); cs.SetTexture(_merge, "_HeatRW", _heat[1]);
            Run(_merge, GR, GP, GH);
            Swap(ref _flow[0], ref _flow[1]); Swap(ref _heat[0], ref _heat[1]);

            // every fall comes out under another sky
            if (age == 6 && was == 5) _side = 1 - _side;
            cs.SetFloat("_SkyKind", _side);
            cs.SetVector("_Eye", eye); cs.SetVector("_EyeX", eyeX); cs.SetVector("_EyeY", eyeY); cs.SetVector("_EyeZ", ahead);
            cs.SetTexture(_trace, "_Noise", _noise); cs.SetTexture(_trace, "_SkyMap", _sky[_side]);
            cs.SetTexture(_trace, "_Flow", _flow[0]); cs.SetTexture(_trace, "_Heat", _heat[0]);
            cs.SetTexture(_trace, "_Image", _image);
            Run(_trace, W, H);

            if (_frame % 6 == 1)
            {
                float r = eye.magnitude / mass;
                string clock = age == 6 ? "nothing can stay here" : r > 1f ? $"clocks here run at {100f * Mathf.Sqrt(1f - 1f / r):0} %" : "inside: every way leads down";
                subtitle = $"{Ages[age]}  ·  {r:0.0} horizon radii  ·  {clock}";
            }
        }

        public override void Dispose()
        {
            Free(_noise, _image);
            Free(_sky); Free(_flow); Free(_heat);
            foreach (var b in new[] { _place, _speed, _cells }) b.Dispose();
        }
    }
}
