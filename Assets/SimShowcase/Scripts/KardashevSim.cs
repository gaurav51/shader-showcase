using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// A civilization measured the way Kardashev did, by the power it commands: first its planet's,
    /// then its star's, then its galaxy's. The whole climb is one unbroken camera move across twelve
    /// powers of ten. Kardashev.compute spreads the civilization, Kardashev.shader draws it.
    /// </summary>
    public class KardashevSim : Sim
    {
        // Stars, Side, Panels and Grid must match KardashevCommon.hlsl
        const int W = 1920, H = 1080, Stars = 393216, Side = 72, Galaxies = Side * Side * Side, Panels = 196608, Grid = 64;
        const int Gas = 5200, Works = 640, Ships = 9000, Bubbles = 420;
        // powers of ten between the planet's space and the galaxy's, and the universe's
        const float ToGalaxy = 6.2f, ToUniverse = 10.4f;

        static readonly string[] Ages = { "Type 0: a young world", "Type I: the whole planet", "Type II: the star", "Leaving home", "Type III: the galaxy", "Type IV: the universe", "Beyond", "And back again" };
        static readonly float[] AgeSeconds = { 14f, 13f, 21f, 9f, 21f, 19f, 9f, 8f };
        static readonly float[] Scale = { 0.72f, 1f, 1.5f, 2f, 2.4f, 3.05f, 4f, 5f, 0.72f };          // Kardashev's number at the start of each age
        // age, camera distance as a power of ten, extra pitch, turn (0 looks just past the planet at its star)
        static readonly Vector4[] Shots =
        {
            new Vector4(0f, 0.42f, -4f, -112f), new Vector4(0.9f, 0.50f, -8f, -16f), new Vector4(1.35f, 0.62f, 2f, 2f), new Vector4(1.9f, 0.85f, 4f, 16f), new Vector4(2.15f, 2.02f, -4f, 40f),
            new Vector4(2.5f, 1.80f, -2f, 75f), new Vector4(2.95f, 2.18f, 4f, 105f), new Vector4(3.2f, 2.7f, 6f, 115f), new Vector4(4.1f, 6.18f, 30f, 140f), new Vector4(4.95f, 6.50f, 46f, 190f),
            new Vector4(5.25f, 10.40f, 6f, 200f), new Vector4(5.95f, 10.70f, 0f, 240f), new Vector4(6.35f, 11.45f, 0f, 247f), new Vector4(7.05f, 11.62f, 0f, 262f), new Vector4(7.92f, 0.5f, -4f, 246f), new Vector4(8f, 0.42f, -4f, 248f),
        };

        readonly GraphicsBuffer _starBuf, _starState, _webBuf, _webState, _swarmState, _gridBuf;
        readonly RenderTexture _noise, _world, _lights, _scene, _image;
        readonly Material _mat;
        readonly MaterialPropertyBlock _inGalaxy = new MaterialPropertyBlock(), _inUniverse = new MaterialPropertyBlock();
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Kardashev" };
        readonly int _spread, _build, _clear, _count, _settle;
        readonly Vector4[] _others = new Vector4[5];
        readonly Vector3 _starHome, _webHome;

        float _age, _turn, _held, _swarm, _works;
        bool _begun, _freshHome = true, _freshSky = true;
        int _frame;

        public KardashevSim(ComputeShader cs, Material mat) : base(cs)
        {
            _mat = mat;
            title = "Kardashev"; subtitle = Ages[0];
            notes = "In 1964 Nikolai Kardashev ranked civilizations by the power they command: a planet's, a star's, a galaxy's. Watch one climb, in a single camera move. Hold: help it spread. Click: strike it. Space: next type.";
            _spread = cs.FindKernel("Lights"); _build = cs.FindKernel("Swarm"); _clear = cs.FindKernel("Clear"); _count = cs.FindKernel("Count"); _settle = cs.FindKernel("Settle");
            const GraphicsBuffer.Target data = GraphicsBuffer.Target.Structured;
            _starBuf = new GraphicsBuffer(data, Stars, 16); _starState = new GraphicsBuffer(data, Stars, 8);
            _webBuf = new GraphicsBuffer(data, Galaxies, 16); _webState = new GraphicsBuffer(data, Galaxies, 8);
            _swarmState = new GraphicsBuffer(data, Panels, 8);
            _gridBuf = new GraphicsBuffer(data, Grid * Grid * Grid, 4);

            const GraphicsFormat half = GraphicsFormat.R16G16B16A16_SFloat;
            _noise = new RenderTexture(64, 64, 0, half) { dimension = TextureDimension.Tex3D, volumeDepth = 64, enableRandomWrite = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
            _noise.Create();
            _world = Mipped(2048, 1024, half); _lights = Mipped(1024, 512, half);
            _scene = new RenderTexture(W, H, 32, half) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
            _scene.Create();
            _image = Tex(W, H, half);

            int noise = cs.FindKernel("Noise"), world = cs.FindKernel("World"), stars = cs.FindKernel("Stars"), web = cs.FindKernel("Web");
            cs.SetTexture(noise, "_NoiseOut", _noise);
            Run(noise, 64, 64, 64);
            cs.SetTexture(world, "_WorldOut", _world);
            Run(world, 2048, 1024);
            _world.GenerateMips();
            cs.SetBuffer(stars, "_SpotsRW", _starBuf);
            Run(stars, Stars);
            cs.SetBuffer(web, "_SpotsRW", _webBuf);
            Run(web, Galaxies);

            float a = Mathf.Log(0.56f / 0.12f) / 0.29f;                  // on an arm, a little over half way out, as ours is
            _starHome = new Vector3(Mathf.Cos(a) * 0.56f, 0.004f, Mathf.Sin(a) * 0.56f);
            var one = new Vector4[1];
            _webBuf.GetData(one, 0, 40 + Side * (33 + Side * 30), 1);
            _webHome = one[0];
        }

        static RenderTexture Mipped(int w, int h, GraphicsFormat format)
        {
            var t = new RenderTexture(w, h, 0, format) { enableRandomWrite = true, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.Create();
            return t;
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(14f, 8.2f);
        public override float Stay => 113f;
        public override float Drift => 0f;

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        protected override void Advance(in SimInput i)
        {
            int was = (int)_age;
            _age = i.next ? was + 1f : _age + i.dt / AgeSeconds[was];
            if (_age >= Ages.Length) _age = 0f;
            int age = (int)_age;
            _frame++;

            // camera: one distance, as a power of ten, places it in all three spaces at once
            int shot = 0;
            while (shot < Shots.Length - 2 && Shots[shot + 1].x < _age) shot++;
            var cut = Vector4.Lerp(Shots[shot], Shots[shot + 1], Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Shots[shot].x, Shots[shot + 1].x, _age)));
            _power = _begun ? Mathf.Lerp(_power, cut.y, 1f - Mathf.Exp(-i.dt * 5f)) : cut.y;       // skipping an age still flies there
            _pitch = _begun ? Mathf.Lerp(_pitch, cut.z, 1f - Mathf.Exp(-i.dt * 3f)) : cut.z;
            _yaw = _begun ? _yaw + Mathf.DeltaAngle(_yaw, cut.w) * (1f - Mathf.Exp(-i.dt * 3f)) : cut.w;
            float zoom = i.focus / View.y;
            var stage = i.view.inverse;
            if (!_begun) { var f = -(Vector3)stage.GetColumn(2); _turn = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg - 238f; }
            _begun = true;
            var spin = Quaternion.AngleAxis(_yaw - _turn, Vector3.up);
            Vector3 right = spin * stage.GetColumn(0);
            var tilt = Quaternion.AngleAxis(_pitch, right);
            Vector3 up = tilt * (spin * stage.GetColumn(1)), ahead = tilt * (spin * -stage.GetColumn(2));

            var planet = new Vector3(236f, 0f, 60f);
            float far = Mathf.Pow(10f, Mathf.Min(_power, 6f)) * zoom;
            var focus = Vector3.Lerp(planet, Vector3.zero, Smooth(1.0f, 2.0f, _power));
            var eye = focus - ahead * far;
            float inGalaxy = Mathf.Pow(10f, _power - ToGalaxy) * zoom, inUniverse = Mathf.Pow(10f, _power - ToUniverse) * zoom;
            // the galaxy leans against the planet's orbit, so its band crosses the sky at an angle, and it turns
            var lean = Quaternion.Inverse(Quaternion.Euler(-24f, 0f, 14f) * Quaternion.AngleAxis(time * 0.7f, Vector3.up));
            Vector3 gr = lean * right, gu = lean * up, ga = lean * ahead;
            var galaxyEye = Vector3.Lerp(_starHome, Vector3.zero, Smooth(4.9f, 6.2f, _power)) - ga * inGalaxy;
            var universeEye = Vector3.Lerp(_webHome, Vector3.zero, Smooth(8.9f, 10.4f, _power)) - ahead * inUniverse;

            // what has been built. On the way back everything is taken away while it is too small to see
            bool back = age == 7;
            if (back && _power > 8f) { _freshHome = true; _swarm = 0f; _works = 0f; }
            if (age == 0 && was == 7) _freshSky = true;
            float order = age < 2 ? 0f : back ? 0f : Mathf.Pow(Mathf.Clamp01((_age - 2.1f) / 0.72f), 1.6f);
            _swarm = Mathf.Max(order, _swarm - i.dt);
            _works = age < 1 || back ? Mathf.Max(0f, _works - i.dt) : Mathf.MoveTowards(_works, Mathf.Clamp01((_age - 1f) * 1.5f), i.dt * 0.6f);
            float gold = back ? Smooth(3f, 9f, _power) : 1f;

            Vector3 moon = planet + Quaternion.Euler(8f, time * 4f, 0f) * new Vector3(5.4f, 0f, 0f);
            Vector3 forge = Quaternion.AngleAxis(time * 3f, Vector3.up) * new Vector3(92f, 0f, 0f);
            float day = time * 0.05f;

            // the pointer, in whichever space is in the picture
            _held = i.hold ? _held + i.dt : _held;
            bool strike = i.burst && _held < 0.3f, give = i.hold && _held >= 0.3f;
            if (i.burst) _held = 0f;
            var s = i.uv * 2f - Vector2.one;
            Vector3 eyeX = right / i.proj.m00, eyeY = up / i.proj.m11, ray = (ahead + eyeX * s.x + eyeY * s.y).normalized;
            Vector4 onPlanet = new Vector4(9f, 9f, 9f, 0f), onSwarm = new Vector4(9e5f, 0f, 0f, 0f), onGalaxy = onSwarm, onUniverse = onSwarm;
            if (_power < 1.3f && Hit(eye - planet, ray, 1f, out var p)) { var q = Quaternion.AngleAxis(day * Mathf.Rad2Deg, Vector3.up) * p; onPlanet = new Vector4(q.x, q.y, q.z, 0.09f); }
            else if (_power < 3.2f && Hit(eye, ray, 40f, out p)) onSwarm = new Vector4(p.x, p.y, p.z, 13f);
            else if (_power < 8f && _power > 5f)
            {
                Vector3 r = lean * ray;
                float t = Mathf.Abs(r.y) > 1e-3f ? -galaxyEye.y / r.y : -1f;
                if (t > 0f) { p = galaxyEye + r * t; onGalaxy = new Vector4(p.x, p.y, p.z, 0.11f); }
            }
            else if (_power > 9.4f) { p = universeEye + ray * Mathf.Max(0.1f, Vector3.Dot(-universeEye, ray)); onUniverse = new Vector4(p.x, p.y, p.z, 0.17f); }

            cs.SetInt("_Frame", _frame);
            cs.SetFloat("_Give", give ? 1f : 0f);
            cs.SetFloat("_Take", strike ? 1f : 0f);
            if (_power < 4f)
            {
                cs.SetFloat("_Fresh", _freshHome ? 1f : 0f);
                cs.SetFloat("_Rate", age > 3 ? 0f : 1f + 1.6f * Mathf.Min(_age, 2f));
                cs.SetVector("_Touch", onPlanet);
                cs.SetTexture(_spread, "_World", _world); cs.SetTexture(_spread, "_LightsRW", _lights);
                Run(_spread, 1024, 512);
                _lights.GenerateMips();
                cs.SetFloat("_Swarm", _swarm);
                cs.SetVector("_Touch", onSwarm);
                cs.SetBuffer(_build, "_StateRW", _swarmState);
                Run(_build, Panels);
                _freshHome = false;
            }
            cs.SetFloat("_Fresh", _freshSky ? 1f : 0f);
            if (_freshSky || (_power > 3.5f && _power < 9f)) Spread(_starBuf, _starState, Stars, _starHome, new Vector3(1.25f, 0.30f, 1.25f), onGalaxy, !back && _age > 3.9f ? 2.0f : 0f);
            if (_freshSky || _power > 8f) Spread(_webBuf, _webState, Galaxies, _webHome, Vector3.one * 1.25f, onUniverse, !back && _age > 5.12f ? 2.8f : 0f);
            _freshSky = false;

            for (int k = 0; k < _others.Length; k++)                     // the rest of the family: orbit, speed, size
            {
                float orbit = new[] { 140f, 330f, 520f, 720f, 900f }[k], a = 1.3f * k + 0.6f + time * 60f / Mathf.Pow(orbit, 1.4f);
                _others[k] = new Vector4(Mathf.Cos(a) * orbit, 0f, Mathf.Sin(a) * orbit, new[] { 0.9f, 0.6f, 9f, 7f, 3.6f }[k]);
            }

            var basis = Matrix4x4.identity;
            basis.SetColumn(0, right); basis.SetColumn(1, up); basis.SetColumn(2, -ahead); basis.SetColumn(3, new Vector4(eye.x, eye.y, eye.z, 1f));
            float fov = 2f * Mathf.Atan(1f / i.proj.m11) * Mathf.Rad2Deg;
            var lens = GL.GetGPUProjectionMatrix(Matrix4x4.Perspective(fov, (float)W / H, far * 0.02f, far * 60f + 4000f), true);
            _mat.SetMatrix("_Clip", lens * basis.inverse);
            _mat.SetVector("_Lens", new Vector4(lens.m00, lens.m11, 0f, 0f));
            _mat.SetVector("_EyeO", eye); _mat.SetVector("_EyeX", eyeX); _mat.SetVector("_EyeY", eyeY); _mat.SetVector("_EyeZ", ahead);
            _mat.SetVector("_Planet", planet); _mat.SetVector("_Moon", moon); _mat.SetVector("_Forge", forge);
            _mat.SetVectorArray("_Others", _others);
            _mat.SetFloat("_T", time); _mat.SetFloat("_Age", _age); _mat.SetFloat("_Day", day); _mat.SetFloat("_Power", _power);
            _mat.SetFloat("_Swarm", _swarm); _mat.SetFloat("_Works", _works); _mat.SetFloat("_Gold", gold);
            _mat.SetFloat("_Lit", back || age == 0 ? 0f : Mathf.Clamp01((_age - 1f) * 1.2f));
            _mat.SetTexture("_Noise", _noise); _mat.SetTexture("_World", _world); _mat.SetTexture("_Lights", _lights); _mat.SetTexture("_Scene", _scene);
            _mat.SetBuffer("_SwarmState", _swarmState);
            Space(_inGalaxy, gr, gu, ga, galaxyEye, _starBuf, _starState, _starHome);
            Space(_inUniverse, right, up, ahead, universeEye, _webBuf, _webState, _webHome);

            _cmd.Clear();
            _cmd.SetRenderTarget(_scene);
            _cmd.ClearRenderTarget(true, true, Color.clear);
            if (_power > 10.2f) _cmd.DrawProcedural(Matrix4x4.identity, _mat, 0, MeshTopology.Triangles, 6, Bubbles, _inUniverse);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 1, MeshTopology.Triangles, 6, Galaxies, _inUniverse);
            if (_power < 9.2f)
            {
                _cmd.DrawProcedural(Matrix4x4.identity, _mat, 2, MeshTopology.Triangles, 6, Gas, _inGalaxy);
                _cmd.DrawProcedural(Matrix4x4.identity, _mat, 3, MeshTopology.Triangles, 6, Stars, _inGalaxy);
            }
            if (_power < 5f)
            {
                _cmd.DrawProcedural(Matrix4x4.identity, _mat, 4, MeshTopology.Triangles, 3);
                if (_swarm > 0f) _cmd.DrawProcedural(Matrix4x4.identity, _mat, 5, MeshTopology.Triangles, 12, Panels);
                _cmd.DrawProcedural(Matrix4x4.identity, _mat, 6, MeshTopology.Triangles, 36, Works);
                _cmd.DrawProcedural(Matrix4x4.identity, _mat, 7, MeshTopology.Triangles, 6, Ships);
            }
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 8, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);

            if (_frame % 6 == 1) Caption(age);
        }

        float _power, _pitch, _yaw;

        void Spread(GraphicsBuffer spots, GraphicsBuffer state, int many, Vector3 home, Vector3 span, Vector4 touch, float rate)
        {
            cs.SetInt("_Many", many);
            cs.SetVector("_HomeAt", home); cs.SetVector("_Span", span); cs.SetVector("_Touch", touch);
            cs.SetFloat("_Rate", rate);
            cs.SetBuffer(_clear, "_GridRW", _gridBuf);
            Run(_clear, Grid * Grid * Grid);
            cs.SetBuffer(_count, "_GridRW", _gridBuf); cs.SetBuffer(_count, "_StateRW", state); cs.SetBuffer(_count, "_Spots", spots);
            Run(_count, many);
            cs.SetBuffer(_settle, "_Grid", _gridBuf); cs.SetBuffer(_settle, "_StateRW", state); cs.SetBuffer(_settle, "_Spots", spots);
            Run(_settle, many);
        }

        static void Space(MaterialPropertyBlock b, Vector3 right, Vector3 up, Vector3 ahead, Vector3 eye, GraphicsBuffer spots, GraphicsBuffer state, Vector3 home)
        {
            b.SetVector("_SideS", right); b.SetVector("_UpS", up); b.SetVector("_AheadS", ahead); b.SetVector("_EyeS", eye); b.SetVector("_HomeS", home);
            b.SetBuffer("_Spots", spots); b.SetBuffer("_State", state);
        }

        // where a ray first meets a ball around the origin
        static bool Hit(Vector3 o, Vector3 d, float r, out Vector3 p)
        {
            float b = Vector3.Dot(o, d), c = b * b - o.sqrMagnitude + r * r;
            p = o + d * (-b - Mathf.Sqrt(Mathf.Max(c, 0f)));
            return c > 0f && b < 0f;
        }

        void Caption(int age)
        {
            float k = Mathf.Lerp(Scale[age], Scale[age + 1], _age - age), watts = 10f * k + 6f;      // Sagan's version of the scale
            int tens = Mathf.FloorToInt(watts);
            subtitle = $"{Ages[age]}  ·  K = {k:0.00}  ·  {Mathf.Pow(10f, watts - tens):0.0} x 10^{tens} watts";
        }

        public override void Dispose()
        {
            Free(_noise, _world, _lights, _scene, _image);
            foreach (var b in new[] { _starBuf, _starState, _webBuf, _webState, _swarmState, _gridBuf }) b.Dispose();
            _cmd.Dispose();
        }
    }
}
