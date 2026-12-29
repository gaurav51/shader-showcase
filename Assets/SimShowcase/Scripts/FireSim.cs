using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// Fire and smoke in a dark room, around a chrome sphere. Physics in Fire.compute, picture in
    /// FireTrace.shader. The act changes every so often, or when you press Space.
    /// </summary>
    public class FireSim : Sim
    {
        // Room must match ROOM and SIZE in FireCommon.hlsl and Fire.compute
        static readonly Vector3Int Room = new Vector3Int(144, 192, 144);
        const int W = 1920, H = 1080, EmberCount = 8192, Sweeps = 9;
        const float CellsPerUnit = 24f, Middle = 72f, ActSeconds = 16f;

        static readonly string[] Acts = { "Pyre", "Fireballs", "Fire tornado", "Painted smoke" };

        RenderTexture _vel, _velB, _gas, _gasB, _gasC, _glow, _glowB;
        readonly RenderTexture _spin, _pressure, _div, _excess, _shade, _image;
        readonly GraphicsBuffer _sparks;
        readonly Material _trace;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Fire" };
        readonly int _carry, _burn, _curl, _push, _pile, _relax, _settle, _lamp, _spread, _embers;
        readonly Vector4[] _from = new Vector4[4], _aim = new Vector4[4], _feed = new Vector4[4];
        readonly System.Random _rnd = new System.Random(11);
        int _act;
        float _actAge, _paint, _whirl, _bang, _nextBang = 0.4f, _throw;
        Vector3 _ball = new Vector3(72f, 62f, 72f), _bangAt, _thrown;

        public FireSim(ComputeShader cs, Material trace) : base(cs)
        {
            _trace = trace;
            title = "Firestorm"; subtitle = Acts[0];
            notes = "Burning gas solved in 3D, in four million cells: it carries heat, fuel and smoke, expands as it burns and rises as it heats. Fire lights the smoke and the room. Move: wind. Hold: flamethrower. Let go: explosion. Space: next act.";
            _carry = cs.FindKernel("Carry"); _burn = cs.FindKernel("Burn"); _curl = cs.FindKernel("Curl"); _push = cs.FindKernel("Push");
            _pile = cs.FindKernel("Pile"); _relax = cs.FindKernel("Relax"); _settle = cs.FindKernel("Settle");
            _lamp = cs.FindKernel("Lamp"); _spread = cs.FindKernel("Spread"); _embers = cs.FindKernel("Embers");
            const GraphicsFormat half = GraphicsFormat.R16G16B16A16_SFloat, one = GraphicsFormat.R32_SFloat;
            _vel = Volume(1, half); _velB = Volume(1, half);
            _gas = Volume(1, half); _gasB = Volume(1, half); _gasC = Volume(1, half);
            _spin = Volume(1, half); _pressure = Volume(1, one); _div = Volume(1, one); _excess = Volume(1, one);
            _shade = Volume(2, half); _glow = Volume(4, half); _glowB = Volume(4, half);
            _sparks = new GraphicsBuffer(GraphicsBuffer.Target.Structured, EmberCount, 16);
            _sparks.SetData(new Vector4[EmberCount]);
            _image = Tex(W, H, half);
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(5f, 7.7f);

        static RenderTexture Volume(int coarser, GraphicsFormat format)
        {
            var t = new RenderTexture(Room.x / coarser, Room.y / coarser, 0, format)
            {
                dimension = TextureDimension.Tex3D, volumeDepth = Room.z / coarser, enableRandomWrite = true,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            t.Create();
            Graphics.SetRenderTarget(t, 0, CubemapFace.Unknown, -1);
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = null;
            return t;
        }

        static Vector3 ToCells(Vector3 world) => world * CellsPerUnit + new Vector3(Room.x * 0.5f, Middle, Room.z * 0.5f);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)_rnd.NextDouble());

        void Source(int k, Vector3 at, float size, Vector3 aim, float hue, float heat, float fuel, float smoke, float grip)
        {
            _from[k] = new Vector4(at.x, at.y, at.z, size);
            _aim[k] = new Vector4(aim.x, aim.y, aim.z, hue);
            _feed[k] = new Vector4(heat, fuel, smoke, grip);
        }

        protected override void Advance(in SimInput i)
        {
            float dt = Mathf.Max(i.dt, 1e-4f);
            _actAge += dt;
            if (i.next || _actAge > ActSeconds) { _act = (_act + 1) % Acts.Length; _actAge = 0f; _nextBang = 0.3f; subtitle = Acts[_act]; }
            for (int k = 0; k < 4; k++) Source(k, Vector3.one * -99f, 1f, Vector3.zero, 0f, 0f, 0f, 0f, 0f);

            var c = new Vector3(Room.x * 0.5f, 0f, Room.z * 0.5f);
            var ballTo = c + new Vector3(0f, 58f, 0f);
            bool flowing = _actAge < ActSeconds - 1.5f;                    // let the room clear a little between acts
            switch (_act)
            {
                case 0:
                    if (flowing) Source(0, c + new Vector3(Mathf.Sin(time * 2.1f) * 3f, 3f, Mathf.Cos(time * 1.7f) * 3f), 14f, new Vector3(0f, 30f, 0f), 0.06f, 3.4f, 8.5f, 0f, 3f);
                    break;
                case 1:
                    ballTo = c + new Vector3(38f, 17f, 30f);
                    _nextBang -= dt;
                    if (_nextBang <= 0f && flowing) { _nextBang = R(1.4f, 2.2f); _bang = 0.10f; _bangAt = c + new Vector3(R(-24f, 14f), R(18f, 52f), R(-24f, 14f)); }
                    break;
                case 2:
                    ballTo = c + new Vector3(-46f, 17f, 40f);
                    if (flowing) Source(0, c + new Vector3(0f, 3f, 0f), 16f, new Vector3(0f, 30f, 0f), 0.06f, 2.8f, 7.5f, 0f, 0f);
                    break;
                default:
                    ballTo = c + new Vector3(0f, 74f, 0f);
                    for (int k = 0; k < 3 && flowing; k++)
                    {
                        float a = k * 2.0944f + time * 0.35f;
                        var at = c + new Vector3(Mathf.Cos(a) * 46f, 16f, Mathf.Sin(a) * 46f);
                        Source(k, at, 8.5f, (c + Vector3.up * 84f - at).normalized * 150f, new[] { 0.95f, 0.56f, 0.10f }[k], 0.45f, 0f, 9f, 30f);
                    }
                    break;
            }

            var ro = ToCells(i.ray.origin);
            var rd = i.ray.direction;
            var under = ro + rd * Mathf.Max(0f, Vector3.Dot(c + Vector3.up * 70f - ro, rd));
            under = Vector3.Max(Vector3.Min(under, (Vector3)Room - Vector3.one * 16f), new Vector3(16f, 8f, 16f));
            if (i.hold)
            {
                _thrown = under;
                Vector3 along = new Vector3(rd.x, 0.25f, rd.z).normalized;
                Source(3, under, 7.5f, along * 150f, 0.06f, 9f, 26f, 0f, 22f);
            }
            if (i.burst) _throw = 0.12f;
            if (_throw > 0f) { _throw -= dt; Source(3, _thrown, 15f, Vector3.zero, 0.06f, 12f, 34f, 5f, 0f); }
            if (_bang > 0f) { _bang -= dt; Source(0, _bangAt, 13f, Vector3.zero, 0.06f, 12f, 34f, 6f, 0f); }

            float blend = 1f - Mathf.Exp(-dt * 1.6f);
            var before = _ball;
            _ball = Vector3.Lerp(_ball, ballTo + Vector3.up * (Mathf.Sin(time * 0.8f) * (_act == 0 || _act == 3 ? 5f : 0f)), blend);
            _paint = Mathf.Lerp(_paint, _act == 3 ? 1f : 0f, blend);
            _whirl = Mathf.Lerp(_whirl, _act == 2 ? 1f : 0f, blend);
            var ball = new Vector4(_ball.x, _ball.y, _ball.z, 16f);
            var key = new Vector3(-0.55f, 0.72f, -0.42f).normalized;

            // the pointer as wind: as fast as it sweeps across the middle of the room
            Vector3 right = i.view.inverse.GetColumn(0), up = i.view.inverse.GetColumn(1);
            float reach = Vector3.Dot(c + Vector3.up * 70f - ro, rd);
            Vector3 wave = (right * (i.delta.x / i.proj.m00) + up * (i.delta.y / i.proj.m11)) * (2f * reach / dt);
            wave = Vector3.ClampMagnitude(wave, 260f);
            cs.SetVector("_Wave", new Vector4(wave.x, wave.y, wave.z, Mathf.Clamp01(wave.magnitude / 60f) * 7f));
            cs.SetVector("_RayO", ro);
            cs.SetVector("_RayD", rd);
            cs.SetFloat("_Dt", dt);
            cs.SetVector("_Whirl", new Vector4(_whirl, 0f, 0f, 0f));
            cs.SetVector("_Ball", ball);
            cs.SetVector("_BallV", (_ball - before) / dt);
            cs.SetVector("_Key", key);
            cs.SetVectorArray("_From", _from);
            cs.SetVectorArray("_Aim", _aim);
            cs.SetVectorArray("_Feed", _feed);

            Bind(_carry, "_Vel", _vel); Bind(_carry, "_Gas", _gas); Bind(_carry, "_VelOut", _velB); Bind(_carry, "_GasOut", _gasB);
            Fill(_carry);
            Bind(_burn, "_Vel", _vel); Bind(_burn, "_Gas", _gas); Bind(_burn, "_First", _gasB); Bind(_burn, "_GasOut", _gasC); Bind(_burn, "_ExcessOut", _excess);
            Fill(_burn);
            (_gas, _gasC) = (_gasC, _gas);
            Swap(ref _vel, ref _velB);
            Bind(_curl, "_Vel", _vel); Bind(_curl, "_SpinOut", _spin);
            Fill(_curl);
            Bind(_push, "_Vel", _vel); Bind(_push, "_Gas", _gas); Bind(_push, "_Spin", _spin); Bind(_push, "_VelOut", _velB);
            Fill(_push);
            Swap(ref _vel, ref _velB);
            Bind(_pile, "_Vel", _vel); Bind(_pile, "_Excess", _excess); Bind(_pile, "_ExcessOut", _div);
            Fill(_pile);
            Bind(_relax, "_Pressure", _pressure); Bind(_relax, "_Divergence", _div);
            for (int k = 0; k < Sweeps * 2; k++)
            {
                cs.SetInt("_Odd", k & 1);
                Run(_relax, Room.x / 2, Room.y, Room.z);
            }
            Bind(_settle, "_Vel", _vel); Bind(_settle, "_PressureIn", _pressure); Bind(_settle, "_VelOut", _velB);
            Fill(_settle);
            Swap(ref _vel, ref _velB);

            Bind(_lamp, "_Gas", _gas); Bind(_lamp, "_ShadeOut", _shade);
            Run(_lamp, Room.x / 2, Room.y / 2, Room.z / 2);
            Bind(_spread, "_Gas", _gas); Bind(_spread, "_Glow", _glow); Bind(_spread, "_GlowOut", _glowB);
            Run(_spread, Room.x / 4, Room.y / 4, Room.z / 4);
            Swap(ref _glow, ref _glowB);
            Bind(_embers, "_Gas", _gas); Bind(_embers, "_Vel", _vel);
            cs.SetBuffer(_embers, "_Sparks", _sparks);
            Run(_embers, EmberCount);

            var eye = i.view.inverse;
            var toWorld = Matrix4x4.TRS(new Vector3(-Room.x * 0.5f, -Middle, -Room.z * 0.5f) / CellsPerUnit, Quaternion.identity, Vector3.one / CellsPerUnit);
            _trace.SetVector("_EyeO", ToCells(eye.GetColumn(3)));
            _trace.SetVector("_EyeX", (Vector3)eye.GetColumn(0) / i.proj.m00);
            _trace.SetVector("_EyeY", (Vector3)eye.GetColumn(1) / i.proj.m11);
            _trace.SetVector("_EyeZ", -(Vector3)eye.GetColumn(2));
            _trace.SetMatrix("_ViewProj", GL.GetGPUProjectionMatrix(i.proj, true) * i.view * toWorld);
            _trace.SetFloat("_Seed", time * 60f % 64f);
            _trace.SetFloat("_Paint", _paint);
            _trace.SetVector("_Ball", ball);
            _trace.SetVector("_Key", key);
            _trace.SetVector("_KeyCol", Vector4.Lerp(new Vector4(0.26f, 0.36f, 0.62f), new Vector4(2.7f, 2.6f, 2.5f), _paint));
            _trace.SetTexture("_Gas", _gas);
            _trace.SetTexture("_Vel", _vel);
            _trace.SetTexture("_Shade", _shade);
            _trace.SetTexture("_Glow", _glow);
            _trace.SetBuffer("_Embers", _sparks);
            _cmd.Clear();
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _trace, 0, MeshTopology.Triangles, 3);
            _cmd.DrawProcedural(Matrix4x4.identity, _trace, 1, MeshTopology.Triangles, 6, EmberCount);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        void Bind(int kernel, string name, RenderTexture t) => cs.SetTexture(kernel, name, t);
        void Fill(int kernel) => Run(kernel, Room.x, Room.y, Room.z);

        public override void Dispose()
        {
            Free(_vel, _velB, _gas, _gasB, _gasC, _spin, _pressure, _div, _excess, _shade, _glow, _glowB, _image);
            _sparks.Dispose();
            _cmd.Dispose();
        }
    }
}
