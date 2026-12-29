using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    public enum Move { Ground, Air, Slide, Dash, WallRun, WallSlide, Hang, Mantle, Swing, Vault, Grind, Glide, Slam, Roll, Crouch, WallClimb, Bar, Zip }

    /// <summary>One-off things that happened, for effects, sound and HUD.</summary>
    public enum Beat { Jump, DoubleJump, SlideJump, WallJump, Dash, Land, Slide, WallRun, Grab, Mantle, Hook, Unhook, Shatter, Respawn, Vault, Rail, Glide, Slam, SlamHit, SlamJump, Roll, Stumble, WallClimb, Bar, Zip }

    /// <summary>What the player wants this tick. Presses are true for one tick only.</summary>
    public struct Intent
    {
        public Vector3 move;    // world space, flat, length 0..1
        public Vector3 look;    // camera forward, picks the grapple target
        public bool jump, dash, hook, slam;         // pressed
        public bool jumpHeld, slideHeld, hookHeld;
    }

    /// <summary>
    /// The character's movement. It runs on its own 120 Hz tick, independent of frame rate and of the project's
    /// physics step, and draws interpolated between ticks. A CharacterController does the collision; everything
    /// about speed and state is here. Position is at the feet.
    /// </summary>
    [RequireComponent(typeof(CharacterController)), DefaultExecutionOrder(-50)]
    public class RunnerMotor : MonoBehaviour
    {
        public const float Tick = 1f / 120f;
        public const int Solid = ~(1 << 2);     // the player sits on Ignore Raycast
        const QueryTriggerInteraction NoTriggers = QueryTriggerInteraction.Ignore;

        [Header("Run")]
        public float runSpeed = 8.5f;
        public float sprintSpeed = 12f;
        [Tooltip("Seconds at full tilt to build from run to sprint")] public float sprintTime = 1.6f;
        [Tooltip("From a standstill; it fades as the legs run out of speed")] public float groundAccel = 34f;
        public float brake = 27f;
        [Tooltip("Sideways m/s² the feet can hold, which is what limits a turn at speed")] public float grip = 50f;
        public float crouchSpeed = 2.8f;
        [Header("Jump")]
        public float gravity = 24f;
        public float jumpSpeed = 9.6f, doubleJumpSpeed = 9.8f;
        public float fallGravity = 1.1f, cutGravity = 2.2f, maxFall = 32f;
        public float coyoteTime = 0.12f, jumpBuffer = 0.13f;
        public float airAccel = 20f;
        [Header("Landing")]
        [Tooltip("Falls faster than this want a roll")] public float rollFall = 11f;
        [Tooltip("Falls faster than this buckle the knees unless rolled")] public float hardFall = 17.5f;
        public float rollTime = 0.52f;
        [Header("Dash")]
        [Tooltip("Average over the burst: it starts harder and tails off")] public float dashSpeed = 28f;
        public float dashTime = 0.16f, dashExit = 13f, dashCooldown = 0.25f;
        [Header("Slide")]
        public float slideBoost = 3f;
        public float slideFriction = 3f, slideGravity = 24f, slideMax = 20f;
        [Header("Walls")]
        public float wallRunSpeed = 11f;
        public float wallRunTime = 1.6f, wallRunLift = 3f, wallRunGravity = 5f, wallSlideSpeed = 3.2f;
        [Tooltip("Upward speed of the steps up a wall taken head-on")] public float climbSpeed = 5.8f;
        [Header("Ledge")]
        public float ledgeReach = 2.35f;
        public float shimmySpeed = 1.7f;
        [Header("Grapple")]
        public float hookRange = 27f;
        public float swingGravity = 24f, swingPump = 9f, swingMax = 24f;

        [Header("Vault")]
        [Tooltip("Lowest and highest obstacle a run carries straight over")] public float vaultMin = 0.4f;
        public float vaultMax = 1.3f;
        [Header("Rail")]
        public float railMin = 9f;
        public float railMax = 22f, railGravity = 14f, railJump = 9.4f;
        [Header("Glide")]
        public float glideSpeed = 10.5f;
        public float glideSink = 3f;
        [Header("Slam")]
        public float slamSpeed = 38f;
        [Tooltip("Seconds after impact in which a jump becomes a launch")] public float slamWindow = 0.3f;
        public float slamJumpSpeed = 15.8f;

        public RunnerInput input;
        public event Action<Beat, Vector3, float> On;
        [NonSerialized] public Func<Intent> brain;      // set by the checks to play without a human
        [NonSerialized] public bool manual;             // the caller steps the motor itself

        public Move State { get; private set; }
        public float StateTime { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public Vector3 Position => transform.position;
        public Vector3 RenderPosition { get; private set; }
        public Vector3 WallNormal { get; private set; }
        public Vector3 LedgePoint { get; private set; }
        public HookPoint Hook { get; private set; }     // the one being swung on
        public HookPoint Target { get; private set; }   // the one a press would catch
        public float Rope { get; private set; }
        public RailPath Rail { get; private set; }      // the one being ground
        public SwingBar Bar { get; private set; }
        public float BarAngle { get; private set; }     // degrees from hanging straight, positive with the feet ahead
        public float Shimmy { get; private set; }       // metres moved along the ledge, for hand over hand
        /// <summary>How far through a move that has an end, 0 to 1.</summary>
        public float Progress => Mathf.Clamp01(State == Move.Mantle ? StateTime / _mantleTime : State == Move.Vault ? VaultAt * 0.7f : State == Move.Roll ? StateTime / rollTime : 0f);
        public float Stagger => Mathf.Max(0f, _stagger);
        public Vector3 Look { get; private set; } = Vector3.forward;
        public Vector3 GroundNormal => _groundNormal;
        public bool Crouched => State == Move.Ground && _slamLeft > 0f;     // just hit the floor from a slam
        public int AirJumps { get; private set; }
        public int Dashes { get; private set; }
        public bool Low { get; private set; }           // capsule is at slide height
        public float FlatSpeed => Flat(Velocity).magnitude;
        public Vector3 Chest => Position + Vector3.up * ChestHeight;

        public const float HandReach = 2.08f;       // hands above the feet when hanging
        public const float Height = 1.8f, LowHeight = 0.9f, ChestHeight = 1.3f;
        const float HangDepth = 1.85f;      // feet below the ledge while hanging

        CharacterController _cc;
        Intent _in;
        Vector3 _prev, _along, _dashDir, _groundNormal = Vector3.up, _from, _to, _hangAt, _railOff;
        float _acc, _top, _gap, _dashEntry, _entry, _mantleTime, _ropeGoal;
        float _jumpWant, _dashWant, _hookWant, _coyote, _wallCoyote, _airLock, _dashCool, _ledgeLock, _boostCool, _liftoff, _slamLeft, _railLock, _hop, _stagger, _barLock, _barSpin, _fell;
        float _railAt, _railSpeed, _vaultTime, _vaultUp, _vaultPeak;
        RailPath _lastRail;
        bool _cuttable, _slideWas, _dashOnGround, _duck, _canStand;
        Collider _lastWall, _lastKick, _climbed, _wall;
        readonly List<Vector3> _normals = new List<Vector3>();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 With(Vector3 flat, float y) => new Vector3(flat.x, y, flat.z);

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _cc.minMoveDistance = 0f;
            _prev = RenderPosition = Position;
            _top = runSpeed;
            State = Move.Air;
        }

        void Update()
        {
            if (manual) return;
            _acc += Mathf.Min(Time.deltaTime, 0.1f);
            if (brain == null && input != null)
            {
                var now = input.Read();
                now.jump |= _in.jump; now.dash |= _in.dash; now.hook |= _in.hook; now.slam |= _in.slam;   // a press waits for the next tick
                _in = now;
            }
            while (_acc >= Tick)
            {
                _acc -= Tick;
                if (brain != null) _in = brain();
                Step(_in);
                _in.jump = _in.dash = _in.hook = _in.slam = false;
            }
            RenderPosition = Vector3.Lerp(_prev, Position, _acc / Tick);
        }

        public void Teleport(Vector3 feet, Vector3 facing)
        {
            _cc.enabled = false;
            transform.position = feet;
            _cc.enabled = true;
            _prev = RenderPosition = feet;
            Facing = Flat(facing).normalized;
            Velocity = Vector3.zero;
            Hook = null;
            Rail = _lastRail = null;
            Bar = null;
            _stagger = _barLock = 0f;
            _climbed = null;
            _lastWall = _lastKick = null;
            _slamLeft = _railLock = _hop = 0f;
            _jumpWant = _dashWant = _hookWant = _coyote = _wallCoyote = _airLock = _dashCool = _ledgeLock = _boostCool = _liftoff = 0f;
            _in = default;
            _top = runSpeed;
            Refill();
            SetLow(false);
            Enter(Move.Air);
            On?.Invoke(Beat.Respawn, feet, 0f);
        }

        public void Step(Intent i)
        {
            const float dt = Tick;
            _prev = Position;
            StateTime += dt;
            _jumpWant = i.jump ? jumpBuffer : _jumpWant - dt;
            _dashWant = i.dash ? 0.12f : _dashWant - dt;
            _hookWant = i.hook ? 0.2f : _hookWant - dt;
            _coyote -= dt; _wallCoyote -= dt; _airLock -= dt; _dashCool -= dt; _ledgeLock -= dt; _boostCool -= dt; _liftoff -= dt; _slamLeft -= dt; _railLock -= dt; _hop -= dt; _stagger -= dt; _barLock -= dt;
            Vector3 wish = Vector3.ClampMagnitude(Flat(i.move), 1f);
            bool slidePress = i.slideHeld && !_slideWas;
            _slideWas = _duck = i.slideHeld;
            if (i.look.sqrMagnitude > 0.01f) Look = i.look.normalized;

            Target = FindHook(i.look.sqrMagnitude > 0.01f ? i.look.normalized : Facing);
            bool busy = State == Move.Mantle || State == Move.Swing || State == Move.Dash || State == Move.Vault || State == Move.Roll || State == Move.Bar;
            if (_dashWant > 0f && !busy && State != Move.Hang && Dashes > 0 && _dashCool <= 0f && !(Low && !Headroom())) StartDash(wish);
            else if (_hookWant > 0f && !busy && Target != null && i.hookHeld) StartSwing();
            else if (i.slam && (State == Move.Air || State == Move.Glide || State == Move.WallSlide || State == Move.WallRun) && !Low && !Probe(0.9f)) StartSlam();

            var was = State;
            Act(i, wish, slidePress);
            // a move that only just took over has not moved yet: a tick spent standing still at full speed is a visible hitch
            if (State != was && Position == _prev) { StateTime += dt; Act(i, wish, false); }

            if (Low && State != Move.Slide && State != Move.Crouch && State != Move.Roll)
            {
                if (Headroom()) SetLow(false);
                else if (State == Move.Ground) Enter(Move.Crouch);      // still under something
            }
            Face(wish);
        }

        void Act(Intent i, Vector3 wish, bool slidePress)
        {
            switch (State)
            {
                case Move.Ground: Ground(i, wish); break;
                case Move.Air: Air(i, wish); break;
                case Move.Slide: Slide(i, wish); break;
                case Move.Dash: Dash(wish); break;
                case Move.WallRun: WallRun(wish, slidePress); break;
                case Move.WallSlide: WallSlide(wish); break;
                case Move.Hang: Hang(wish, slidePress); break;
                case Move.Mantle: Mantle(wish); break;
                case Move.Swing: Swing(i, wish); break;
                case Move.Vault: Vault(); break;
                case Move.Grind: Grind(wish, slidePress); break;
                case Move.Glide: Glide(i, wish); break;
                case Move.Slam: Slam(); break;
                case Move.Roll: Roll(wish); break;
                case Move.Crouch: Crouch(i, wish); break;
                case Move.WallClimb: WallClimb(wish); break;
                case Move.Bar: OnBar(wish, slidePress); break;
                case Move.Zip: Grind(wish, slidePress); break;
            }
        }

        // ------------------------------------------------------------------ ground

        void Ground(Intent i, Vector3 wish)
        {
            if (!Probe(0.35f)) { Enter(Move.Air); _coyote = coyoteTime; Air(i, wish); return; }
            Refill();
            if (_jumpWant > 0f) { if (_slamLeft > 0f) SlamJump(); else Jump(); Air(i, wish); return; }
            Vector3 flat = Flat(Velocity);
            float speed = Velocity.magnitude, push = wish.magnitude;        // along the slope, not its shadow
            if (i.slideHeld)
            {
                if (speed > 4.5f && _stagger <= 0f) { StartSlide(); Slide(i, wish); }
                else { SetLow(true); Enter(Move.Crouch); Crouch(i, wish); }
                return;
            }
            if (push > 0.5f && speed > 4.5f && TryVault(flat.normalized, speed)) return;

            // sprint is earned: full tilt in roughly one direction builds it, anything else lets it go
            bool committed = push > 0.9f && speed > _top * 0.85f && Vector3.Dot(flat, wish) > 0.8f * speed * push;
            _top = Mathf.MoveTowards(_top, committed ? sprintSpeed : runSpeed, (sprintSpeed - runSpeed) / sprintTime * Tick * (committed ? 1f : 3f));
            float fresh = _stagger > 0f ? 0.45f : 1f;       // legs still gathering themselves after a hard landing

            if (push < 0.05f) speed = Mathf.MoveTowards(speed, 0f, brake * Tick);
            else
            {
                Vector3 dir = wish / push;
                if (speed < 0.5f) { flat = dir; speed = Mathf.Max(speed, 0.5f); }
                float turn = Vector3.Angle(flat, dir);
                if (turn > 115f)
                {
                    speed -= brake * 1.5f * Tick;                         // plant a foot and push back off it
                    if (speed <= 0f) { flat = dir; speed = 0.5f; }
                }
                else
                {
                    // feet only hold so much sideways, so the faster the run the wider the turn, and a sharp one costs speed
                    flat = Vector3.RotateTowards(flat.normalized, dir, Mathf.Min(14f, grip / Mathf.Max(speed, 1f)) * Tick, 0f);
                    float goal = _top * push * fresh * Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(20f, 100f, turn));
                    goal *= 1f - 0.55f * OnSlope(flat.normalized).y;       // hills
                    float gain = groundAccel * fresh * Mathf.Max(0.12f, 1f - 0.8f * speed / _top);
                    speed = Mathf.MoveTowards(speed, goal, (speed > goal ? 14f : gain) * Tick);
                }
            }
            Velocity = OnSlope(flat.normalized) * speed;
            MoveBy(Velocity * Tick, true);
        }

        void Slide(Intent i, Vector3 wish)
        {
            if (!Probe(0.35f)) { Enter(Move.Air); _coyote = coyoteTime; Air(i, wish); return; }
            Refill();
            bool roof = !Headroom();
            if (_jumpWant > 0f && !roof) { SlideJump(); Air(i, wish); return; }
            Vector3 dir = Flat(Velocity).normalized;
            float speed = Velocity.magnitude;
            if (speed < 3f && (roof || i.slideHeld)) { Enter(Move.Crouch); Crouch(i, wish); return; }
            if (!roof && !i.slideHeld && StateTime > 0.12f)
            {
                SetLow(false);
                Enter(Move.Ground);
                _top = Mathf.Clamp(speed, runSpeed, sprintSpeed);
                Ground(i, wish);
                return;
            }
            if (dir == Vector3.zero) dir = Facing;
            if (wish.sqrMagnitude > 0.05f)
                dir = Vector3.RotateTowards(dir, wish.normalized, 190f * Mathf.Deg2Rad * Tick, 0f);
            Vector3 along = OnSlope(dir);
            speed += (-along.y * slideGravity - slideFriction) * Tick;
            speed = Mathf.Clamp(speed, 0f, slideMax);
            Velocity = along * speed;
            MoveBy(Velocity * Tick, true);
        }

        void Crouch(Intent i, Vector3 wish)
        {
            if (!Probe(0.35f)) { Enter(Move.Air); _coyote = coyoteTime; return; }
            Refill();
            if (Headroom() && (!i.slideHeld || _jumpWant > 0f))
            {
                SetLow(false);
                Enter(Move.Ground);
                Ground(i, wish);
                return;
            }
            Vector3 flat = Vector3.MoveTowards(Flat(Velocity), wish * crouchSpeed, 18f * Tick);
            Velocity = flat.sqrMagnitude > 1e-4f ? OnSlope(flat.normalized) * flat.magnitude : Vector3.zero;
            MoveBy(Velocity * Tick, true);
        }

        void StartSlide()
        {
            Vector3 flat = Flat(Velocity);
            if (_boostCool <= 0f)
            {
                Velocity = flat.normalized * Mathf.Max(flat.magnitude, Mathf.Min(flat.magnitude + slideBoost, 15f));
                _boostCool = 0.8f;
            }
            SetLow(true);
            Enter(Move.Slide);
            On?.Invoke(Beat.Slide, Position, flat.magnitude);
        }

        // ------------------------------------------------------------------ air

        void Air(Intent i, Vector3 wish)
        {
            if (_liftoff <= 0f && Velocity.y <= 0.5f && Probe(0.06f)) { Land(); return; }

            if (_jumpWant > 0f)
            {
                if (_coyote > 0f && !(Low && !Headroom())) Jump();
                else if (_wallCoyote > 0f && _wall != null) { WallJump(true); }
                // about to touch down: keep the press for a ground jump instead of spending the air jump
                else if (!(Velocity.y < 0f && Probe(-Velocity.y * 0.09f)))
                {
                    if (AirJumps > 0) DoubleJump(wish);
                    else if (i.jumpHeld && Velocity.y < 5f) { StartGlide(); return; }
                }
            }
            if (TryRail() || TryBar() || TryLedge(wish) || TryWallRun(wish) || TryWallClimb(wish) || TryWallSlide(wish)) return;

            Vector3 flat = Flat(Velocity);
            float speed = flat.magnitude;
            float control = _airLock > 0f ? Mathf.Pow(1f - _airLock / 0.5f, 2f) : 1f;
            if (_hop > 0f) control = 0f;        // on an aimed flight to the next rail
            if (wish.sqrMagnitude > 0.01f)
                flat = Vector3.MoveTowards(flat, wish.normalized * Mathf.Max(speed, runSpeed * wish.magnitude), airAccel * control * Tick);
            else flat = Vector3.MoveTowards(flat, Vector3.zero, 7f * control * Tick);

            float y = Velocity.y, g = gravity;
            if (y > 0f && _cuttable && !i.jumpHeld) g *= cutGravity;
            else if (y < 0f) g *= fallGravity;
            y = Mathf.Max(y - g * Tick, -maxFall);
            Velocity = With(flat, y);
            _fell = -y;
            MoveBy(Velocity * Tick, false);
        }

        void Land()
        {
            float hit = Mathf.Max(-Velocity.y, _fell);      // the last step may have met the floor already and lost its speed
            Vector3 flat = Flat(Velocity);
            float speed = flat.magnitude;
            Refill();
            if (_duck && hit > rollFall && (speed > 2f || hit > hardFall))      // ducking into it turns the fall into a roll
            {
                SetLow(true);
                _along = speed > 1f ? flat / speed : Facing;
                Velocity = _along * Mathf.Clamp(speed, 5.5f, 14f);
                Enter(Move.Roll);
                On?.Invoke(Beat.Roll, Position, hit);
                MoveBy(Velocity * Tick, true);
                return;
            }
            bool hard = hit > hardFall;
            Velocity = flat * (hard ? 0.35f : Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(9f, hardFall, hit)));      // the legs take some of it
            if (hard) _stagger = 0.65f;
            _top = Mathf.Clamp(Velocity.magnitude, runSpeed, sprintSpeed);
            Enter(Move.Ground);
            On?.Invoke(hard ? Beat.Stumble : Beat.Land, Position, hit);
            MoveBy(Velocity * Tick, true);
        }

        void Roll(Vector3 wish)
        {
            if (!Probe(0.35f)) { Enter(Move.Air); return; }
            Refill();
            if (wish.sqrMagnitude > 0.05f) _along = Vector3.RotateTowards(_along, wish.normalized, 1.6f * Tick, 0f);
            float speed = Velocity.magnitude;
            if (StateTime > rollTime || _jumpWant > 0f && StateTime > rollTime * 0.7f)
            {
                _top = Mathf.Clamp(speed, runSpeed, sprintSpeed);
                bool up = Headroom();
                if (up) SetLow(false);
                Enter(up ? Move.Ground : Move.Crouch);
                return;
            }
            Velocity = OnSlope(_along) * Mathf.Max(4.5f, speed - 2.5f * Tick);
            MoveBy(Velocity * Tick, true);
        }

        void Refill()
        {
            AirJumps = 1;
            Dashes = 1;
            if (State != Move.Air && State != Move.WallRun && State != Move.WallSlide && State != Move.WallClimb) { _lastWall = _lastKick = null; _climbed = null; }
        }

        void Lift(float y, Beat beat)
        {
            Velocity = With(Flat(Velocity), y);
            _jumpWant = _coyote = _wallCoyote = 0f;
            _liftoff = 0.08f;
            _cuttable = true;
            if (Low && Headroom()) SetLow(false);
            Enter(Move.Air);
            On?.Invoke(beat, Position, FlatSpeed);
        }

        void Jump() => Lift(jumpSpeed, Beat.Jump);

        void SlideJump()
        {
            Vector3 flat = Flat(Velocity);
            Velocity = flat.normalized * Mathf.Min(flat.magnitude + 2f, Mathf.Max(flat.magnitude, 17f));
            Lift(jumpSpeed * 0.95f, Beat.SlideJump);
        }

        void DoubleJump(Vector3 wish)
        {
            AirJumps--;
            if (wish.sqrMagnitude > 0.1f) Velocity = Vector3.MoveTowards(Flat(Velocity), wish.normalized * Mathf.Max(FlatSpeed, runSpeed), 9f);     // the pack pushes that way too
            _airLock = _hop = 0f;
            Lift(doubleJumpSpeed, Beat.DoubleJump);
        }

        // ------------------------------------------------------------------ dash

        void StartDash(Vector3 wish)
        {
            Dashes--;
            _dashWant = 0f;
            _dashEntry = FlatSpeed;
            _dashOnGround = State == Move.Ground || State == Move.Slide;
            _dashDir = wish.sqrMagnitude > 0.05f ? wish.normalized : Facing;
            if (State == Move.WallRun || State == Move.WallSlide)       // never dash into the wall you are on
            {
                _dashDir = Vector3.ProjectOnPlane(_dashDir, WallNormal).normalized + WallNormal * 0.25f;
                _dashDir.Normalize();
            }
            _airLock = 0f;
            Enter(Move.Dash);
            On?.Invoke(Beat.Dash, Position, 1f);
        }

        void Dash(Vector3 wish)
        {
            _dashCool = dashCooldown;
            bool floor = _dashOnGround && Probe(0.35f);
            if (_jumpWant > 0f && (floor || AirJumps > 0))
            {
                Velocity = _dashDir * Mathf.Max(_dashEntry, dashExit + 1.5f);
                if (floor) Jump(); else DoubleJump(wish);
                return;
            }
            if (StateTime > dashTime)
            {
                Velocity = _dashDir * Mathf.Max(_dashEntry, dashExit);
                _cuttable = false;
                if (floor) { _top = sprintSpeed; Enter(Move.Ground); }
                else { Enter(Move.Air); if (_dashOnGround) _coyote = coyoteTime; }
                return;
            }
            Vector3 dir = floor ? OnSlope(_dashDir) : _dashDir;
            float burst = dashSpeed * Mathf.Lerp(1.3f, 0.7f, StateTime / dashTime);
            Velocity = dir * burst;
            float step = burst * Tick, r = _cc.radius;
            if (Physics.CapsuleCast(Position + Vector3.up * (r + 0.1f), Position + Vector3.up * (_cc.height - r), r * 0.95f, dir, out var hit, step * 2f, Solid, NoTriggers)
                && hit.collider.TryGetComponent(out GlassGate gate))
            {
                gate.Shatter();
                On?.Invoke(Beat.Shatter, hit.point, 1f);
            }
            Vector3 was = Position;
            MoveBy(dir * step, floor);
            if (Vector3.Dot(Position - was, _dashDir) < step * 0.3f)     // ran into something solid
            {
                Velocity = Vector3.zero;
                Enter(floor ? Move.Ground : Move.Air);
            }
        }

        // ------------------------------------------------------------------ walls

        bool Wall(Vector3 dir, float reach, out RaycastHit hit) =>
            Physics.SphereCast(Position + Vector3.up, 0.2f, dir, out hit, _cc.radius - 0.2f + reach, Solid, NoTriggers) && Mathf.Abs(hit.normal.y) < 0.15f;

        bool TryWallRun(Vector3 wish)
        {
            Vector3 flat = Flat(Velocity);
            float speed = flat.magnitude;
            if (speed < 5.5f || Velocity.y < -22f || StateTime < 0.08f || wish.sqrMagnitude < 0.1f || Low) return false;
            Vector3 dir = flat / speed, side = Vector3.Cross(Vector3.up, dir);
            for (int k = 0; k < 4; k++)
            {
                Vector3 d = (side * (k % 2 == 0 ? 1f : -1f) + dir * (k / 2)).normalized;     // beside, then diagonally ahead
                if (!Wall(d, 0.32f, out var hit) || hit.collider == _lastWall) continue;
                Vector3 n = Flat(hit.normal).normalized;
                Vector3 along = Vector3.ProjectOnPlane(flat, n);
                if (along.magnitude < Mathf.Max(5f, speed * 0.55f) || Vector3.Dot(flat, n) > 1.5f || Vector3.Dot(wish, n) > 0.35f) continue;
                // the wall has to be tall enough for the whole body, and the floor far enough away
                if (!Physics.Raycast(Position + Vector3.up * 1.6f, -n, _cc.radius + 0.6f, Solid, NoTriggers) ||
                    !Physics.Raycast(Position + Vector3.up * 0.2f, -n, _cc.radius + 0.6f, Solid, NoTriggers) || Probe(0.7f)) continue;
                _wall = _lastWall = hit.collider;
                WallNormal = n;
                _along = along.normalized;
                Velocity = _along * Mathf.Max(along.magnitude, wallRunSpeed) + Vector3.up * Mathf.Clamp(Velocity.y * 0.4f, wallRunLift, wallRunLift + 1.5f);
                Refill();
                Enter(Move.WallRun);
                On?.Invoke(Beat.WallRun, hit.point, speed);
                return true;
            }
            return false;
        }

        void WallRun(Vector3 wish, bool drop)
        {
            if (_jumpWant > 0f) { WallJump(true); return; }
            bool on = Wall(-WallNormal, 0.45f, out var hit);
            if (!on || StateTime > wallRunTime || drop || Vector3.Dot(wish, WallNormal) > 0.75f || (Velocity.y < 0f && Probe(0.06f)))
            {
                Enter(Move.Air);
                _wallCoyote = 0.16f;
                _cuttable = false;
                return;
            }
            _wall = _lastWall = hit.collider;
            WallNormal = Flat(hit.normal).normalized;
            _along = Vector3.ProjectOnPlane(_along, WallNormal).normalized;
            float speed = Mathf.MoveTowards(FlatSpeed, wallRunSpeed, 3f * Tick);
            Velocity = _along * speed + Vector3.up * (Velocity.y - wallRunGravity * Tick);
            Vector3 was = Position;
            float gap = Mathf.Max(0f, hit.distance + 0.2f - _cc.radius - _cc.skinWidth);
            MoveBy(Velocity * Tick - WallNormal * Mathf.Min(gap, 4f * Tick), false);
            if (Vector3.Dot(Position - was, _along) < speed * Tick * 0.3f) { Enter(Move.Air); _wallCoyote = 0.16f; }
        }

        // Straight at a wall with some spring left: a few steps up it, once per time on the ground.
        bool TryWallClimb(Vector3 wish)
        {
            if (_climbed != null || Low || wish.sqrMagnitude < 0.1f || Velocity.y > climbSpeed || Velocity.y < -2.5f || _liftoff > 0f) return false;
            if (!Wall(wish.normalized, 0.14f, out var hit) || Vector3.Dot(wish.normalized, hit.normal) > -0.8f || hit.collider == _lastKick || hit.collider.TryGetComponent(out GlassGate _)) return false;
            Vector3 n = Flat(hit.normal).normalized;
            if (!Physics.Raycast(Position + Vector3.up * 2.2f, -n, _cc.radius + 0.5f, Solid, NoTriggers)) return false;      // the edge is close enough to grab
            _climbed = _wall = hit.collider;
            WallNormal = n;
            Velocity = Vector3.up * climbSpeed;
            Enter(Move.WallClimb);
            On?.Invoke(Beat.WallClimb, hit.point, 0f);
            return true;
        }

        void WallClimb(Vector3 wish)
        {
            if (_jumpWant > 0f) { if (AirJumps > 0 && Vector3.Dot(wish, -WallNormal) > 0.3f) DoubleJump(wish); else WallJump(false); return; }       // pressing on goes up, letting go kicks away
            if (TryLedge(wish.sqrMagnitude > 0.1f ? wish : -WallNormal)) return;
            float y = Velocity.y - gravity * 0.6f * Tick;
            if (y < 0f || !Wall(-WallNormal, 0.3f, out _) || Vector3.Dot(wish, -WallNormal) < 0.3f) { Velocity = Vector3.up * y; _cuttable = false; Enter(Move.Air); return; }
            Velocity = Vector3.up * y;
            MoveBy(Velocity * Tick - WallNormal * 0.5f * Tick, false);
        }

        bool TryWallSlide(Vector3 wish)
        {
            if (Velocity.y > 1f || wish.sqrMagnitude < 0.1f || Low || _liftoff > 0f) return false;
            if (!Wall(wish.normalized, 0.12f, out var hit) || Vector3.Dot(wish.normalized, hit.normal) > -0.5f) return false;
            if (hit.collider.TryGetComponent(out GlassGate _) || hit.collider == _climbed && Velocity.y > -3f) return false;     // at the top of a climb a jump still goes up
            _wall = hit.collider;
            WallNormal = Flat(hit.normal).normalized;
            Enter(Move.WallSlide);
            return true;
        }

        void WallSlide(Vector3 wish)
        {
            if (Probe(0.06f)) { Land(); return; }
            if (_jumpWant > 0f)
            {
                if (_wall != _lastKick) { WallJump(false); return; }
                if (AirJumps > 0) { DoubleJump(wish); return; }
            }
            if (TryLedge(wish)) return;
            if (!Wall(-WallNormal, 0.3f, out var hit) || Vector3.Dot(wish, -WallNormal) < 0.15f)
            {
                Enter(Move.Air);
                _wallCoyote = 0.16f;
                if (_wall == _lastKick) _wall = null;
                return;
            }
            _wall = hit.collider;
            WallNormal = Flat(hit.normal).normalized;
            float y = Velocity.y > -wallSlideSpeed ? Mathf.Max(Velocity.y - gravity * 0.5f * Tick, -wallSlideSpeed) : Mathf.MoveTowards(Velocity.y, -wallSlideSpeed, 90f * Tick);
            Velocity = Vector3.up * y;
            MoveBy(Velocity * Tick - WallNormal * 0.5f * Tick, false);
        }

        void WallJump(bool ran)
        {
            Vector3 n = WallNormal;
            Vector3 carry = Vector3.ProjectOnPlane(Flat(Velocity), n);
            Velocity = ran && carry.magnitude > 3f ? carry.normalized * Mathf.Max(carry.magnitude, 10.5f) + n * 7.2f : carry * 0.5f + n * 7.8f;
            Refill();
            _lastWall = _lastKick = _wall;
            Lift(ran ? 9.4f : 10.6f, Beat.WallJump);
            _airLock = 0.5f;           // steering fades back in, so holding towards the wall does not cancel the kick
            _cuttable = false;
        }

        // ------------------------------------------------------------------ ledge

        bool TryLedge(Vector3 wish)
        {
            if (_ledgeLock > 0f || Velocity.y > 3.5f || wish.sqrMagnitude < 0.1f || Low) return false;
            Vector3 dir = wish.normalized;
            float r = _cc.radius;
            RaycastHit w = default;
            bool found = false;
            for (float h = 1.5f; h > 0f && !found; h -= 0.6f)
                found = Physics.Raycast(Position + Vector3.up * h, dir, out w, r + 0.35f, Solid, NoTriggers) && Mathf.Abs(w.normal.y) < 0.2f && Vector3.Dot(dir, w.normal) < -0.4f;
            if (!found) return false;
            Vector3 n = Flat(w.normal).normalized;
            Vector3 over = With(w.point - n * 0.2f, Position.y + ledgeReach);
            if (Physics.CheckSphere(over, 0.1f, Solid, NoTriggers)) return false;
            if (!Physics.Raycast(over, Vector3.down, out var top, ledgeReach - 0.4f, Solid, NoTriggers) || top.normal.y < 0.85f) return false;
            Vector3 stand = top.point - n * 0.3f;
            _canStand = Fits(stand + Vector3.up * 0.06f);
            if (!_canStand && top.point.y - Position.y < 1.3f) return false;       // no room up there: hang from it at least

            WallNormal = n;
            LedgePoint = With(w.point, top.point.y);
            _entry = FlatSpeed;
            _to = stand + Vector3.up * 0.04f;
            _hangAt = With(w.point + n * (r + 0.05f), top.point.y - HangDepth);
            Velocity = Vector3.zero;
            if (top.point.y - Position.y < 1.3f) StartMantle();
            else
            {
                Enter(Move.Hang);
                On?.Invoke(Beat.Grab, LedgePoint, 0f);
            }
            return true;
        }

        void Hang(Vector3 wish, bool drop)
        {
            MoveBy((_hangAt - Position) * Mathf.Min(1f, 14f * Tick), false);
            Velocity = Vector3.zero;
            float into = -Vector3.Dot(wish, WallNormal);
            if (_jumpWant > 0f && into < -0.3f) { _wall = null; WallJump(false); return; }
            Vector3 right = Vector3.Cross(Vector3.up, -WallNormal);
            float side = Vector3.Dot(wish, right);
            if (Mathf.Abs(side) > 0.4f && Mathf.Abs(into) < 0.75f && StateTime > 0.2f)       // hand over hand, as far as the edge goes
            {
                Vector3 step = right * (side * shimmySpeed * Tick), lead = LedgePoint + step + right * (Mathf.Sign(side) * 0.32f);
                if (Physics.Raycast(lead + WallNormal * 0.4f + Vector3.down * 0.25f, -WallNormal, out var face, 0.6f, Solid, NoTriggers) && Vector3.Dot(face.normal, WallNormal) > 0.98f
                    && Physics.Raycast(lead - WallNormal * 0.15f + Vector3.up * 0.25f, Vector3.down, out var edge, 0.5f, Solid, NoTriggers) && Mathf.Abs(edge.point.y - LedgePoint.y) < 0.06f
                    && !Physics.Raycast(Position + Vector3.up * 0.9f, right * Mathf.Sign(side), _cc.radius + 0.1f, Solid, NoTriggers))
                {
                    LedgePoint += step; _hangAt += step; _to += step;
                    Shimmy += side * shimmySpeed * Tick;
                    _canStand = Fits(_to + Vector3.up * 0.02f);
                }
            }
            if (StateTime > 0.22f && _canStand && (into > 0.3f || _jumpWant > 0f)) { _jumpWant = 0f; StartMantle(); return; }
            if (drop || (into < -0.5f && StateTime > 0.15f)) { _ledgeLock = 0.4f; _cuttable = false; Enter(Move.Air); }
        }

        void StartMantle()
        {
            _from = Position;
            _mantleTime = Mathf.Lerp(0.26f, 0.7f, (_to.y - _from.y) / 2f);
            Enter(Move.Mantle);
            On?.Invoke(Beat.Mantle, LedgePoint, 0f);
        }

        void Mantle(Vector3 wish)
        {
            float k = Mathf.Clamp01(StateTime / _mantleTime);
            float up = Mathf.SmoothStep(0f, 1f, k / 0.75f), over = Mathf.InverseLerp(0.68f, 1f, k);
            over *= over;       // still speeding up as it turns into a run
            Vector3 at = Vector3.Lerp(Flat(_from), Flat(_to), over) + Vector3.up * Mathf.Lerp(_from.y, _to.y + 0.03f, up);
            MoveBy(at - Position, false);
            Velocity = Vector3.zero;
            if (k < 1f) return;
            Velocity = wish.sqrMagnitude > 0.1f ? wish.normalized * Mathf.Clamp(_entry, 5f, sprintSpeed) : Vector3.zero;
            _ledgeLock = 0.1f;
            Enter(Probe(0.4f) ? Move.Ground : Move.Air);
        }

        // ------------------------------------------------------------------ grapple

        HookPoint FindHook(Vector3 look)
        {
            HookPoint best = null;
            float bestScore = 0f;
            foreach (var h in HookPoint.All)
            {
                Vector3 to = h.transform.position - Chest;
                float d = to.magnitude;
                if (d > hookRange || d < 3f || to.y < 1.5f || (h == Hook && State == Move.Swing)) continue;
                float score = Vector3.Dot(look, to / d) + 0.25f - d * 0.012f;
                if (score <= bestScore || Physics.Linecast(Chest, h.transform.position - to / d, Solid, NoTriggers)) continue;
                bestScore = score;
                best = h;
            }
            return best;
        }

        void StartSwing()
        {
            Hook = Target;
            _hookWant = 0f;
            Vector3 rope = Hook.transform.position - Chest;
            Rope = rope.magnitude;
            _ropeGoal = Mathf.Max(5f, Rope * 0.84f);        // a little reel-in, so a low catch still clears the floor
            Vector3 toward = Flat(rope).normalized;
            Vector3 v = Velocity;
            if (Vector3.Dot(Flat(v), toward) < 9f) v += toward * (9f - Vector3.Dot(Flat(v), toward));
            if (v.y > 0f) v.y *= 0.45f;     // caught on the way up: go under the ring, not over it
            Velocity = Vector3.ClampMagnitude(v, swingMax);
            Refill();
            _lastWall = _lastKick = null;
            if (Low && Headroom()) SetLow(false);
            Enter(Move.Swing);
            On?.Invoke(Beat.Hook, Hook.transform.position, 0f);
        }

        void Swing(Intent i, Vector3 wish)
        {
            Vector3 at = Hook.transform.position;
            if (!i.hookHeld || _jumpWant > 0f || Chest.y > at.y + 0.3f)
            {
                Velocity = Velocity * 1.08f + Vector3.up * (_jumpWant > 0f ? 6f : 3f);
                _jumpWant = 0f;
                _cuttable = false;
                Enter(Move.Air);
                On?.Invoke(Beat.Unhook, Position, Velocity.magnitude);
                Hook = null;
                return;
            }
            if (Velocity.y < 0f && StateTime > 0.1f && Probe(0.05f)) { Hook = null; Land(); return; }
            Rope = Mathf.MoveTowards(Rope, _ropeGoal, 9f * Tick);
            Vector3 chest = Chest, dir = (chest - at).normalized;
            Vector3 v = Velocity + (Vector3.down * swingGravity + Vector3.ProjectOnPlane(wish, dir) * swingPump) * Tick;
            v = Vector3.ClampMagnitude(v, swingMax);
            Vector3 next = chest + v * Tick, d = next - at;
            float far = d.magnitude;
            if (far > Rope)
            {
                float before = v.magnitude;
                d /= far;
                next = at + d * Rope;
                v -= d * Mathf.Max(0f, Vector3.Dot(v, d));
                // the first tug turns a fall into swing instead of eating it
                if (StateTime < 0.35f && v.magnitude > before * 0.4f) v = v.normalized * before;
            }
            else Rope = Mathf.Max(far, Mathf.Min(Rope, 6f));        // take up slack, so it is always ready to catch
            Velocity = v;
            MoveBy(next - chest, false);
        }

        // ------------------------------------------------------------------ vault

        // Running into something between knee and chest: over it if it is thin, up onto it if it is not.
        bool TryVault(Vector3 dir, float speed)
        {
            float r = _cc.radius;
            if (!Physics.Raycast(Position + Vector3.up * 0.35f, dir, out var w, r + 0.2f + speed * 0.17f, Solid, NoTriggers) || Mathf.Abs(w.normal.y) > 0.2f || Vector3.Dot(dir, w.normal) > -0.7f) return false;
            if (w.collider.TryGetComponent(out GlassGate _)) return false;
            if (!Physics.Raycast(With(w.point + dir * 0.1f, Position.y + vaultMax + 0.2f), Vector3.down, out var top, vaultMax + 0.2f - vaultMin, Solid, NoTriggers) || top.normal.y < 0.9f || top.point.y - Position.y > vaultMax) return false;

            const float thickest = 1.4f;
            Vector3 beyond = With(w.point + dir * thickest, (w.point.y + top.point.y) * 0.5f);
            if (!Physics.Raycast(beyond, -dir, out var back, thickest - 0.05f, Solid, NoTriggers) || back.collider != w.collider) return TryLedge(dir);
            Vector3 to = With(back.point + dir * (r + 0.35f), Position.y);
            if (Physics.Raycast(With(to, top.point.y + 0.3f), Vector3.down, out var floor, top.point.y - Position.y + 1.5f, Solid, NoTriggers)) to.y = floor.point.y + 0.03f;
            _vaultPeak = top.point.y + 0.07f;
            if (!Fits(With(Position, _vaultPeak)) || !Fits(With((w.point + back.point) * 0.5f, _vaultPeak)) || !Fits(to + Vector3.up * 0.04f)) return false;

            // up before the front of the capsule reaches it, and let go of once the back has cleared it
            to = With(back.point + dir * (r + 0.04f), _vaultPeak);
            float total = Vector3.Dot(to - Position, dir);
            _vaultUp = Mathf.Max(0.05f, (Vector3.Dot(w.point - Position, dir) - r - 0.04f) / total);
            _from = Position;
            _to = to;
            _entry = Mathf.Max(speed, 6.5f);
            _vaultTime = total / _entry;
            _along = dir;
            LedgePoint = With((w.point + back.point) * 0.5f, top.point.y);
            Enter(Move.Vault);
            On?.Invoke(Beat.Vault, LedgePoint, speed);
            return true;
        }

        // how far over it is: 0.5 when the body reaches the near side, 1 when it leaves the far one
        float VaultAt { get { float k = StateTime / _vaultTime; return k < _vaultUp ? 0.5f * k / _vaultUp : Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(_vaultUp, 1f, k)); } }

        void Vault()
        {
            float k = Mathf.Clamp01(StateTime / _vaultTime), y = Mathf.SmoothStep(_from.y, _vaultPeak, k / _vaultUp);
            MoveBy(With(Vector3.Lerp(_from, _to, k), y) - Position, false);
            Velocity = _along * _entry;
            if (k < 1f) return;
            _top = Mathf.Clamp(_entry, runSpeed, sprintSpeed);
            Enter(Move.Air);        // gravity brings it down on the far side
            _coyote = coyoteTime;
        }

        // ------------------------------------------------------------------ rail

        bool TryRail()
        {
            if (Low) return false;
            foreach (var rail in RailPath.All)
            {
                if (rail == _lastRail && _railLock > 0f) continue;
                if (!rail.hang && Velocity.y > 3f) continue;
                Vector3 hold = rail.hang ? Vector3.up * HandReach : Vector3.zero;      // a line is held, a rail is stood on
                Vector3 at = rail.Nearest(Position + hold, out float along), off = Position + hold - at;
                if (Flat(off).sqrMagnitude > 0.7f * 0.7f || off.y > (rail.hang ? 0.45f : 0.2f) || off.y < -0.5f) continue;
                rail.At(along, out Vector3 tangent);
                Vector3 heading = FlatSpeed > 1f ? Velocity : Facing;
                float way = Vector3.Dot(Flat(heading), tangent) < 0f ? -1f : 1f;
                if (way > 0f ? along > rail.Length - 0.5f : along < 0.5f) continue;     // nothing left to ride
                Rail = rail;
                _railAt = along;
                _railOff = off;
                _railSpeed = way * Mathf.Clamp(Mathf.Abs(Vector3.Dot(Flat(Velocity), tangent)), railMin, railMax);
                _along = Flat(tangent * way).normalized;
                Refill();
                _lastWall = _lastKick = null;
                Enter(rail.hang ? Move.Zip : Move.Grind);
                On?.Invoke(rail.hang ? Beat.Zip : Beat.Rail, at, FlatSpeed);
                return true;
            }
            return false;
        }

        void Grind(Vector3 wish, bool drop)
        {
            Rail.At(_railAt, out Vector3 tangent);
            float way = Mathf.Sign(_railSpeed), speed = Mathf.Abs(_railSpeed);
            Vector3 dir = tangent * way;
            speed = Mathf.Clamp(speed - (dir.y * railGravity + (Rail.hang ? 0.018f * speed * speed : 0f)) * Tick, railMin, railMax);       // a hanging body catches the wind
            _railSpeed = speed * way;
            _railAt += _railSpeed * Tick;
            _along = Flat(dir).normalized;
            Velocity = dir * speed;
            if (_jumpWant > 0f)
            {
                if (Rail.hang) { Lift(5f, Beat.Jump); _cuttable = false; return; }
                Vector3 side = Vector3.ProjectOnPlane(wish, _along);
                Velocity = _along * Mathf.Max(FlatSpeed, railMin) + side * 7f;
                bool aimed = side.magnitude > 0.3f && AimHop(side.normalized, out _hop);     // leaning picks the next rail
                Lift(railJump, Beat.Jump);
                _cuttable = !aimed;
                return;
            }
            if (drop || _railAt <= 0f || _railAt >= Rail.Length) { _cuttable = false; _coyote = coyoteTime; Enter(Move.Air); return; }
            _railOff *= Mathf.Exp(-22f * Tick);
            Vector3 was = Position, want = Rail.At(_railAt, out _) + _railOff - (Rail.hang ? Vector3.up * HandReach : Vector3.zero) - was;
            MoveBy(want, false);
            Velocity = dir * speed;
            if (Vector3.Dot(Position - was, dir) < speed * Tick * 0.3f) { Velocity = Vector3.zero; Enter(Move.Air); }     // something is in the way
        }

        // Sets the sideways speed that comes down on the rail being leaned towards, if there is one in reach.
        bool AimHop(Vector3 side, out float time)
        {
            Vector3 p = Position;
            float y = railJump;
            for (time = Tick; time < 1.3f; time += Tick)      // the same arc Air will fly
            {
                y -= gravity * (y < 0f ? fallGravity : 1f) * Tick;
                p += (_along * FlatAlong() + Vector3.up * y) * Tick;
                if (y > 0f) continue;
                foreach (var rail in RailPath.All)
                {
                    if (rail == Rail || rail.hang) continue;
                    Vector3 to = rail.Nearest(p, out _) - p;
                    float over = Vector3.Dot(to, side);
                    if (Mathf.Abs(to.y) > 0.15f || over < 1f || over > 9f || Mathf.Abs(Vector3.Dot(to, _along)) > 1f) continue;
                    Velocity = _along * FlatAlong() + side * (over / time);
                    time += 0.1f;       // steering stays out of it until the rail is caught
                    return true;
                }
            }
            time = 0f;
            return false;

            float FlatAlong() => Vector3.Dot(Velocity, _along);
        }

        // ------------------------------------------------------------------ bar

        const float BarArm = 1.13f, Belly = 0.95f;      // hands to the middle of the body, and that above the feet

        bool TryBar()
        {
            if (_barLock > 0f || Low || Velocity.y > 5f) return false;
            Vector3 hands = Position + Vector3.up * HandReach;
            foreach (var bar in SwingBar.All)
            {
                Vector3 at = bar.Nearest(hands), off = hands - at;
                if (Mathf.Abs(off.y) > 0.6f || Flat(off).sqrMagnitude > 0.7f * 0.7f) continue;
                Vector3 ahead = Vector3.Cross(bar.transform.right, Vector3.up);
                if (Vector3.Dot(FlatSpeed > 1f ? Velocity : Facing, ahead) < 0f) ahead = -ahead;
                Bar = bar;
                _along = ahead;
                _railOff = at;
                Vector3 d = Position + Vector3.up * Belly - at;
                BarAngle = Mathf.Atan2(Vector3.Dot(d, ahead), -d.y) * Mathf.Rad2Deg;
                _barSpin = Mathf.Clamp(Vector3.Dot(Velocity, ahead) / BarArm * 0.62f, -7.5f, 7.5f);       // much of the speed goes into the shoulders
                Refill();
                Enter(Move.Bar);
                On?.Invoke(Beat.Bar, at, FlatSpeed);
                return true;
            }
            return false;
        }

        void OnBar(Vector3 wish, bool drop)
        {
            float a = BarAngle * Mathf.Deg2Rad;
            float pump = Vector3.Dot(wish, _along);
            if (pump * _barSpin < 0f) pump = 0f;        // like a child on a swing: only pushing with it helps
            _barSpin += (-gravity * 0.62f / BarArm * Mathf.Sin(a) - 0.25f * _barSpin + pump * 6.5f * Mathf.Max(0f, Mathf.Cos(a))) * Tick;
            a += _barSpin * Tick;
            if (Mathf.Abs(a) > 1.45f) { a = Mathf.Sign(a) * 1.45f; _barSpin *= -0.2f; }      // no giants
            BarAngle = a * Mathf.Rad2Deg;
            Vector3 tangent = _along * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
            Velocity = tangent * (_barSpin * BarArm);
            if (_jumpWant > 0f || drop)
            {
                Vector3 go = drop ? Velocity * 0.5f : Velocity * 1.25f + Vector3.up * 3.2f + _along * 1.5f;
                Velocity = go;
                _jumpWant = 0f;
                _barLock = 0.45f;
                _cuttable = false;
                Bar = null;
                Enter(Move.Air);
                if (!drop) On?.Invoke(Beat.Unhook, Position, go.magnitude);
                return;
            }
            Vector3 body = _railOff + (_along * Mathf.Sin(a) + Vector3.down * Mathf.Cos(a)) * BarArm;
            MoveBy((body - Vector3.up * Belly - Position) * Mathf.Min(1f, 0.12f + StateTime * 6f), false);
            Velocity = tangent * (_barSpin * BarArm);
        }

        // ------------------------------------------------------------------ glide

        void StartGlide()
        {
            _jumpWant = 0f;
            _airLock = 0f;
            Enter(Move.Glide);
            On?.Invoke(Beat.Glide, Position, FlatSpeed);
        }

        void Glide(Intent i, Vector3 wish)
        {
            if (Velocity.y <= 0.5f && Probe(0.06f)) { Land(); return; }
            if (!i.jumpHeld) { _cuttable = false; Enter(Move.Air); return; }
            if (TryRail() || TryBar() || TryLedge(wish) || TryWallRun(wish)) return;
            Vector3 flat = Flat(Velocity), dir = flat.magnitude > 0.5f ? flat.normalized : Facing;
            float speed = flat.magnitude, goal = glideSpeed * (wish.sqrMagnitude > 0.01f ? 1f : 0.55f);
            if (wish.sqrMagnitude > 0.01f) dir = Vector3.RotateTowards(dir, wish.normalized, 150f * Mathf.Deg2Rad * Tick, 0f);
            speed = Mathf.MoveTowards(speed, goal, (speed > goal ? 6f : 16f) * Tick);
            float up = Updraft.LiftAt(Chest), y = up > 0f ? up : -glideSink;
            Velocity = With(dir * speed, Mathf.MoveTowards(Velocity.y, y, (up > 0f ? 45f : 60f) * Tick));
            MoveBy(Velocity * Tick, false);
        }

        // ------------------------------------------------------------------ slam

        void StartSlam()
        {
            Velocity = Vector3.zero;
            _jumpWant = _wallCoyote = _coyote = 0f;
            Enter(Move.Slam);
            On?.Invoke(Beat.Slam, Position, 0f);
        }

        void Slam()
        {
            if (StateTime < 0.13f) { Velocity = Vector3.up * 2.5f; MoveBy(Velocity * Tick, false); return; }      // a beat to wind up
            float step = slamSpeed * Tick, r = _cc.radius;
            if (Physics.SphereCast(Position + Vector3.up * (r + 0.1f), r * 0.95f, Vector3.down, out var hit, step * 2f + 0.15f, Solid, NoTriggers) && hit.collider.TryGetComponent(out GlassGate gate))
            {
                gate.Shatter();
                On?.Invoke(Beat.Shatter, hit.point, 1f);
            }
            if (Probe(0.06f))
            {
                float hitSpeed = -Velocity.y;
                Velocity = Vector3.zero;
                Refill();
                _slamLeft = slamWindow;
                _top = runSpeed;
                Enter(Move.Ground);
                On?.Invoke(Beat.SlamHit, Position, hitSpeed);
                return;
            }
            Velocity = Vector3.down * slamSpeed;
            Vector3 was = Position;
            MoveBy(Velocity * Tick, false);
            if (was.y - Position.y < step * 0.2f) { Velocity = Vector3.zero; Enter(Move.Air); }        // caught on an edge
        }

        void SlamJump()
        {
            _slamLeft = 0f;
            Lift(slamJumpSpeed, Beat.SlamJump);
        }

        // ------------------------------------------------------------------ helpers

        void Enter(Move s)
        {
            if (State == s) return;
            if (s != Move.Air) _hop = 0f;
            _fell = 0f;
            if (State == Move.Grind || State == Move.Zip) { _lastRail = Rail; _railLock = 0.35f; Rail = null; }
            State = s;
            StateTime = 0f;
        }

        void MoveBy(Vector3 delta, bool snap)
        {
            _normals.Clear();
            _cc.stepOffset = !snap ? 0f : Low ? 0.08f : 0.3f;      // stepping lifts the capsule, which a slide has no room for
            Vector3 was = Position;
            _cc.Move(snap ? delta + Vector3.down * Mathf.Max(0f, _gap) : delta);
            Vector3 did = Position - was;
            if (snap && Flat(did).magnitude > Flat(delta).magnitude * 0.9f) return;     // stepped over it, keep the speed
            foreach (var n in _normals)
            {
                float into = Vector3.Dot(Velocity, n);
                if (into < 0f && !(snap && n.y > 0.6f)) Velocity -= n * into;
            }
            if (snap) Velocity = OnSlope(Flat(Velocity).normalized) * FlatSpeed;
        }

        void OnControllerColliderHit(ControllerColliderHit hit) => _normals.Add(hit.normal);

        Vector3 OnSlope(Vector3 dir) => Vector3.ProjectOnPlane(dir, _groundNormal).normalized;

        bool Probe(float reach)
        {
            float r = _cc.radius, s = r * 0.95f;
            _gap = 0f;
            if (!Physics.SphereCast(Position + Vector3.up * (r + 0.15f), s, Vector3.down, out var hit, r - s + 0.15f + Mathf.Max(reach, 0.06f), Solid, NoTriggers)) return false;
            // on an edge the sphere's normal leans; ask the face itself
            Vector3 n = hit.normal;
            if (n.y < 0.999f && Physics.Raycast(hit.point + Vector3.up * 0.1f - Flat(n).normalized * 0.02f, Vector3.down, out var face, 0.3f, Solid, NoTriggers) && face.normal.y > n.y) n = face.normal;
            if (n.y < 0.6f) return false;
            _groundNormal = n;
            _gap = Mathf.Max(0f, hit.distance - (r - s + 0.15f));
            return true;
        }

        bool Fits(Vector3 feet)
        {
            float r = _cc.radius;
            return !Physics.CheckCapsule(feet + Vector3.up * r, feet + Vector3.up * (Height - r), r * 0.92f, Solid, NoTriggers);
        }

        bool Headroom()
        {
            float r = _cc.radius;
            return !Physics.CheckCapsule(Position + Vector3.up * (r + 0.2f), Position + Vector3.up * (Height - r + 0.02f), r * 0.9f, Solid, NoTriggers);
        }

        void SetLow(bool low)
        {
            Low = low;
            _cc.height = low ? LowHeight : Height;
            _cc.center = Vector3.up * (_cc.height * 0.5f);
        }

        void Face(Vector3 wish)
        {
            Vector3 to = Facing;
            switch (State)
            {
                case Move.WallRun: case Move.Vault: case Move.Grind: case Move.Zip: case Move.Roll: case Move.Bar: to = _along; break;
                case Move.WallSlide: case Move.WallClimb: case Move.Hang: case Move.Mantle: to = -WallNormal; break;
                case Move.Dash: to = _dashDir; break;
                case Move.Slam: break;
                case Move.Swing: case Move.Slide: case Move.Glide: if (FlatSpeed > 2f) to = Flat(Velocity).normalized; break;
                case Move.Ground: if (FlatSpeed > 1.5f) to = Flat(Velocity).normalized; else if (wish.sqrMagnitude > 0.02f) to = wish.normalized; break;     // the chest goes where the feet go
                default: if (wish.sqrMagnitude > 0.02f) to = wish.normalized; else if (FlatSpeed > 3f) to = Flat(Velocity).normalized; break;
            }
            Facing = Vector3.RotateTowards(Facing, to, (State == Move.Air ? 6f : State == Move.Ground && FlatSpeed < 2f ? 9f : 14f) * Tick, 0f);
        }
    }
}
