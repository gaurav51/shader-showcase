using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aeon
{
    /// <summary>An island where time is paint. Hold the mouse on a place and it ages; hold the other button and it grows young.</summary>
    public class AeonGame : MonoBehaviour
    {
        /// <summary>The island is drawn at this scale. Same as SCALE in Aeon.hlsl.</summary>
        public const float Scale = 0.6f;

        public Camera cam; public Light sun; public AeonHUD hud; public AeonAudio sound;
        public Material ground, sea, side, thing, glow;
        [Tooltip("Ages per second under the middle of the brush")] public float speed = 1.15f;

        public enum Phase { Title, Paint, Ages }
        public Phase phase { get; private set; }
        public int Found { get; private set; }
        public bool SelfPlay { get; private set; }
        public AeonWorld World { get; private set; }
        public AeonLife Life { get; private set; }
        public Vector3 Brush => _brush;

        public class Memory { public Vector2 at; public float when, held; public string name; public bool found; }
        public readonly Memory[] memories =
        {
            new() { at = new(-5.9f, 5.0f), when = 0.55f, name = "the first mountain rises" },
            new() { at = new(-12f, -4f), when = 2.55f, name = "something small opens its eyes" },
            new() { at = new(-7.6f, -5.6f), when = 4.72f, name = "the last afternoon of the giants" },
            new() { at = new(3.3f, -1.6f), when = 6.15f, name = "someone keeps the fire lit all night" },
            new() { at = new(6.6f, -3.6f), when = 7.25f, name = "a bell, heard across the whole valley" },
            new() { at = new(8.6f, -5.3f), when = 8.45f, name = "for one minute, every window is lit" },
            new() { at = new(9.6f, 3.6f), when = 9.55f, name = "the last ship does not look back" },
            new() { at = new(5.1f, -2.3f), when = 10.65f, name = "a tree stands where the market was" },
        };

        struct Front { public Vector2 at; public float r, reach, pace, from, to, age; }
        readonly List<Front> _fronts = new();
        readonly float[] _saved = new float[AeonWorld.Times * AeonWorld.Times];

        Vector3 _brush, _pivot; float _radius = 3.4f, _yaw = 25f, _pitch = 19f, _dist = 54f, _yawTo = 25f, _pitchTo = 19f, _distTo = 54f;
        float _clock, _mood = 6.35f, _dir, _last = 0f, _comet = -1f, _rocket = -1f, _finale = -1f, _tour, _tourHold; Vector4 _shock; bool _paused, _onLand; int _leg;
        Vector2 _tourAt = new(0, 0); Vector3 _cometTo, _rocketFrom;

        void Awake()
        {
            World = new AeonWorld(); Life = new AeonLife(World, thing, glow);
            // The first shore is wherever the young sea happens to end.
            Vector2 west = new Vector2(-1f, -0.33f).normalized; for (float r = 19f; r > 5f; r -= 0.05f) if (World.Height(west.x * r, west.y * r, 2.55f) > AeonWorld.Water(2.55f) - 0.1f) { memories[1].at = west * r; break; }
            Mesh disc = AeonMeshes.Disc(420), rim = AeonMeshes.Rim(720, 26);
            Part("Ground", disc, ground, true); Part("Sea", disc, sea, false); Part("Side", rim, side, true);
            hud.Build(cam); Enter(Phase.Title);
        }

        void Part(string name, Mesh m, Material mat, bool shadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(transform, false); go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy() { Life?.Dispose(); World?.Dispose(); }

        void Enter(Phase p)
        {
            if (p == Phase.Ages) System.Array.Copy(World.time, _saved, _saved.Length);
            Phase was = phase; phase = p; hud.Title(p == Phase.Title);
            if (p == Phase.Title) { SelfPlay = false; Found = 0; foreach (Memory m in memories) { m.found = false; m.held = 0f; } hud.Clear(); hud.Say(""); _distTo = 54f; _pitchTo = 19f; _comet = _rocket = _finale = -1f; _fronts.Clear(); }
            if (p == Phase.Paint && was == Phase.Title) { _distTo = 48f; _pitchTo = 28f; _fronts.Add(new Front { reach = 26f, pace = 11f, to = 0f }); hud.Say("Hold the mouse on the island. Time runs where you touch it.\nRight button runs it backward", 2.2f); sound.Bell(0); }
            if (p == Phase.Paint && was == Phase.Ages) { System.Array.Copy(_saved, World.time, _saved.Length); World.version++; hud.Say(Found == 8 ? "Every moment is still here. Paint as you like.\nV  all ages at once        N  begin again" : ""); }
            if (p == Phase.Ages) hud.Say(Found == 8 ? "Nothing is over. It is only somewhere else." : "All ages at once.   V  to return");
        }

        // ---- frame ----

        void Update()
        {
            var key = Keyboard.current; var mouse = Mouse.current; float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool Hit(Key k) => key != null && key[k].wasPressedThisFrame; bool Down(Key k) => key != null && key[k].isPressed;
            if (Hit(Key.M)) sound.muted = !sound.muted;
            if (phase != Phase.Title && (Hit(Key.P) || Hit(Key.Escape))) { _paused = !_paused; hud.Pause(_paused); }
            if (Hit(Key.N) && phase != Phase.Title) { _paused = false; hud.Pause(false); Enter(Phase.Title); }
            sound.quiet = _paused; if (_paused) dt = 0f;
            _clock += dt; _dir = 0f;

            Look(dt, mouse, Down);
            bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
            if (_paused) { }
            else if (phase == Phase.Title) { Spiral(); if (Hit(Key.T)) { Enter(Phase.Paint); SelfPlay = true; _leg = 0; _tour = 0f; } else if (click || Hit(Key.Space)) Enter(Phase.Paint); }
            else if (phase == Phase.Ages) { Spiral(); _finale += dt; if (Hit(Key.V) || (click && !SelfPlay) || (SelfPlay && _finale > 26f)) { if (SelfPlay && Found == 8) SelfPlay = false; Enter(Phase.Paint); } }
            else
            {
                if (Hit(Key.T)) { SelfPlay = !SelfPlay; _leg = 0; hud.Flash(SelfPlay ? "it paints by itself.   T  to take over" : "you hold the brush"); }
                if (Hit(Key.V)) { _finale = 0f; Enter(Phase.Ages); }
                else if (SelfPlay) Tour(dt);
                else
                {
                    if (mouse != null) { Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue()); ray.origin /= Scale; Aim(ray); }
                    if (_onLand && mouse != null) _dir = (mouse.leftButton.isPressed ? 1f : 0f) - (mouse.rightButton.isPressed ? 1f : 0f);
                    if (Down(Key.Q)) _radius *= Mathf.Exp(-dt * 1.4f); if (Down(Key.E)) _radius *= Mathf.Exp(dt * 1.4f); _radius = Mathf.Clamp(_radius, 1f, 9f);
                    if (_dir != 0f) Stroke(dt, _dir);
                    float all = (Down(Key.Space) ? 1f : 0f) - (Down(Key.X) ? 1f : 0f);
                    if (all != 0f) { _dir = all; float d = all * dt * speed * 0.8f; World.Paint(0, 0, 30, (x, z, t) => t + d); }
                }
                Remember(dt);
            }
            if (!_paused) Events(dt);
            World.Upload(dt); Shine(dt);
            Life.eye = cam.transform.position / Scale; Life.Draw(_clock);

            float age = World.TimeAt(_brush.x, _brush.z);
            sound.age = phase == Phase.Paint ? age : _mood; sound.run = Mathf.MoveTowards(sound.run, _dir, dt * 5f); sound.all = phase != Phase.Paint;
            hud.Tick(dt, this, age, phase == Phase.Paint ? Hover(age) : "");
        }

        void Look(float dt, Mouse mouse, System.Func<Key, bool> down)
        {
            if (phase != Phase.Title && !_paused)
            {
                _yawTo += ((down(Key.A) || down(Key.LeftArrow) ? 1f : 0f) - (down(Key.D) || down(Key.RightArrow) ? 1f : 0f)) * 60f * dt; _pitchTo += ((down(Key.W) || down(Key.UpArrow) ? 1f : 0f) - (down(Key.S) || down(Key.DownArrow) ? 1f : 0f)) * 40f * dt;
                if (mouse != null)
                {
                    if (mouse.middleButton.isPressed) { Vector2 d = mouse.delta.ReadValue(); _yawTo += d.x * 0.2f; _pitchTo -= d.y * 0.15f; }
                    _distTo *= Mathf.Exp(-Mathf.Clamp(mouse.scroll.ReadValue().y, -3f, 3f) * 0.09f);
                }
            }
            if (phase != Phase.Paint || SelfPlay) _yawTo += dt * (phase == Phase.Paint ? 2.6f : 3.2f);
            _pitchTo = Mathf.Clamp(_pitchTo, 7f, 80f); _distTo = Mathf.Clamp(_distTo, 8f, 62f);
            float k = 1f - Mathf.Exp(-dt * 6f); _yaw = Mathf.Lerp(_yaw, _yawTo, k); _pitch = Mathf.Lerp(_pitch, _pitchTo, k); _dist = Mathf.Lerp(_dist, _distTo, k);
            float near = AeonWorld.Smooth(46f, 14f, _dist); Vector3 to = phase == Phase.Paint ? new Vector3(_brush.x, Mathf.Max(_brush.y, 0f), _brush.z) * near : Vector3.zero; to.y -= 2.6f * (1f - near);
            _pivot = Vector3.Lerp(_pivot, to, 1f - Mathf.Exp(-dt * (SelfPlay ? 0.9f : 1.6f)));
            Quaternion q = Quaternion.Euler(_pitch, _yaw, 0f); Vector3 at = _pivot - q * Vector3.forward * _dist;
            float floor = World.Height(at.x, at.z, World.TimeAt(at.x, at.z)) + 0.6f; if (new Vector2(at.x, at.z).magnitude < 20f && at.y < floor) at.y = floor;
            cam.transform.SetPositionAndRotation(at * Scale, Quaternion.LookRotation(_pivot - at, Vector3.up));
        }

        /// <summary>Walks the ray until it meets land or sea as they are now, each point in its own age.</summary>
        void Aim(Ray ray)
        {
            _onLand = false; float t = 2f, step = 0.6f;
            for (int i = 0; i < 220; i++)
            {
                Vector3 p = ray.GetPoint(t); float r2 = p.x * p.x + p.z * p.z;
                if (r2 < 400f) { float age = World.TimeAt(p.x, p.z), y = Mathf.Max(World.Height(p.x, p.z, age), AeonWorld.Water(age)); if (p.y < y) { if (step < 0.03f) { _brush = p; _onLand = true; return; } t -= step; step *= 0.25f; } }
                if (p.y < -6f) return; t += step;
            }
        }

        void Stroke(float dt, float dir)
        {
            // Time thickens near a moment worth remembering, so it is hard to rush past one.
            float slow = 1f;
            foreach (Memory m in memories)
            {
                if (m.found || (m.at - new Vector2(_brush.x, _brush.z)).magnitude > _radius) continue;
                float d = (World.TimeAt(m.at.x, m.at.y) - m.when) / 0.28f; slow = Mathf.Min(slow, 1f - 0.8f * Mathf.Exp(-d * d));
            }
            float bx = _brush.x, bz = _brush.z, r = _radius, a = dir * dt * speed * slow;
            World.Paint(bx, bz, r, (x, z, t) => { float d = Mathf.Sqrt((x - bx) * (x - bx) + (z - bz) * (z - bz)) / r; return d >= 1f ? t : t + a * AeonWorld.Smooth(1f, 0.30f, d); });
        }

        void Spiral()
        {
            float turn = _clock * 0.011f;
            World.Paint(0, 0, 30, (x, z, t) => { float r = Mathf.Sqrt(x * x + z * z); return 12f * Mathf.Repeat(Mathf.Atan2(z, x) / (2f * Mathf.PI) + r * 0.006f - turn, 1f); });
        }

        void Remember(float dt)
        {
            for (int i = 0; i < 8; i++)
            {
                Memory m = memories[i]; float t = World.TimeAt(m.at.x, m.at.y); if (m.found) continue;
                m.held = Mathf.Abs(t - m.when) < 0.15f && _fronts.Count == 0 ? m.held + dt : 0f; if (m.held < 0.3f) continue;
                m.found = true; Found++; sound.Bell(i); hud.Remember(i, m.name, Tint(m.when)); _shock = new Vector4(m.at.x, m.at.y, 0f, 1f);
                if (i == 2) Comet(m.at); if (i == 6) Launch(m.at);
                if (Found == 1) hud.Say("Eight moments are hidden here. A blue light is still to come. An amber one has passed.", 3f, 12f);
                if (Found == 8) _finale = -5f;
            }
            if (Found == 8 && _finale < 0f && _finale > -9f && _finale != -1f) { _finale += dt; if (_finale >= -1.05f) { _finale = 0f; Enter(Phase.Ages); } }
        }

        void Comet(Vector2 at) { _comet = 0f; _cometTo = new Vector3(at.x, World.Height(at.x, at.y, 4.7f), at.y); }
        void Launch(Vector2 at) { _rocket = 0f; _rocketFrom = new Vector3(at.x, World.Height(at.x, at.y, 9.5f), at.y); }

        void Events(float dt)
        {
            for (int i = phase == Phase.Paint ? _fronts.Count - 1 : -1; i >= 0; i--)
            {
                Front f = _fronts[i]; f.age += dt; f.r = f.age * f.pace; float r = f.r, reach = f.reach, from = f.from, to = f.to, k = 1f - Mathf.Exp(-dt * 2.6f); Vector2 c = f.at; bool wipe = from == 0f;
                World.Paint(c.x, c.y, Mathf.Min(r, reach), (x, z, t) => { float d = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y)); if (d > r || d > reach) return t; return wipe ? (r - d > 0.7f ? to : t) : t > from && t < to ? Mathf.Lerp(t, to + 0.02f, k * AeonWorld.Smooth(reach, reach * 0.6f, d)) : t; });
                _fronts[i] = f; if (r > reach + (wipe ? 1f : 22f)) _fronts.RemoveAt(i);
            }
            if (_comet >= 0f)
            {
                _comet += dt; const float fall = 1.5f; Vector3 from = _cometTo + new Vector3(-9f, 21f, 12f);
                if (_comet < fall) { Vector3 p = Vector3.Lerp(from, _cometTo, _comet / fall), d = (from - _cometTo).normalized; Life.Line(p, p + d * 6f, 0.34f, new Color(3f, 1.4f, 0.5f)); Life.Line(p, p + d * 2.4f, 0.16f, new Color(6f, 5f, 4f)); Life.Dot(p, 1.5f, new Color(5f, 3f, 1.4f)); }
                else if (_comet - dt < fall) { _shock = new Vector4(_cometTo.x, _cometTo.z, 0f, 3f); _fronts.Add(new Front { at = new(_cometTo.x, _cometTo.z), reach = 9f, pace = 5f, from = 3.2f, to = 5.1f }); sound.Boom(); }
                else { float a = _comet - fall; Life.Dot(_cometTo + Vector3.up * (0.4f + a * 0.5f), 2f + a * 2.6f, new Color(5f, 2.4f, 0.9f) * Mathf.Exp(-a * 2.2f)); if (a > 5f) _comet = -1f; }
            }
            Life.Rocket(Vector3.zero, 0f, 0f);
            if (_rocket >= 0f)
            {
                _rocket += dt; float h = 0.55f * _rocket * _rocket * Mathf.Clamp01(_rocket * 0.4f), wob = Mathf.Sin(_clock * 31f) * 0.12f; Vector3 p = _rocketFrom + Vector3.up * h;
                Life.Rocket(p, 0.95f, 9.4f); Life.Line(p + Vector3.up * 0.1f, p - Vector3.up * (0.8f + Mathf.Min(h, 2.4f)), 0.20f + wob * 0.1f, new Color(4f, 2.2f, 0.9f)); Life.Line(p, p - Vector3.up * Mathf.Min(h, 9f), 0.09f, new Color(0.7f, 0.5f, 0.4f)); Life.Dot(p, 0.7f + wob, new Color(3f, 1.8f, 0.8f));
                if (h > 40f) _rocket = -1f;
            }
            if (_shock.w > 0f) { _shock.z += dt * 6.5f; _shock.w = Mathf.Max(0f, _shock.w - dt * 0.55f); }

            if (phase != Phase.Paint) return;
            foreach (Memory m in memories)
            {
                float t = World.TimeAt(m.at.x, m.at.y), y = Mathf.Max(World.Height(m.at.x, m.at.y, t), AeonWorld.Water(t)); var p = new Vector3(m.at.x, y, m.at.y);
                if (m.found) { Life.Dot(p + Vector3.up * (2.9f + 0.08f * Mathf.Sin(_clock * 1.3f + m.when)), 0.22f, new Color(2.4f, 1.7f, 0.7f)); continue; }
                float off = m.when - t; Color c = Color.Lerp(new Color(2.2f, 2.0f, 1.6f), off > 0f ? new Color(0.12f, 0.42f, 1.3f) : new Color(1.3f, 0.45f, 0.08f), AeonWorld.Smooth(0.1f, 0.8f, Mathf.Abs(off)));
                float beat = 0.75f + 0.25f * Mathf.Sin(_clock * 2.2f + m.when * 5f); Life.Line(p, p + Vector3.up * 2.9f, 0.075f, c * beat); Life.Dot(p + Vector3.up * 2.95f, 0.26f, c * beat);
            }
            if (_dir != 0f)
            {
                // motes rise when time runs on and sink when it runs back
                for (int i = 0; i < 90; i++)
                {
                    float h = Mathf.Repeat(Mathf.Sin(i * 12.99f) * 43758.5f, 1f), g = Mathf.Repeat(Mathf.Sin(i * 78.23f) * 24634.6f, 1f), life = Mathf.Repeat(_clock * (0.35f + 0.3f * g) * _dir + h, 1f), a = i * 2.4f + _clock * 0.9f * _dir, r = Mathf.Min(_radius, 9f) * Mathf.Sqrt(h) * 0.95f;
                    Life.Dot(new Vector3(_brush.x + Mathf.Cos(a) * r, _brush.y + life * 2.6f, _brush.z + Mathf.Sin(a) * r), 0.035f + 0.03f * g, (_dir > 0 ? new Color(1.8f, 1.1f, 0.4f) : new Color(0.4f, 0.9f, 1.8f)) * Mathf.Sin(life * Mathf.PI));
                }
            }
        }

        void Tour(float dt)
        {
            // Visit each moment in order. On the way the brush keeps running, which leaves a trail of ages behind it.
            while (_leg < 8 && memories[_leg].found) { _leg++; _tourHold = 0f; }
            _tour += dt; if (_leg >= 8 || _fronts.Count > 0) return;
            Memory m = memories[_leg]; Vector2 to = m.at + new Vector2(Mathf.Cos(_tour * 1.1f), Mathf.Sin(_tour * 1.3f)) * 1.1f;
            _tourAt = Vector2.MoveTowards(_tourAt, to, dt * 4.5f); float age = World.TimeAt(_tourAt.x, _tourAt.y);
            _brush = new Vector3(_tourAt.x, Mathf.Max(World.Height(_tourAt.x, _tourAt.y, age), AeonWorld.Water(age)), _tourAt.y); _onLand = true; _radius = Mathf.Lerp(_radius, 7.4f + 1.4f * Mathf.Sin(_tour * 0.37f), dt);
            _distTo = 40f + 11f * Mathf.Sin(_tour * 0.13f + 1.2f); _pitchTo = 27f + 7f * Mathf.Sin(_tour * 0.17f);
            float off = m.when - World.TimeAt(m.at.x, m.at.y); bool near = (_tourAt - m.at).magnitude < 2.5f;
            _tourHold = near ? _tourHold + dt : 0f; _dir = !near ? 0.6f : Mathf.Abs(off) < 0.06f ? 0f : Mathf.Sign(off); if (_dir != 0f) Stroke(dt, _dir * (near ? 1f : 0.35f));
        }

        string Hover(float age)
        {
            foreach (Memory m in memories)
            {
                if ((m.at - new Vector2(_brush.x, _brush.z)).magnitude > 1.7f) continue; if (m.found) return m.name;
                float off = m.when - World.TimeAt(m.at.x, m.at.y); return Mathf.Abs(off) < 0.3f ? "almost" : off > 0f ? (off > 2.5f ? "something will happen here, much later" : "something will happen here, later") : (off < -2.5f ? "something happened here, long before" : "something happened here, before");
            }
            return "";
        }

        // ---- light ----

        static Color C(float r, float g, float b) => new(r, g, b);
        static readonly Color[] Top = { C(.05f, .01f, .02f), C(.05f, .05f, .06f), C(.08f, .12f, .18f), C(.09f, .20f, .32f), C(.08f, .22f, .36f), C(.16f, .28f, .44f), C(.11f, .24f, .42f), C(.09f, .18f, .36f), C(.045f, .07f, .20f), C(.02f, .035f, .13f), C(.08f, .19f, .25f), C(.14f, .06f, .06f), C(.08f, .01f, .01f) };
        static readonly Color[] Low = { C(.42f, .10f, .03f), C(.26f, .18f, .15f), C(.32f, .36f, .40f), C(.48f, .52f, .42f), C(.68f, .50f, .30f), C(.58f, .68f, .78f), C(.64f, .56f, .44f), C(.78f, .50f, .30f), C(.62f, .28f, .26f), C(.13f, .25f, .44f), C(.50f, .56f, .42f), C(.70f, .42f, .26f), C(.72f, .16f, .06f) };
        static readonly Color[] Ray = { C(1.5f, .55f, .28f), C(.9f, .72f, .58f), C(1.15f, 1.15f, 1.15f), C(2.0f, 1.7f, 1.2f), C(2.4f, 1.7f, 1.05f), C(1.8f, 1.85f, 2.0f), C(2.3f, 1.9f, 1.4f), C(2.4f, 1.65f, 1.0f), C(1.5f, .85f, .65f), C(.75f, .85f, 1.25f), C(1.9f, 1.75f, 1.3f), C(2.4f, 1.45f, .90f), C(2.2f, .55f, .25f) };
        static readonly float[] High = { 24, 30, 40, 38, 28, 26, 40, 24, 16, 34, 36, 22, 14 };
        static readonly float[] Stars = { .7f, .1f, 0, 0, 0, 0, 0, .1f, .6f, 1f, .1f, .25f, .8f };
        static readonly Vector4[] GroundLow = { C(.03f, .02f, .02f), C(.10f, .085f, .08f), C(.21f, .17f, .13f), C(.15f, .23f, .07f), C(.11f, .24f, .06f), C(.74f, .80f, .90f), C(.27f, .34f, .10f), C(.31f, .34f, .11f), C(.21f, .27f, .11f), C(.13f, .25f, .13f), C(.13f, .25f, .08f), C(.60f, .40f, .22f), C(.32f, .11f, .06f) };
        static readonly Vector4[] GroundHigh = { C(.05f, .035f, .03f), C(.15f, .13f, .12f), C(.27f, .23f, .19f), C(.30f, .26f, .20f), C(.33f, .27f, .20f), C(.34f, .38f, .44f), C(.36f, .32f, .27f), C(.38f, .33f, .28f), C(.36f, .33f, .30f), C(.32f, .32f, .33f), C(.28f, .29f, .23f), C(.47f, .23f, .12f), C(.22f, .07f, .04f) };

        public static Color Tint(float t) { Color c = Pick(Low, t) + Pick(Ray, t) * 0.18f; float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); return c / m; }
        static Color Pick(Color[] a, float t) { t = Mathf.Clamp(t, 0f, 11.999f); int i = (int)t; return Color.LerpUnclamped(a[i], a[i + 1], t - i); }
        static float Pick(float[] a, float t) { t = Mathf.Clamp(t, 0f, 11.999f); int i = (int)t; return Mathf.Lerp(a[i], a[i + 1], t - i); }

        void Shine(float dt)
        {
            float mean = 0f; for (int i = 0; i < 64; i++) { float a = i * 2.4f, r = 17f * Mathf.Sqrt((i + 0.5f) / 64f); mean += World.TimeAt(Mathf.Cos(a) * r, Mathf.Sin(a) * r) / 64f; }
            float want = phase == Phase.Paint ? Mathf.Lerp(mean, World.TimeAt(_brush.x, _brush.z), 0.55f) : 6.35f;
            _mood = Mathf.Lerp(_mood, want, 1f - Mathf.Exp(-dt * 1.6f));
            Color ray = Pick(Ray, _mood); float big = Mathf.Lerp(0.030f, 0.20f, AeonWorld.Smooth(10.6f, 12f, _mood));
            // The sun keeps its place relative to the camera's side of the island, so shadows always fall across the view.
            sun.transform.rotation = Quaternion.Euler(Pick(High, _mood), _yaw + 128f, 0f); float peak = Mathf.Max(ray.r, Mathf.Max(ray.g, ray.b)); sun.color = ray / peak; sun.intensity = peak;
            Shader.SetGlobalVector("_AeonTop", Pick(Top, _mood)); Shader.SetGlobalVector("_AeonHorizon", Pick(Low, _mood)); Shader.SetGlobalVector("_AeonSun", new Vector4(ray.r, ray.g, ray.b, big)); Shader.SetGlobalFloat("_AeonStars", Pick(Stars, _mood));
            Shader.SetGlobalTexture("_AeonTime", World.timeTex); Shader.SetGlobalTexture("_AeonLand", World.landTex); Shader.SetGlobalFloatArray("_AeonWater", AeonWorld.Sea);
            Shader.SetGlobalVectorArray("_AeonLow", GroundLow); Shader.SetGlobalVectorArray("_AeonHigh", GroundHigh); Shader.SetGlobalVector("_AeonTown", new Vector4(AeonWorld.Town.x, AeonWorld.Town.y, 0f, AeonWorld.Block));
            Shader.SetGlobalFloat("_AeonClock", _clock); Shader.SetGlobalVector("_AeonShock", _shock);
            bool show = phase == Phase.Paint && (_onLand || SelfPlay); Color c = _dir < 0f ? new Color(0.35f, 0.8f, 1.6f) : new Color(1.6f, 1.0f, 0.4f);
            Shader.SetGlobalVector("_AeonBrush", new Vector4(_brush.x, _brush.y, _brush.z, _radius)); Shader.SetGlobalVector("_AeonBrushTint", new Vector4(c.r, c.g, c.b, show ? (_dir != 0f ? 1f : 0.45f) : 0f));
        }
    }
}
