using UnityEngine;

namespace Vertigo
{
    /// <summary>
    /// The body. An Animator Controller plays the clips: this tells it which move the motor is in and how fast, high or
    /// far along it is, then corrects what a clip cannot know. Feet stay planted on the floor that is there, hands hold
    /// the edge, bar or line that is there, and the whole body leans with the forces on it.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class RunnerAvatar : MonoBehaviour
    {
        /// <summary>Values of the controller's Move parameter. The motor's own moves come first, under their own numbers.</summary>
        public const int Launch = 100, SlamHit = 101, Trip = 102, Land = 103, Again = 104;

        [System.Serializable]
        public struct Gait
        {
            [Tooltip("Speed at which the blend tree shows only this one")] public float at;
            [Tooltip("Metres per second the clip itself covers")] public float speed;
            [Tooltip("Seconds per loop")] public float length;
        }

        public RunnerMotor motor;
        [Tooltip("A humanoid model in a T or A pose facing +z, with the Runner controller")] public Animator model;
        [Tooltip("Walk, jog and sprint, as in the controller")] public Gait[] gaits;
        [Tooltip("Opens over the hands while gliding")] public Transform canopy;
        [Tooltip("Optional: switch its object on to wear it")] public RunnerCape cape;

        public Vector3 HandWorld { get; private set; }      // where the rope starts
        public bool FootDown { get; private set; }          // true on the frame a foot lands
        public Vector3 FootWorld { get; private set; }

        static readonly int Move_ = Animator.StringToHash("Move"), Enter = Animator.StringToHash("Enter"), Speed = Animator.StringToHash("Speed"), Stride = Animator.StringToHash("Stride"),
            Rise = Animator.StringToHash("Rise"), Side = Animator.StringToHash("Side"), Swing = Animator.StringToHash("Swing"), Shimmy = Animator.StringToHash("Shimmy"), Ready = Animator.StringToHash("Ready"), Progress = Animator.StringToHash("Progress");
        static readonly int[] Foot = { Animator.StringToHash("FootL"), Animator.StringToHash("FootR") };

        RunnerSkeleton _body;
        Move _state;
        bool _fresh, _crouched, _launch, _again, _started, _hidden;
        float _impact, _warp = 1f, _rate = 1f, _shimmyWas, _shimmy;
        float _squash, _squashV, _lean, _push, _pivot, _floor, _open, _gazeYaw;
        Vector2 _hang;                                      // pitch and roll of a body hanging from something
        readonly Vector3[] _slip = new Vector3[2], _was = new Vector3[2];       // how far each planted foot is held from where the clip has it
        readonly float[] _drop = new float[2];
        readonly bool[] _planted = new bool[2], _spent = new bool[2];
        readonly Vector3[] _hold = new Vector3[2];
        readonly float[] _grip = new float[2];
        Vector3 _facing = Vector3.forward, _lastVel, _lastRoot, _slope = Vector3.up;
        Quaternion _tilt = Quaternion.identity;
        float _rise, _riseV, _still, _progress;
        bool _over;                                         // dropping off the far side of a vault

        void Awake()
        {
            _body = new RunnerSkeleton(model);
            model.applyRootMotion = false;
            motor.On += Beat;
        }

        void OnDestroy() { if (motor != null) motor.On -= Beat; }

        public void Hide(bool on)
        {
            if (on == _hidden) return;
            _hidden = on;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.forceRenderingOff = on;
        }

        void Beat(Beat b, Vector3 at, float power)
        {
            _launch = b == Vertigo.Beat.SlamJump;
            _again = b == Vertigo.Beat.DoubleJump;
            switch (b)
            {
                case Vertigo.Beat.Land: _impact = power; _squashV -= Mathf.Clamp(power * 0.17f, 0.4f, 2.6f); _fresh = true; break;
                case Vertigo.Beat.Stumble: _impact = power; _squashV -= 3f; _fresh = true; break;
                case Vertigo.Beat.SlamHit: _squashV -= 3f; _fresh = true; break;
                case Vertigo.Beat.Jump: case Vertigo.Beat.DoubleJump: case Vertigo.Beat.SlideJump: case Vertigo.Beat.WallJump: case Vertigo.Beat.SlamJump: _fresh = true; break;
                case Vertigo.Beat.Respawn: _started = false; cape.Drop(); _impact = 0f; _fresh = true; break;
            }
        }

        // ------------------------------------------------------------------ what the controller needs to know

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f), speed = motor.FlatSpeed, ease = 1f - Mathf.Exp(-12f * dt);
            if (dt <= 0f) return;
            var s = motor.State;
            Vector3 v = motor.Velocity;
            if (_fresh || s != _state || motor.Crouched != _crouched)
            {
                bool flying = s == Move.Air && _state == Move.Air;
                _over = s == Move.Air && _state == Move.Vault && !_fresh;
                if (_again && s == Move.Air) _still = 0.2f;
                if (s == Move.Air && !flying) { _rise = v.y; _riseV = 0f; }
                _state = s;
                _crouched = motor.Crouched;
                _fresh = false;
                if (!_over) model.SetInteger(Move_, s switch
                {
                    Move.Ground => _crouched ? SlamHit : motor.Stagger > 0f && speed > 1f ? Trip : _impact > 7f && speed < 1.5f ? Land : (int)s,
                    Move.Air when _launch => Launch,
                    Move.Air when _again => Again,
                    _ => (int)s,
                });
                if (!_over) model.SetTrigger(Enter);
                _impact = 0f;
            }

            // Fast runners do not swing their legs faster so much as fly further between steps. So a planted foot goes back
            // exactly as fast as the floor does, and the time that leaves over is spent in the air.
            Gait g = gaits[0];
            if (s != Move.Crouch)
                for (int i = 1; i < gaits.Length; i++)
                    if (speed > gaits[i - 1].at)
                    {
                        float k = Mathf.InverseLerp(gaits[i - 1].at, gaits[i].at, speed);
                        // a blend covers the ground both strides do, in the time both take
                        float length = Mathf.Lerp(gaits[i - 1].length, gaits[i].length, k);
                        g.speed = Mathf.Lerp(gaits[i - 1].speed * gaits[i - 1].length, gaits[i].speed * gaits[i].length, k) / length;
                    }
            _warp = Mathf.Lerp(_warp, Mathf.Lerp(1f, 1.22f, Mathf.InverseLerp(3f, 11f, speed)), ease);
            float ratio = speed / (g.speed * _warp), flight = ratio < 1f ? ratio : Mathf.Lerp(1f, 0.85f, Mathf.InverseLerp(1f, 2.6f, ratio));
            _rate = Mathf.Lerp(_rate, model.GetFloat(Foot[0]) > 0.5f || model.GetFloat(Foot[1]) > 0.5f ? ratio : flight, 1f - Mathf.Exp(-45f * dt));

            // What a move is steered by holds still once the move is over: its pose is still fading out, and would jump.
            if (_still > 0f && (_still -= dt) <= 0f) { _rise = v.y; _riseV = 0f; }
            else if (_still <= 0f && s == Move.Air) _rise = Mathf.SmoothDamp(_rise, v.y, ref _riseV, 0.07f, 120f, dt);
            if (s == Move.Mantle || s == Move.Vault || s == Move.Roll) _progress = motor.Progress;
            else if (_over) _progress = Mathf.MoveTowards(_progress, 1f, dt / 0.75f);
            if (s == Move.WallRun) model.SetFloat(Side, Vector3.Dot(motor.WallNormal, Vector3.Cross(Vector3.up, motor.Facing)) > 0f ? -1f : 1f);        // +1 with the wall on the right
            // about to touch down running: one foot reaches for the floor, and the run picks up from there
            bool ready = s == Move.Air && v.y < -1f && speed > 3f && Physics.Raycast(motor.RenderPosition + Vector3.up * 0.3f, v.normalized, out var floor, v.magnitude * 0.17f + 0.3f, RunnerMotor.Solid, QueryTriggerInteraction.Ignore) && floor.normal.y > 0.7f;
            model.SetFloat(Ready, ready ? 1f : 0f);
            _shimmy = Mathf.Lerp(_shimmy, Mathf.Clamp01(Mathf.Abs(motor.Shimmy - _shimmyWas) / dt), ease);
            _shimmyWas = motor.Shimmy;
            model.SetFloat(Speed, speed);
            model.SetFloat(Stride, _rate);
            model.SetFloat(Rise, _rise);
            if (s == Move.Bar || s == Move.Swing) model.SetFloat(Swing, Mathf.Clamp((s == Move.Bar ? Vector3.Dot(v, motor.Facing) : v.y) / 7f, -1f, 1f), 0.08f, dt);
            model.SetFloat(Shimmy, _shimmy);
            model.SetFloat(Progress, Mathf.Min(_progress, 0.999f));
        }

        // ------------------------------------------------------------------ what a clip cannot know

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            float Ease(float rate) => _started ? 1f - Mathf.Exp(-rate * dt) : 1f;
            Vector3 v = motor.Velocity;
            float speed = motor.FlatSpeed;
            var s = motor.State;
            _facing = Vector3.Slerp(_facing, motor.Facing, Ease(20f));
            if (_facing.sqrMagnitude < 0.01f) _facing = motor.Facing;
            Quaternion heading = Quaternion.LookRotation(_facing.normalized);
            bool feet = s == Move.Ground || s == Move.Crouch, floor = feet || s == Move.Slide;

            // the knees take a landing like a damped spring
            _squashV += (-_squash * 230f - _squashV * 24f) * dt;
            _squash = Mathf.Clamp(_squash + _squashV * dt, -0.3f, 0.03f);
            // the floor: feet follow it while running, the whole body lies along it in a slide
            _slope = Vector3.Slerp(_slope, floor ? motor.GroundNormal : Vector3.up, Ease(16f));
            _tilt = Quaternion.Slerp(_tilt, s == Move.Slide ? Quaternion.FromToRotation(Vector3.up, _slope) : Quaternion.identity, Ease(16f));

            // weight goes against the acceleration: into turns, forward to speed up, back to stop
            Vector3 accel = _started ? Quaternion.Inverse(heading) * (v - _lastVel) / dt : Vector3.zero;
            _lastVel = v;
            _lean = Mathf.Lerp(_lean, floor ? Mathf.Clamp(-accel.x * 0.5f, -24f, 24f) : 0f, Ease(8f));
            _push = Mathf.Lerp(_push, s == Move.Ground ? Mathf.Clamp(accel.z * 0.5f, -15f, 12f) : 0f, Ease(8f));
            _pivot = Mathf.MoveTowards(_pivot, floor ? 0f : 1f, dt / 0.12f);       // leaning turns about the feet, hanging about the hips
            _floor = _started ? Mathf.MoveTowards(_floor, feet ? 1f : 0f, dt / 0.1f) : feet ? 1f : 0f;

            Vector2 hang = Vector2.zero;
            if (s == Move.Bar) hang.x = -motor.BarAngle;
            else if (s == Move.Swing && motor.Hook != null)
            {
                Vector3 rope = Quaternion.Inverse(heading) * (motor.Hook.transform.position - motor.Chest).normalized;
                hang = new Vector2(Mathf.Clamp(Mathf.Atan2(rope.z, rope.y) * Mathf.Rad2Deg, -80f, 80f), Mathf.Clamp(-Mathf.Atan2(rope.x, rope.y) * Mathf.Rad2Deg, -50f, 50f)) * 0.75f;
            }
            _hang = Vector2.Lerp(_hang, hang, Ease(s == Move.Bar ? 24f : 13f));

            Vector3 root = motor.RenderPosition, pivot = Vector3.up * (0.95f * _pivot);
            Quaternion turn = heading * Quaternion.Euler(_hang.x + _push, 0f, _hang.y + _lean);
            model.transform.SetPositionAndRotation(root + _tilt * (pivot - turn * pivot), _tilt * turn);
            _body[HumanBodyBones.Hips].position += Vector3.up * (_squash * _floor);

            float yaw = Vector3.SignedAngle(_facing, new Vector3(motor.Look.x, 0f, motor.Look.z), Vector3.up);
            bool free = s != Move.WallSlide && s != Move.WallClimb && s != Move.Roll && s != Move.Grind && s != Move.Mantle && Mathf.Abs(yaw) < 115f;
            _gazeYaw = Mathf.Lerp(_gazeYaw, free ? Mathf.Clamp(yaw, -58f, 58f) : 0f, Ease(6f));
            foreach (var (bone, share) in new[] { (HumanBodyBones.Neck, 0.35f), (HumanBodyBones.Head, 0.4f) })
                _body[bone].rotation = Quaternion.AngleAxis(_gazeYaw * share, Vector3.up) * _body[bone].rotation;

            FootDown = false;
            for (int k = 0; k < 2; k++) Step(k, s, feet, root, heading, dt, speed);
            _lastRoot = root;
            for (int k = 0; k < 2; k++) Hold(k, s, root, heading, dt);
            HandWorld = _body[HumanBodyBones.RightMiddleProximal]?.position ?? _body[HumanBodyBones.RightHand].position;

            // the glider hangs from both fists
            _open = Mathf.MoveTowards(_open, s == Move.Glide ? 1f : 0f, dt / 0.16f);
            if (canopy.gameObject.activeSelf != _open > 0f) canopy.gameObject.SetActive(_open > 0f);
            if (_open > 0f)
            {
                Vector3 fists = (_body[HumanBodyBones.LeftHand].position + _body[HumanBodyBones.RightHand].position) * 0.5f;
                canopy.SetPositionAndRotation(fists, heading * Quaternion.Euler(12f * Mathf.Clamp01(speed / 12f) + Mathf.Sin(Time.time * 3.1f) * 2f, 0f, Mathf.Sin(Time.time * 2.3f) * 2.5f));
                canopy.localScale = new Vector3(_open, Mathf.Sqrt(_open), _open);
            }

            Vector3 neck = _body[HumanBodyBones.Neck].position, spine = (neck - _body[HumanBodyBones.Hips].position).normalized;
            Quaternion back = Quaternion.LookRotation(Vector3.ProjectOnPlane(model.transform.forward, spine), spine);
            if (cape.isActiveAndEnabled) cape.Follow(neck, back, _body, dt);
            _started = true;
        }

        // Holds a planted foot to the spot it stepped on, laid along the slope. The clips say when: their FootL and FootR curves.
        void Step(int k, Move s, bool feet, Vector3 root, Quaternion heading, float dt, float speed)
        {
            Transform ankle = _body[HumanBodyBones.LeftFoot + k], toes = _body[HumanBodyBones.LeftToes + k];
            bool contact = model.GetFloat(Foot[k]) > 0.5f, still = speed < 0.4f;
            if (contact && !_planted[k] && speed > 0.8f && (feet || s == Move.WallRun)) { FootDown = true; FootWorld = toes.position; }

            // where the clip has the foot when nothing leans
            Quaternion unlean = heading * Quaternion.Inverse(model.transform.rotation);
            Vector3 a = root + unlean * (ankle.position - model.transform.position), tip = root + unlean * (toes.position - model.transform.position);
            Vector3 longer = heading * Vector3.forward * (Vector3.Dot(tip - root, heading * Vector3.forward) * (_warp - 1f));
            a += longer; tip += longer;

            if (contact && !_planted[k]) _spent[k] = false;
            if (feet && contact && !_spent[k])
            {
                if (_planted[k]) _slip[k] = Flat(_was[k] - tip);
                bool other = _planted[1 - k] && !_spent[1 - k];
                if (_slip[k].magnitude > (still ? 0.2f : 0.36f) && (other || !still)) _spent[k] = true;       // too far behind: take a step
            }
            if (!feet || !contact || _spent[k])
            {
                _slip[k] *= Mathf.Exp(-13f * dt);
                if (still && _slip[k].magnitude < 0.03f) _spent[k] = false;
            }
            if (!_started || Flat(root - _lastRoot).magnitude > 2f) _slip[k] = Vector3.zero;
            _planted[k] = contact;
            _was[k] = tip + _slip[k];
            if (_floor <= 0f) return;

            // a foot that carries weight is on the floor, not a little above it
            _drop[k] = Mathf.Lerp(_drop[k], feet && contact ? _body.toeHeight - (tip.y - root.y) : 0f, 1f - Mathf.Exp(-60f * dt));
            a += _slip[k] + Vector3.up * _drop[k];
            if (still && _spent[k]) a.y += Mathf.Min(_slip[k].magnitude, 0.25f) * 0.4f;
            Vector3 off = a - root;
            a.y -= (_slope.x * off.x + _slope.z * off.z) / _slope.y;
            Quaternion lay = Quaternion.FromToRotation(Vector3.up, _slope) * unlean;
            Quaternion foot = Quaternion.Slerp(ankle.rotation, lay * ankle.rotation, _floor), toe = Quaternion.Slerp(toes.rotation, lay * toes.rotation, _floor);
            _body.ReachLeg(k, Vector3.Lerp(ankle.position, a, _floor), heading * Vector3.forward);
            ankle.rotation = foot;
            toes.rotation = toe;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Hands that hold something real go exactly there.
        void Hold(int k, Move s, Vector3 root, Quaternion heading, float dt)
        {
            float side = k == 0 ? -1f : 1f;
            Vector3 forward = heading * Vector3.forward, right = heading * Vector3.right, at = Vector3.zero;
            bool holds = true, flat = true;         // palm down on a surface, rather than round something
            switch (s)
            {
                case Move.Swing when motor.Hook != null && k == 1:
                    Vector3 shoulder = _body[HumanBodyBones.RightUpperArm].position;
                    at = shoulder + (motor.Hook.transform.position - shoulder).normalized;
                    flat = false;
                    break;
                case Move.Hang: case Move.Mantle when motor.Progress < 0.75f:
                {
                    at = motor.LedgePoint + right * (side * 0.24f) + motor.WallNormal * 0.07f + Vector3.up * 0.02f;
                    if (motor.Shimmy == 0f) break;
                    const float reach = 0.34f;      // hand over hand: each palm stays put while the body passes, then hops on
                    float u = motor.Shimmy / reach + k * 0.5f, f = u - Mathf.Floor(u), hop = Mathf.InverseLerp(0.1f, 0.5f, f);
                    at += right * ((Mathf.SmoothStep(0f, 1f, hop) - f) * reach * 0.6f) + Vector3.up * (Mathf.Sin(hop * Mathf.PI) * 0.05f * _shimmy);
                    break;
                }
                case Move.Vault when k == 1 && Vector3.Dot(motor.LedgePoint - root, forward) is > -0.45f and < 0.55f: at = motor.LedgePoint + right * 0.3f + Vector3.up * 0.05f; break;
                case Move.Ground when motor.Crouched && k == 1: at = root + forward * 0.42f + right * 0.24f + Vector3.up * 0.07f; break;
                case Move.Bar when motor.Bar != null: at = motor.Bar.Nearest(root) + right * (side * 0.24f) + Vector3.down * 0.06f; flat = false; break;
                case Move.Zip when motor.Rail != null: at = motor.Rail.Nearest(root + Vector3.up * RunnerMotor.HandReach, out _) + forward * (side * 0.09f) + Vector3.down * 0.07f; flat = false; break;
                default: holds = false; break;
            }
            _grip[k] = Mathf.MoveTowards(_grip[k], holds ? 1f : 0f, dt / 0.09f);
            if (holds) _hold[k] = at - root;
            if (_grip[k] <= 0f) return;
            Transform hand = _body[HumanBodyBones.LeftHand + k];
            _body.ReachArm(k, Vector3.Lerp(hand.position, root + _hold[k], _grip[k]), right * side - forward * 0.35f + Vector3.down * 0.35f);
            if (!holds || !flat) return;
            Quaternion clip = hand.rotation;
            _body.Aim(HumanBodyBones.LeftHand + k, Vector3.right * side, Vector3.back, forward - Vector3.up * 0.1f, right * side);
            hand.rotation = Quaternion.Slerp(clip, hand.rotation, _grip[k]);
        }
    }
}
