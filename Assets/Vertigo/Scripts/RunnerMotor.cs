using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    public enum Move { Ground, Air, Slide, Dash, WallRun, WallSlide, Hang, Mantle, Swing }

    /// <summary>One-off things that happened, for effects, sound and HUD.</summary>
    public enum Beat { Jump, DoubleJump, SlideJump, WallJump, Dash, Land, Slide, WallRun, Grab, Mantle, Hook, Unhook, Shatter, Respawn }

    /// <summary>What the player wants this tick. Presses are true for one tick only.</summary>
    public struct Intent
    {
        public Vector3 move;    // world space, flat, length 0..1
        public Vector3 look;    // camera forward, picks the grapple target
        public bool jump, dash, hook;               // pressed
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
        [Tooltip("Seconds at full tilt to build from run to sprint")] public float sprintTime = 1.1f;
        public float groundAccel = 75f, brake = 65f, turnRate = 800f;
        [Header("Jump")]
        public float gravity = 36f;
        public float jumpSpeed = 13.2f, doubleJumpSpeed = 12f;
        public float fallGravity = 1.25f, cutGravity = 2.6f, apexGravity = 0.55f, maxFall = 30f;
        public float coyoteTime = 0.12f, jumpBuffer = 0.13f;
        public float airAccel = 36f;
        [Header("Dash")]
        public float dashSpeed = 28f;
        public float dashTime = 0.16f, dashExit = 13f, dashCooldown = 0.25f;
        [Header("Slide")]
        public float slideBoost = 3f;
        public float slideFriction = 3f, slideGravity = 24f, slideMax = 20f;
        [Header("Walls")]
        public float wallRunSpeed = 11f;
        public float wallRunTime = 1.6f, wallRunLift = 3f, wallRunGravity = 5f, wallSlideSpeed = 3.2f;
        [Header("Ledge")]
        public float ledgeReach = 2.35f;
        [Header("Grapple")]
        public float hookRange = 27f;
        public float swingGravity = 30f, swingPump = 11f, swingMax = 24f;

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
        public int AirJumps { get; private set; }
        public int Dashes { get; private set; }
        public bool Low { get; private set; }           // capsule is at slide height
        public float FlatSpeed => Flat(Velocity).magnitude;
        public Vector3 Chest => Position + Vector3.up * ChestHeight;

        public const float Height = 1.8f, LowHeight = 0.9f, ChestHeight = 1.3f;
        const float HangDepth = 1.85f;      // feet below the ledge while hanging

        CharacterController _cc;
        Intent _in;
        Vector3 _prev, _along, _dashDir, _groundNormal = Vector3.up, _from, _to, _hangAt;
        float _acc, _top, _gap, _dashEntry, _entry, _mantleTime, _ropeGoal;
        float _jumpWant, _dashWant, _hookWant, _coyote, _wallCoyote, _airLock, _dashCool, _ledgeLock, _boostCool, _liftoff;
        bool _cuttable, _slideWas, _dashOnGround;
        Collider _lastWall, _lastKick, _wall;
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
                now.jump |= _in.jump; now.dash |= _in.dash; now.hook |= _in.hook;   // a press waits for the next tick
                _in = now;
            }
            while (_acc >= Tick)
            {
                _acc -= Tick;
                if (brain != null) _in = brain();
                Step(_in);
                _in.jump = _in.dash = _in.hook = false;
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
            _lastWall = _lastKick = null;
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
            _coyote -= dt; _wallCoyote -= dt; _airLock -= dt; _dashCool -= dt; _ledgeLock -= dt; _boostCool -= dt; _liftoff -= dt;
            Vector3 wish = Vector3.ClampMagnitude(Flat(i.move), 1f);
            bool slidePress = i.slideHeld && !_slideWas;
            _slideWas = i.slideHeld;

            Target = FindHook(i.look.sqrMagnitude > 0.01f ? i.look.normalized : Facing);
            bool busy = State == Move.Mantle || State == Move.Swing || State == Move.Dash;
            if (_dashWant > 0f && !busy && State != Move.Hang && Dashes > 0 && _dashCool <= 0f && !(Low && !Headroom())) StartDash(wish);
            else if (_hookWant > 0f && !busy && Target != null && i.hookHeld) StartSwing();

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
            }

            if (Low && State != Move.Slide)
            {
                if (Headroom()) SetLow(false);
                else if (State == Move.Ground) Enter(Move.Slide);       // still under something: keep crawling
            }
            Face(wish);
        }

        // ------------------------------------------------------------------ ground

        void Ground(Intent i, Vector3 wish)
        {
            if (!Probe(0.35f)) { Enter(Move.Air); _coyote = coyoteTime; Air(i, wish); return; }
            Refill();
            if (_jumpWant > 0f) { Jump(); Air(i, wish); return; }
            Vector3 flat = Flat(Velocity);
            float speed = Velocity.magnitude, push = wish.magnitude;        // along the slope, not its shadow
            if (i.slideHeld && speed > 4f) { StartSlide(); Slide(i, wish); return; }

            // sprint is earned: full tilt in roughly one direction builds it, anything else lets it go
            bool committed = push > 0.9f && speed > _top * 0.9f && Vector3.Dot(flat, wish) > 0.8f * speed * push;
            _top = Mathf.MoveTowards(_top, committed ? sprintSpeed : runSpeed, (sprintSpeed - runSpeed) / sprintTime * Tick * (committed ? 1f : 4f));

            if (push < 0.05f) speed = Mathf.MoveTowards(speed, 0f, brake * Tick);
            else
            {
                Vector3 dir = wish / push;
                if (speed < 0.5f) { flat = dir; speed = Mathf.Max(speed, 0.5f); }
                float turn = Vector3.Angle(flat, dir), goal = _top * push;
                if (turn > 110f)
                {
                    speed -= (brake + groundAccel) * Tick;               // plant and reverse
                    if (speed <= 0f) { flat = dir; speed = 0.5f; }
                }
                else
                {
                    flat = Vector3.RotateTowards(flat.normalized, dir, turnRate * Mathf.Deg2Rad * Tick, 0f);
                    speed = Mathf.MoveTowards(speed, goal, (speed > goal ? 14f : groundAccel) * Tick);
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
            if (!roof && (speed < 3.5f || (!i.slideHeld && StateTime > 0.12f)))
            {
                SetLow(false);
                Enter(Move.Ground);
                _top = Mathf.Clamp(speed, runSpeed, sprintSpeed);
                Ground(i, wish);
                return;
            }
            if (dir == Vector3.zero) dir = Facing;
            if (wish.sqrMagnitude > 0.05f)
                dir = roof && speed < 5f ? wish.normalized : Vector3.RotateTowards(dir, wish.normalized, 190f * Mathf.Deg2Rad * Tick, 0f);
            Vector3 along = OnSlope(dir);
            speed += (-along.y * slideGravity - slideFriction) * Tick;
            if (roof) speed = Mathf.Max(speed, 5f);                      // never come to rest where you cannot stand
            speed = Mathf.Clamp(speed, 0f, slideMax);
            Velocity = along * speed;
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
                else if (AirJumps > 0 && !(Velocity.y < 0f && Probe(-Velocity.y * 0.09f))) DoubleJump(wish);
            }
            if (TryLedge(wish) || TryWallRun(wish) || TryWallSlide(wish)) return;

            Vector3 flat = Flat(Velocity);
            float speed = flat.magnitude;
            float control = _airLock > 0f ? Mathf.Pow(1f - _airLock / 0.5f, 2f) : 1f;
            if (wish.sqrMagnitude > 0.01f)
                flat = Vector3.MoveTowards(flat, wish.normalized * Mathf.Max(speed, runSpeed * wish.magnitude), airAccel * control * Tick);
            else flat = Vector3.MoveTowards(flat, Vector3.zero, 7f * control * Tick);

            float y = Velocity.y, g = gravity;
            if (y > 0f && _cuttable && !i.jumpHeld) g *= cutGravity;
            else if (Mathf.Abs(y) < 2.2f && i.jumpHeld) g *= apexGravity;
            else if (y < 0f) g *= fallGravity;
            y = Mathf.Max(y - g * Tick, -maxFall);
            Velocity = With(flat, y);
            MoveBy(Velocity * Tick, false);
        }

        void Land()
        {
            float hit = -Velocity.y;
            Velocity = Flat(Velocity);
            _top = Mathf.Clamp(Velocity.magnitude, runSpeed, sprintSpeed);
            Refill();
            Enter(Move.Ground);
            On?.Invoke(Beat.Land, Position, hit);
            MoveBy(Velocity * Tick, true);
        }

        void Refill()
        {
            AirJumps = 1;
            Dashes = 1;
            if (State == Move.Ground || State == Move.Slide) _lastWall = _lastKick = null;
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
            if (wish.sqrMagnitude > 0.1f) Velocity = wish.normalized * Mathf.Max(FlatSpeed, runSpeed);  // turn on a coin
            _airLock = 0f;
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
            Velocity = dir * dashSpeed;
            float step = dashSpeed * Tick, r = _cc.radius;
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

        bool TryWallSlide(Vector3 wish)
        {
            if (Velocity.y > 1f || wish.sqrMagnitude < 0.1f || Low || _liftoff > 0f) return false;
            if (!Wall(wish.normalized, 0.12f, out var hit) || Vector3.Dot(wish.normalized, hit.normal) > -0.5f) return false;
            if (hit.collider.TryGetComponent(out GlassGate _)) return false;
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
            Velocity = ran && carry.magnitude > 3f ? carry.normalized * Mathf.Max(carry.magnitude, 10.5f) + n * 7.6f : carry * 0.5f + n * 9.2f;
            Refill();
            _lastWall = _lastKick = _wall;
            Lift(ran ? 12.2f : 13.4f, Beat.WallJump);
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
            if (!Fits(stand + Vector3.up * 0.06f)) return false;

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
            MoveBy((_hangAt - Position) * Mathf.Min(1f, 28f * Tick), false);
            Velocity = Vector3.zero;
            float into = -Vector3.Dot(wish, WallNormal);
            if (_jumpWant > 0f && into < -0.3f) { _wall = null; WallJump(false); return; }
            if (StateTime > 0.09f && (into > 0.3f || _jumpWant > 0f)) { _jumpWant = 0f; StartMantle(); return; }
            if (drop || (into < -0.5f && StateTime > 0.15f)) { _ledgeLock = 0.4f; _cuttable = false; Enter(Move.Air); }
        }

        void StartMantle()
        {
            _from = Position;
            _mantleTime = Mathf.Lerp(0.14f, 0.32f, (_to.y - _from.y) / 2f);
            Enter(Move.Mantle);
            On?.Invoke(Beat.Mantle, LedgePoint, 0f);
        }

        void Mantle(Vector3 wish)
        {
            float k = Mathf.Clamp01(StateTime / _mantleTime);
            float up = 1f - Mathf.Pow(1f - Mathf.Clamp01(k / 0.7f), 2f), over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, k));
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

        // ------------------------------------------------------------------ helpers

        void Enter(Move s)
        {
            if (State == s) return;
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
                case Move.WallRun: to = _along; break;
                case Move.WallSlide: case Move.Hang: case Move.Mantle: to = -WallNormal; break;
                case Move.Dash: to = _dashDir; break;
                case Move.Swing: case Move.Slide: if (FlatSpeed > 2f) to = Flat(Velocity).normalized; break;
                default: if (wish.sqrMagnitude > 0.02f) to = wish.normalized; else if (FlatSpeed > 3f) to = Flat(Velocity).normalized; break;
            }
            Facing = Vector3.RotateTowards(Facing, to, (State == Move.Air ? 10f : 18f) * Tick, 0f);
        }
    }
}
