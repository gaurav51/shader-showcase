using UnityEngine;
using UnityEngine.InputSystem;

namespace Ana
{
    /// <summary>
    /// A walk through a world with four directions of space. The player has a position on three-dimensional ground
    /// and a 3D orientation there, so "ana" and "kata" are as real as left and right. The screen shows one slice.
    /// </summary>
    public class AnaGame : MonoBehaviour
    {
        public Camera cam;
        public Material trace, view;
        public AnaHUD hud;
        public AnaAudio sound;
        [Tooltip("Lines ray traced per frame. Lowered automatically when the frame rate drops.")] public int traceLines = 864;
        [Tooltip("Largest picture built from them, in lines")] public int maxLines = 1440;
        public bool adaptive = true;
        [Tooltip("Mouse look, degrees per pixel")] public float look = 0.09f;

        public enum Phase { Title, Walk, Beyond }
        public Phase phase { get; private set; }
        public int Found { get; private set; }
        public Vector3 Place => _q;
        public float Height => _y;
        public bool SelfPlay { get; private set; }
        public float RenderScale => _scale;

        const float EyeHeight = 1.7f, WalkSpeed = 8f, RunSpeed = 17f;

        static readonly Color[] Tints =
        {
            new(1f, 0.62f, 0.25f), new(0.35f, 0.75f, 1f), new(1f, 0.32f, 0.45f), new(0.45f, 1f, 0.72f), new(1f, 0.55f, 0.9f), new(0.85f, 0.80f, 1f),
        };
        static readonly string[] Hints =
        {
            "Six perfect shapes exist in four dimensions, and nobody has ever seen one.\nWalk to the light.",
            "The next one is sealed in stone. There is no door.\nHold  E  to step ana until the dome is gone. Walk to its centre. Hold  Q  to come back.",
            "From here it is a cliff. Along ana it is a gentle slope.\nGo ana until the tower sinks into the ground, stand on it, and climb back kata.",
            "An island with no bridge. The bridge runs along ana, across your line of sight.\nHold the right mouse button and push up to turn your eyes into the fourth direction.",
            "This one drifts through the fourth direction. Go kata, into the embers, and keep pace with it.",
            "You weigh less than you did. Hold  SPACE  and rise.",
        };
        static readonly string[] Names = { "the 5-cell", "the tesseract", "the 16-cell", "the 24-cell", "the 120-cell", "the 600-cell" };

        // One route through every puzzle. mode: 0 face the way you go, 1 turn into ana, 2 keep looking at the shape
        static readonly (int stage, Vector3 to, int mode)[] Route =
        {
            (0, new(0, 0, 38), 0),
            (1, new(34, 0, 52), 0), (1, new(34, 13, 52), 2), (1, new(55, 13, 70), 0), (1, new(55, 0, 70), 2),
            (2, new(55, 13, 70), 2), (2, new(20, 13, 88), 0), (2, new(-30, 20, 95), 0), (2, new(-34, 96, 95), 2), (2, new(-60, 96, 95), 0), (2, new(-60, 20, 95), 2),
            (3, new(-60, 94, 95), 2), (3, new(-10, 80, 135), 0), (3, new(40, 68, 190), 0), (3, new(40, 150, 190), 1),
            (4, new(40, 68, 190), 1), (4, new(0, 40, 120), 0), (4, new(-45, -70, 45), 2), (4, new(-70, -75, 30), 0),
            (5, new(-20, 0, 60), 2), (5, new(0, 0, 150), 0),
        };

        struct Shape { public Vector3 q; public float y, r; public bool held; }
        readonly Shape[] _shapes = new Shape[6];
        readonly Vector4[] _shapeV = new Vector4[6], _tintV = new Vector4[6], _moons = new Vector4[5], _moonTint = new Vector4[5];
        readonly Matrix4x4[] _spin = new Matrix4x4[6];

        Vector3 _q, _vel; float _y, _vy, _pitch, _t, _shock = 999f, _pull, _still, _beyond, _phaseTime;
        Quaternion _rot = Quaternion.identity;
        Vector4 _shockAt; Color _shockTint, _fade = Color.white;
        bool _grounded, _paused, _cut = true, _sawTurn, _finished, _held;
        int _step, _frame;
        Vector2 _turn; Matrix4x4 _turn4 = Matrix4x4.identity;
        RenderTexture _raw, _a, _b; float _scale = 1f, _avg = 1f / 60f; int _warm;
        Texture3D _noise, _trees; Vector4[] _normals;
        Vector4 _eye0, _right0, _up0, _fwd0;

        void Awake()
        {
            trace = Instantiate(trace); view = Instantiate(view);
            _noise = AnaWorld.MakeNoise(); _trees = AnaWorld.MakeTrees(); _normals = AnaWorld.MakeNormals();
            var quad = new Mesh { vertices = new Vector3[] { new(-1, -1), new(3, -1), new(-1, 3) }, triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f) };
            var go = new GameObject("View", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(cam.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = quad;
            go.GetComponent<MeshRenderer>().sharedMaterial = view;
            hud.Build(cam);

            Color[] moon = { new(1f, 0.78f, 0.62f), new(0.62f, 0.82f, 1f), new(0.75f, 0.60f, 1f), new(1f, 0.42f, 0.25f), new(0.75f, 1f, 0.92f) };
            Vector4[] at = { new(-360, 5, 760, 150), new(330, 80, 800, 95), new(60, 165, 880, 170), new(420, -80, 700, 135), new(-560, 120, 500, 80) };
            float[] up = { 250, 330, 330, 210, 380 };
            for (int i = 0; i < 5; i++) { _moons[i] = at[i]; _moonTint[i] = new Vector4(moon[i].r, moon[i].g, moon[i].b, up[i]); }
            Enter(Phase.Title);
        }

        void OnDestroy()
        {
            Free();
            foreach (Object o in new Object[] { _noise, _trees, trace, view }) if (o) Destroy(o);
            Hold(false);
        }

        void Free() { foreach (var t in new[] { _raw, _a, _b }) if (t) { t.Release(); Destroy(t); } _raw = _a = _b = null; }

        // ---- story ----

        void ResetShapes()
        {
            Found = 0; _step = 0; _finished = false;
            Vector4[] at = { new(0, 0, 38, 5f), new(55, 0, 70, 5.4f), new(-60, 20, 95, 40.4f), new(40, 150, 190, 5.4f), new(-70, -75, 30, 5.6f), new(0, 0, 150, 95f) };
            for (int i = 0; i < 6; i++) _shapes[i] = new Shape { q = at[i], y = at[i].w, r = i == 5 ? 18f : i == 0 ? 3f : 2.5f };
        }

        void Enter(Phase p)
        {
            phase = p; _phaseTime = 0f; _cut = true; _vel = Vector3.zero; _vy = 0f;
            if (p == Phase.Title) { ResetShapes(); SelfPlay = false; _fade = Color.black; hud.Title(true); hud.Say(""); }
            if (p == Phase.Walk)
            {
                hud.Title(false); _fade = Found > 0 ? Color.white : Color.black;
                _q = new Vector3(0, 0, -6); _y = AnaWorld.Floor(_q); _rot = Quaternion.identity; _pitch = Found > 0 ? 0f : 9f;
                hud.Say(_finished ? "The world is still here. You can fly now, in every direction.\nN  begins again" : Hints[0]);
            }
            if (p == Phase.Beyond) { _fade = Color.white; _beyond = 0f; hud.Say(""); }
            sound.beyond = p == Phase.Beyond;
        }

        void Collect(int i)
        {
            _shapes[i].held = true; Found++;
            _shockAt = new Vector4(_shapes[i].q.x, _shapes[i].q.y, _shapes[i].q.z, 0f); _shockTint = Tints[i]; _shock = 0f;
            sound.Bell(i);
            hud.Collect(i, Tints[i], Names[i]);
            if (i == 5) { _finished = true; Enter(Phase.Beyond); return; }
            hud.Say(Hints[Next()], 3.5f);
        }

        int Next() { for (int i = 0; i < 6; i++) if (!_shapes[i].held) return i; return 5; }
        bool CanFly => Found >= 5;

        // ---- frame ----

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            var key = Keyboard.current; var mouse = Mouse.current;
            if (key != null)
            {
                if (key.mKey.wasPressedThisFrame) sound.muted = !sound.muted;
                if (key.escapeKey.wasPressedThisFrame || key.pKey.wasPressedThisFrame) { _paused = !_paused; hud.Pause(_paused); Hold(!_paused && phase != Phase.Title); }
            }
            if (_paused)
            {
                if (mouse != null && mouse.leftButton.wasPressedThisFrame) Resume(); dt = 0f;
                if (key != null && key.nKey.wasPressedThisFrame) { Resume(); Enter(Phase.Title); Hold(false); }
                if (key != null && key.tKey.wasPressedThisFrame && phase == Phase.Walk) { Resume(); SelfPlay = false; }     // Walk sees the same key press and starts it
            }
            _t += dt; _phaseTime += dt; _shock += dt * 34f;
            _fade.a = Mathf.MoveTowards(_fade.a, 0f, dt * (phase == Phase.Beyond ? 0.45f : 0.8f));

            if (!_paused)
            {
                if (phase == Phase.Title) Drift(dt, key, mouse);
                else if (phase == Phase.Walk) Walk(dt, key, mouse);
                else Beyond(dt, key, mouse);
            }
            MoveShapes(dt);
            hud.Tick(dt, this, Guide());
            sound.ana = _q.y; sound.rush = _pull; sound.found = Found; sound.quiet = _paused;
        }

        void Resume() { _paused = false; hud.Pause(false); Hold(phase != Phase.Title); }

        void Hold(bool on) { _held = on; Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

        void Drift(float dt, Keyboard key, Mouse mouse)
        {
            // The title sways slowly along ana, so the first thing you see is hills breathing in and out of existence.
            float s = _t * 0.12f, ana = 34f * Mathf.Sin(s);
            _q = new Vector3(-14f + 5f * Mathf.Sin(_t * 0.05f), ana, -20f);
            _y = Mathf.Lerp(_phaseTime < 0.1f ? 10f : _y, Mathf.Max(AnaWorld.Ground(_q, 4), 0f) + 5.5f, 1f - Mathf.Exp(-dt));
            _rot = Quaternion.Euler(0f, 6f + 7f * Mathf.Sin(_t * 0.07f), 0f); _pitch = 7f;
            _pull = Mathf.Abs(Mathf.Cos(s)) * 0.35f;
            bool self = key != null && key.tKey.wasPressedThisFrame;
            if (!self && !(key != null && key.spaceKey.wasPressedThisFrame) && !(mouse != null && mouse.leftButton.wasPressedThisFrame)) return;
            SelfPlay = self; Hold(true); Enter(Phase.Walk);
        }

        void Walk(float dt, Keyboard key, Mouse mouse)
        {
            Vector3 want = Vector3.zero; float lift = 0f; bool run = false;
            if (key != null)
            {
                if (key.tKey.wasPressedThisFrame) { SelfPlay = !SelfPlay; _step = 0; hud.Flash(SelfPlay ? "it walks by itself.  T  to take over" : "you walk"); }
                if (key.nKey.wasPressedThisFrame) { Enter(Phase.Title); Hold(false); return; }
            }
            if (SelfPlay) want = Autopilot(dt, ref lift, ref run);
            else if (key != null)
            {
                float A(UnityEngine.InputSystem.Controls.KeyControl p, UnityEngine.InputSystem.Controls.KeyControl n) => (p.isPressed ? 1f : 0f) - (n.isPressed ? 1f : 0f);
                Vector2 move = new(Mathf.Clamp(A(key.dKey, key.aKey) + A(key.rightArrowKey, key.leftArrowKey), -1, 1), Mathf.Clamp(A(key.wKey, key.sKey) + A(key.upArrowKey, key.downArrowKey), -1, 1));
                want = _rot * Vector3.ClampMagnitude(new Vector3(move.x, A(key.eKey, key.qKey), move.y), 1f);
                run = key.leftShiftKey.isPressed; lift = key.spaceKey.isPressed ? 1f : 0f;
                Vector2 d = mouse != null && _held ? mouse.delta.ReadValue() * look : Vector2.zero;
                bool turning = mouse != null && mouse.rightButton.isPressed;
                float into = (turning ? d.y : 0f) + A(key.cKey, key.zKey) * 60f * dt;
                if (Mathf.Abs(into) > 0.01f) _sawTurn = true;
                _rot = _rot * Quaternion.Euler(-into, d.x, 0f);
                if (!turning) _pitch = Mathf.Clamp(_pitch + d.y, -85f, 85f);
                if (key.rKey.isPressed) _rot = Quaternion.Slerp(_rot, Straight(_rot), 1f - Mathf.Exp(-dt * 6f));
            }
            _rot = Quaternion.Normalize(_rot);

            // Ana is quicker than walking: there is less to look at on the way and more to look at around you.
            Vector3 up = _rot * Vector3.up;
            Vector3 speed = want * (run ? RunSpeed : WalkSpeed); speed += up * Vector3.Dot(speed, up) * 0.25f;
            _vel = Vector3.Lerp(_vel, speed, 1f - Mathf.Exp(-dt * (_grounded ? 9f : 3f)));
            Move(_vel * dt);

            float floor = AnaWorld.Floor(_q); if (CanFly) floor = Mathf.Max(floor, 0.3f);
            if (CanFly && lift != 0f) _vy = Mathf.Lerp(_vy, lift * 15f, 1f - Mathf.Exp(-dt * 2.5f));
            else if (lift > 0f && _grounded) { _vy = 6.5f; _grounded = false; }
            else _vy -= (CanFly ? 3f : 13f) * dt;
            if (CanFly) _vy = Mathf.Max(_vy, -7f);
            _y += _vy * dt;
            bool follow = _grounded && _vy <= 0f && _y - floor < 0.6f;
            if (_y <= floor || follow) { _y = _y < floor ? Mathf.Lerp(_y, floor, 1f - Mathf.Exp(-dt * 22f)) : floor; if (_y < floor - 0.8f) _y = floor - 0.8f; _vy = 0f; _grounded = true; }
            else _grounded = false;

            _pull = Mathf.Lerp(_pull, Mathf.Abs(_vel.y) / 12f + (_sawTurn ? 0.1f * Mathf.Abs((_rot * Vector3.forward).y) : 0f), 1f - Mathf.Exp(-dt * 4f));
            for (int i = 0; i < 6; i++)
            {
                if (_shapes[i].held || (i == 5 && !CanFly)) continue;
                Vector3 d = _shapes[i].q - _q; float h = _shapes[i].y - (_y + EyeHeight);
                if (d.sqrMagnitude + h * h < Mathf.Pow(_shapes[i].r + 1.4f, 2f)) { Collect(i); break; }
            }
        }

        /// <summary>The nearest orientation whose fourth axis is ana again.</summary>
        static Quaternion Straight(Quaternion r)
        {
            Vector3 f = r * Vector3.forward; f.y = 0f;
            if (f.sqrMagnitude < 0.02f) f = Vector3.Cross(r * Vector3.right, Vector3.up);
            return Quaternion.LookRotation(f, Vector3.up);
        }

        void Move(Vector3 d)
        {
            int n = Mathf.CeilToInt(d.magnitude / 0.25f);
            for (int i = 0; i < n; i++)
            {
                Vector3 s = d / n;
                if (Free(_q + s)) { _q += s; continue; }
                bool any = false;
                for (int a = 0; a < 3; a++) { Vector3 c = Vector3.zero; c[a] = s[a]; if (c[a] != 0f && Free(_q + c)) { _q += c; any = true; } }
                if (!any) { _vel *= 0.5f; return; }
            }
        }

        bool Free(Vector3 q)
        {
            if (AnaWorld.InWall(q, _y) && !AnaWorld.InWall(_q, _y)) return false;
            float f = AnaWorld.Floor(q);
            // an arm's length from the tower, unless you are on top of it
            if (AnaWorld.TowerTop(q, 1.2f) - _y > 0.9f && AnaWorld.TowerTop(_q, 1.2f) - _y <= 0.9f) return false;
            return CanFly ? f - _y < 1.2f : f > -0.9f && f - _y < 0.55f;
        }

        Vector3 Autopilot(float dt, ref float lift, ref bool run)
        {
            int next = Next();
            if (_finished) { _rot *= Quaternion.Euler(0, 6f * dt, 0); lift = _y < 45f ? 0.6f : 0.05f; return (_rot * new Vector3(0, 0.5f, 0.6f)); }
            while (_step < Route.Length - 1 && Route[_step].stage < next) _step++;
            var leg = Route[_step];
            bool last = _step == Route.Length - 1 || Route[_step + 1].stage != leg.stage;
            Vector3 to = last ? _shapes[leg.stage].q : leg.to, d = to - _q;
            if (d.magnitude < 1.2f && !last) { _step++; return Vector3.zero; }
            if (leg.stage == 5) lift = _y + EyeHeight < _shapes[5].y - 14f ? 1f : 0.02f;

            Vector3 flat = new(d.x, 0, d.z), gaze = _shapes[next].q - _q; gaze.y = 0f;
            Quaternion aim = leg.mode == 1 && Mathf.Abs(d.y) > 3f ? Quaternion.LookRotation(new Vector3(0, Mathf.Sign(d.y), 0), Vector3.Cross(Vector3.up * Mathf.Sign(d.y), Vector3.right))
                : leg.mode == 2 || flat.magnitude < 2f ? (gaze.magnitude > 3f ? Quaternion.LookRotation(gaze, Vector3.up) : Straight(_rot)) : Quaternion.LookRotation(flat, Vector3.up);
            _rot = Quaternion.Slerp(_rot, aim, 1f - Mathf.Exp(-dt * 1.7f));
            float look = leg.stage == 5 ? Mathf.Clamp(Mathf.Atan2(_shapes[5].y - _y, gaze.magnitude) * Mathf.Rad2Deg * 0.8f, 0f, 55f) : leg.mode == 2 ? Mathf.Clamp(Mathf.Atan2(_shapes[next].y - _y - EyeHeight, gaze.magnitude + 4f) * Mathf.Rad2Deg * 0.6f, -10f, 28f) : 2f;
            _pitch = Mathf.Lerp(_pitch, look, 1f - Mathf.Exp(-dt * 1.5f));
            run = d.magnitude > 14f;
            if (Quaternion.Angle(_rot, aim) > 50f && leg.mode != 2) return Vector3.zero;
            // Hop when something small is in the way.
            _still = _vel.magnitude < 1.5f ? _still + dt : 0f;
            if (_still > 0.8f && leg.stage != 5) { lift = 1f; _still = 0f; }
            return Vector3.ClampMagnitude(d, 1f);
        }

        void Beyond(float dt, Keyboard key, Mouse mouse)
        {
            _beyond += dt;
            if (mouse != null && !SelfPlay) _turn = Vector2.Lerp(_turn, mouse.delta.ReadValue() * 0.02f, 1f - Mathf.Exp(-dt * 5f));
            float x = 0.16f * dt + _turn.x * dt, y = 0.11f * dt + _turn.y * dt;
            _turn4 = Plane(0, 2, x) * Plane(1, 3, y) * Plane(0, 1, dt * 0.05f) * _turn4;
            if (_beyond > 3f && _beyond - dt <= 3f) hud.Say("You have left the world.", 0f);
            if (_beyond > 10f && _beyond - dt <= 10f) hud.Say("This is the whole sky of the fourth dimension: circles, all linked, none touching.\nMove the mouse to turn it", 0f);
            if (_beyond > 19f && _beyond - dt <= 19f) hud.Say("SPACE  to go home");
            bool home = key != null && key.spaceKey.wasPressedThisFrame && _beyond > 4f;
            if (home || (SelfPlay && _beyond > 40f)) Enter(Phase.Walk);
        }

        static Matrix4x4 Plane(int a, int b, float angle)
        {
            var m = Matrix4x4.identity; float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            m[a, a] = c; m[b, b] = c; m[a, b] = -s; m[b, a] = s; return m;
        }

        void MoveShapes(float dt)
        {
            for (int i = 0; i < 6; i++)
            {
                ref Shape s = ref _shapes[i];
                if (s.held)
                {
                    float a = _t * 0.5f + i * Mathf.PI / 3f, k = 1f - Mathf.Exp(-dt * 3.5f);
                    Vector3 to = _q + _rot * new Vector3(Mathf.Cos(a) * 3.1f, 0f, Mathf.Sin(a) * 3.1f + 1.2f);
                    s.q = Vector3.Lerp(s.q, to, k); s.y = Mathf.Lerp(s.y, _y + 1.5f + 0.35f * Mathf.Sin(_t * 0.9f + i), k); s.r = Mathf.Lerp(s.r, 0.30f, k);
                    if ((s.q - _q).magnitude > 60f) s.q = to;
                }
                else if (i == 4) s.q.y = -75f + 22f * Mathf.Sin(_t * 0.23f);
                _shapeV[i] = new Vector4(s.q.x, s.q.y, s.q.z, s.r);
                Color c = Tints[i]; _tintV[i] = new Vector4(c.r, c.g, c.b, s.y);
                float w = i == 5 && !s.held ? 0.35f : 1f;
                _spin[i] = Plane(0, 1, _t * 0.41f * w + i) * Plane(2, 3, _t * 0.29f * w) * Plane(0, 2, _t * 0.17f * w) * Plane(1, 3, i * 0.7f);
            }
        }

        /// <summary>Where the next shape is, seen from this slice: x = along ana, y = bearing in degrees, z = distance inside the slice.</summary>
        Vector3 Guide()
        {
            Vector3 d = Quaternion.Inverse(_rot) * (_shapes[Next()].q - _q);
            return new Vector3(d.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, new Vector2(d.x, d.z).magnitude);
        }

        // ---- picture ----

        void LateUpdate()
        {
            Pace();
            int H = Mathf.Clamp(cam.pixelHeight, 180, maxLines), W = Mathf.Max(180, Mathf.RoundToInt(H * cam.aspect));
            int h = Mathf.Max(180, Mathf.RoundToInt(Mathf.Min(H, traceLines) * _scale)), w = Mathf.Max(180, Mathf.RoundToInt(h * cam.aspect));
            if (_raw == null || _raw.width != w || _raw.height != h || _a.width != W || _a.height != H)
            {
                Free();
                RenderTexture Make(int x, int y) => new(x, y, 0, RenderTextureFormat.ARGBHalf) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _raw = Make(w, h); _a = Make(W, H); _b = Make(W, H); _cut = true;
            }

            float tan = Mathf.Tan((phase == Phase.Beyond ? 40f : 33f + 3.5f * Mathf.Min(_pull, 1.5f)) * Mathf.Deg2Rad);
            _frame++;
            Vector2 jitter = new(Halton(_frame % 24 + 1, 2) - 0.5f, Halton(_frame % 24 + 1, 3) - 0.5f);
            Vector4 lens = new(tan * w / h, tan, jitter.x * 2f / w, jitter.y * 2f / h);
            float p = _pitch * Mathf.Deg2Rad; Vector3 f = _rot * Vector3.forward, ff = f * Mathf.Cos(p), fu = -f * Mathf.Sin(p);
            Vector4 eye = new(_q.x, _q.y, _q.z, _y + EyeHeight), right = _rot * Vector3.right, fwd = new(ff.x, ff.y, ff.z, Mathf.Sin(p)), up = new(fu.x, fu.y, fu.z, Mathf.Cos(p));

            AnaWorld.Bind(trace, _noise, _trees, _normals);
            trace.SetVector("_Eye", eye); trace.SetVector("_Right", right); trace.SetVector("_Up", up); trace.SetVector("_Fwd", fwd);
            trace.SetVector("_Ana", _rot * Vector3.up); trace.SetVector("_Lens", lens); trace.SetFloat("_T", _t);
            Heaven();
            trace.SetVectorArray("_Shapes", _shapeV); trace.SetVectorArray("_ShapeTint", _tintV); trace.SetMatrixArray("_ShapeSpin", _spin);
            trace.SetVector("_Shock", new Vector4(_shockAt.x, _shockAt.y, _shockAt.z, _shock));
            trace.SetVector("_ShockTint", _shockTint * Mathf.Clamp01(1.4f - _shock / 130f));
            int next = Next(); float side = Guide().x;
            Color beam = Color.Lerp(new Color(1f, 0.93f, 0.8f), side > 0 ? new Color(0.2f, 0.5f, 1f) : new Color(1f, 0.38f, 0.08f), Mathf.InverseLerp(1.5f, 6f, Mathf.Abs(side)));
            trace.SetVector("_Beam", new Vector4(_shapes[next].q.x, _shapes[next].q.y, _shapes[next].q.z, _shapes[next].y));
            trace.SetVector("_BeamTint", new Vector4(beam.r, beam.g, beam.b, _finished || phase == Phase.Title || next == 5 ? 0f : 0.9f));

            bool beyond = phase == Phase.Beyond;
            if (beyond)
            {
                float a = _beyond * 0.09f, r = 0.5f + 3.6f * AnaWorld.Smooth(0f, 15f, _beyond) - 2.6f * AnaWorld.Smooth(24f, 60f, _beyond);
                Vector3 at = new Vector3(Mathf.Sin(a), 0.42f * Mathf.Sin(a * 0.7f), -Mathf.Cos(a)) * r;
                trace.SetMatrix("_Cam", Matrix4x4.TRS(at, Quaternion.LookRotation(-at, Vector3.up), Vector3.one));
                trace.SetMatrix("_Turn4", _turn4); trace.SetFloat("_Open", AnaWorld.Smooth(0f, 5f, _beyond));
            }
            Graphics.Blit(null, _raw, trace, beyond ? 1 : 0);

            // _Eye0.. is last frame's camera; ana motion has no screen position to follow, so trust history less then
            trace.SetVector("_Eye0", _eye0); trace.SetVector("_Right0", _right0); trace.SetVector("_Up0", _up0); trace.SetVector("_Fwd0", _fwd0);
            trace.SetFloat("_Keep", _cut ? 0f : beyond ? 0.72f : Mathf.Lerp(0.92f, 0.72f, _pull));
            trace.SetTexture("_History", _a); trace.SetVector("_Size", new Vector4(W, H, 0, 0));
            Graphics.Blit(_raw, _b, trace, 2);
            (_a, _b) = (_b, _a);
            _cut = false; _eye0 = eye; _right0 = right; _up0 = up; _fwd0 = fwd;

            view.SetTexture("_MainTex", _a);
            view.SetFloat("_Pull", beyond ? 0.25f : _pull);
            view.SetFloat("_Shade", 0.55f * hud.Words);
            view.SetVector("_Fade", _paused ? new Vector4(0f, 0f, 0.01f, 0.55f) : (Vector4)_fade);
        }

        static float Halton(int i, int b) { float f = 1f, r = 0f; while (i > 0) { f /= b; r += f * (i % b); i /= b; } return r; }

        void Pace()
        {
            if (!adaptive || ++_warm < 60) return;
            _avg = Mathf.Lerp(_avg, Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0.05f);
            if (_warm % 60 != 0) return;
            // shortcut: resolution only steps down, never back up; add recovery if people report blur after a hiccup
            if (_avg > 1f / 48f && _scale > 0.5f) { _scale = Mathf.Max(0.5f, _scale * 0.86f); _avg = 1f / 60f; }
        }

        /// <summary>The time of day is a place: it depends on how far ana you stand.</summary>
        void Heaven()
        {
            Color[] top = { new(0.16f, 0.36f, 0.62f), new(0.22f, 0.52f, 0.86f), new(0.012f, 0.022f, 0.075f), new(0.16f, 0.045f, 0.09f) };
            Color[] low = { new(1.05f, 0.62f, 0.36f), new(0.70f, 0.88f, 1.0f), new(0.045f, 0.11f, 0.19f), new(0.85f, 0.22f, 0.07f) };
            Color[] sun = { new(2.6f, 1.55f, 0.85f), new(1.9f, 1.75f, 1.5f), new(0.22f, 0.32f, 0.58f), new(1.9f, 0.52f, 0.16f) };
            Vector3[] dir = { new(-0.52f, 0.24f, 0.80f), new(-0.45f, 0.62f, 0.62f), new(0.25f, 0.55f, 0.75f), new(0.42f, 0.12f, 0.88f) };
            Vector3[] mix = { new(0.06f, 0f, 0.75f), new(0f, 0f, 0.85f), new(1f, 1f, 0.25f), new(0.3f, 0f, 0.95f) };
            Color t = Color.clear, l = Color.clear, s = Color.clear; Vector3 d = Vector3.zero, m = Vector3.zero;
            float[] w = Biomes(_q.y);
            for (int i = 0; i < 4; i++) { t += top[i] * w[i]; l += low[i] * w[i]; s += sun[i] * w[i]; d += dir[i] * w[i]; m += mix[i] * w[i]; }
            d.Normalize();
            trace.SetVector("_SkyTop", (Vector4)t); trace.SetVector("_SkyLow", (Vector4)l); trace.SetVector("_SunColor", (Vector4)s);
            trace.SetVector("_SunDir", new Vector4(d.x, 0f, d.z, d.y)); trace.SetVector("_SkyMix", m);
            trace.SetVectorArray("_Moons", _moons); trace.SetVectorArray("_MoonTint", _moonTint);
        }

        /// <summary>How much dawn, ice, night and ember there is at this point along ana. Sums to one.</summary>
        public static float[] Biomes(float ana)
        {
            var w = new float[4]; float sum = 0f;
            for (int i = 0; i < 4; i++) { float k = Mathf.Abs(Mathf.Repeat((ana / 75f - i) / 4f + 0.5f, 1f) * 4f - 2f); sum += w[i] = AnaWorld.Smooth(0.9f, 0.1f, k); }
            for (int i = 0; i < 4; i++) w[i] /= sum;
            return w;
        }
    }
}
