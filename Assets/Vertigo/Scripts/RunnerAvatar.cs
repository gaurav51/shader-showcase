using UnityEngine;

namespace Vertigo
{
    /// <summary>
    /// The body: any model with a Humanoid avatar, posed without clips. Every frame the state picks where the hips,
    /// hands and feet want to be, those targets are eased, and two-bone IK bends the model's own limbs to meet them.
    /// Limb lengths come from the skeleton, so another humanoid in a T or A pose facing +z works in its place.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class RunnerAvatar : MonoBehaviour
    {
        public RunnerMotor motor;
        [Tooltip("The humanoid model. It needs no controller")] public Animator model;
        [Tooltip("Opens over the hands while gliding")] public Transform canopy;
        public LineRenderer[] scarf;

        const float HipHeight = 0.947f;     // the poses are written for hip joints this high
        public Vector3 HandWorld { get; private set; }      // where the rope starts
        public bool FootDown { get; private set; }          // true on the frame a foot lands
        public Vector3 FootWorld { get; private set; }

        struct Pose
        {
            public Vector3 hips, footL, footR, handL, handR;    // hands are relative to the hips, in torso space
            public Vector3 spine;                               // torso pitch, yaw, roll in degrees
            public Vector3 body;                                // whole-body pitch, yaw, roll about the hips

            public static Pose Lerp(in Pose a, in Pose b, float t) => new Pose
            {
                hips = Vector3.Lerp(a.hips, b.hips, t), footL = Vector3.Lerp(a.footL, b.footL, t), footR = Vector3.Lerp(a.footR, b.footR, t),
                handL = Vector3.Lerp(a.handL, b.handL, t), handR = Vector3.Lerp(a.handR, b.handR, t),
                spine = Vector3.Lerp(a.spine, b.spine, t), body = Vector3.Lerp(a.body, b.body, t),
            };
        }

        Pose _pose;
        float _phase, _squash, _squashV, _flip = 1f, _roll = 1f, _lean, _open;
        float _pitchL, _pitchR;             // feet, in degrees, heel up is positive
        Vector3 _facing = Vector3.forward, _lastVel, _slope = Vector3.up;
        Quaternion _tilt = Quaternion.identity;
        Vector3[][] _cloth, _clothPrev;
        Vector3[] _drawn;
        bool _started, _hidden;
        int _lastStep;

        void Awake()
        {
            Measure();
            motor.On += Beat;
            const int n = 9;
            _cloth = new Vector3[scarf.Length][];
            _clothPrev = new Vector3[scarf.Length][];
            _drawn = new Vector3[n];
            for (int k = 0; k < scarf.Length; k++)
            {
                _cloth[k] = new Vector3[n];
                _clothPrev[k] = new Vector3[n];
                scarf[k].positionCount = n;
            }
        }

        public void Hide(bool on)
        {
            if (on == _hidden) return;
            _hidden = on;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.forceRenderingOff = on;
        }

        void OnDestroy() { if (motor != null) motor.On -= Beat; }

        void Beat(Beat b, Vector3 at, float power)
        {
            switch (b)
            {
                case Vertigo.Beat.Jump: case Vertigo.Beat.SlideJump: case Vertigo.Beat.WallJump: _squashV += 4.5f; break;
                case Vertigo.Beat.DoubleJump: _flip = 0f; _squashV += 3f; break;
                case Vertigo.Beat.Land:
                    _squashV -= Mathf.Clamp(power * 0.42f, 1f, 9f);
                    if (power > 18.5f && motor.FlatSpeed > 5f) _roll = 0f;      // too hard to run out of
                    break;
                case Vertigo.Beat.SlamHit: _squashV -= 5f; break;
                case Vertigo.Beat.SlamJump: _flip = 0f; _squashV += 6f; break;
                case Vertigo.Beat.Respawn: _started = false; break;
            }
            if (b != Vertigo.Beat.DoubleJump && b != Vertigo.Beat.SlamJump && b != Vertigo.Beat.Land) _flip = 1f;
            if (b != Vertigo.Beat.Land) _roll = 1f;
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            Vector3 v = motor.Velocity;
            float speed = motor.FlatSpeed;
            _facing = Vector3.Slerp(_facing, motor.Facing, 1f - Mathf.Exp(-20f * dt));
            if (_facing.sqrMagnitude < 0.01f) _facing = motor.Facing;
            Quaternion heading = Quaternion.LookRotation(_facing.normalized);

            // squash and stretch is one spring, plus a little stretch from falling
            _squashV += (-_squash * 260f - _squashV * 19f) * dt;
            _squash = Mathf.Clamp(_squash + _squashV * dt, -0.32f, 0.3f);
            // the floor: feet follow it while running, the whole body lies along it in a slide
            _slope = Vector3.Slerp(_slope, motor.State == Move.Ground || motor.State == Move.Slide ? motor.GroundNormal : Vector3.up, 1f - Mathf.Exp(-16f * dt));
            _tilt = Quaternion.Slerp(_tilt, motor.State == Move.Slide ? Quaternion.FromToRotation(Vector3.up, _slope) : Quaternion.identity, 1f - Mathf.Exp(-16f * dt));

            // bank into turns
            Vector3 accel = Quaternion.Inverse(heading) * (v - _lastVel) / dt;
            _lastVel = v;
            _lean = Mathf.Lerp(_lean, motor.State == Move.Ground || motor.State == Move.Slide ? Mathf.Clamp(-accel.x * 0.35f, -20f, 20f) : 0f, 1f - Mathf.Exp(-8f * dt));

            Pose want = Want(heading, v, speed, dt, out float rate);
            if (_roll < 1f && motor.State == Move.Ground) { want = Tuck(); rate = 26f; }
            _pose = _started ? Pose.Lerp(_pose, want, 1f - Mathf.Exp(-rate * dt)) : want;

            _flip = Mathf.MoveTowards(_flip, 1f, dt / 0.42f);
            _roll = Mathf.MoveTowards(_roll, 1f, dt / 0.5f);
            float spin = (_flip < 1f ? 360f * Mathf.SmoothStep(0f, 1f, _flip) : 0f) + (_roll < 1f && motor.State == Move.Ground ? 360f * _roll : 0f);

            // whole body turns about the hips; a landing is taken in the knees
            Vector3 stance = _pose.hips;
            if (motor.State == Move.Ground || motor.State == Move.Air) stance.y += Mathf.Clamp(_squash, -0.34f, 0.04f);
            Vector3 pivot = Vector3.up * _pose.hips.y, root = motor.RenderPosition;
            Quaternion turn = heading * Quaternion.Euler(_pose.body.x + spin, _pose.body.y, _pose.body.z + _lean), body = _tilt * turn;
            Vector3 World(Vector3 p) => root + _tilt * (turn * (p - pivot) + pivot);

            Vector3 hips = World(stance), bend = _pose.spine;
            Quaternion torso = body * Quaternion.Euler(bend), pelvis = body * Quaternion.Euler(bend.x * 0.3f, -bend.y * 0.6f, bend.z * 0.3f);
            Quaternion gaze = Quaternion.Slerp(torso, heading * Quaternion.Euler(Mathf.Clamp(-v.y * 1.1f, -18f, 18f), 0f, 0f), _flip < 1f || _roll < 1f ? 0f : 0.75f);
            Turn(HumanBodyBones.Hips, pelvis);
            _bone[0].position = hips + pelvis * _hipsOffset;
            Turn(HumanBodyBones.Spine, Quaternion.Slerp(pelvis, torso, 0.35f));
            Turn(HumanBodyBones.Chest, Quaternion.Slerp(pelvis, torso, 0.7f));
            Turn(HumanBodyBones.UpperChest, torso);
            Turn(HumanBodyBones.Neck, Quaternion.Slerp(torso, gaze, 0.45f));
            Turn(HumanBodyBones.Head, gaze);
            Vector3 neck = _bone[(int)HumanBodyBones.Neck].position;

            Vector3 forward = heading * Vector3.forward, right = heading * Vector3.right;
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                Leg(k, side, World(k == 0 ? _pose.footL : _pose.footR), root, body, turn, k == 0 ? _pitchL : _pitchR);

                // hands that hold something real go exactly there
                Vector3 hand = hips + torso * (k == 0 ? _pose.handL : _pose.handR);
                bool flat = false;          // palm down on a surface, rather than following the forearm
                float curl = 28f;
                switch (motor.State)
                {
                    case Move.Swing when motor.Hook != null && k == 1:
                        Vector3 shoulder = _bone[(int)HumanBodyBones.RightUpperArm].position;
                        hand = shoulder + (motor.Hook.transform.position - shoulder).normalized;
                        curl = 78f;
                        break;
                    case Move.Hang: case Move.Mantle:
                        hand = motor.LedgePoint + right * (side * 0.24f) + motor.WallNormal * 0.07f + Vector3.up * 0.02f;
                        flat = true;
                        break;
                    case Move.Vault when k == 1:
                        hand = motor.LedgePoint + right * 0.3f + Vector3.up * 0.06f;
                        flat = true;
                        break;
                    case Move.Ground when motor.Crouched && k == 1:
                        hand = root + forward * 0.42f + right * 0.24f + Vector3.up * 0.07f;
                        flat = true;
                        break;
                    case Move.Glide: case Move.Slam: curl = 78f; break;
                    case Move.Ground: case Move.WallRun: curl = Mathf.Lerp(28f, 58f, speed / 10f); break;
                }
                Arm(k, side, hand, torso, flat, forward, right, curl);
            }
            HandWorld = _bone[(int)HumanBodyBones.RightMiddleProximal]?.position ?? _bone[(int)HumanBodyBones.RightHand].position;

            // the glider hangs from both fists
            _open = Mathf.MoveTowards(_open, motor.State == Move.Glide ? 1f : 0f, dt / 0.16f);
            if (canopy.gameObject.activeSelf != _open > 0f) canopy.gameObject.SetActive(_open > 0f);
            if (_open > 0f)
            {
                Vector3 fists = (_bone[(int)HumanBodyBones.LeftHand].position + _bone[(int)HumanBodyBones.RightHand].position) * 0.5f;
                canopy.SetPositionAndRotation(fists, Quaternion.Slerp(body, heading, 0.4f) * Quaternion.Euler(Mathf.Sin(Time.time * 3.1f) * 2f, 0f, Mathf.Sin(Time.time * 2.3f) * 2.5f));
                canopy.localScale = new Vector3(_open, Mathf.Sqrt(_open), _open);
            }

            Cloth(neck - torso * new Vector3(0f, -0.02f, 0.085f), torso, dt);
            _started = true;
        }

        // ------------------------------------------------------------------ poses

        Pose Want(Quaternion heading, Vector3 v, float speed, float dt, out float rate)
        {
            FootDown = false;
            rate = 18f;
            float t = Time.time;
            switch (motor.State)
            {
                case Move.Ground: return Run(speed, dt, 0f, out rate);

                case Move.WallRun:
                {
                    // the wall side: +1 when it is on the right
                    float side = -Mathf.Sign(Vector3.Dot(motor.WallNormal, heading * Vector3.right));
                    Pose p = Run(speed, dt, side, out rate);
                    p.body = new Vector3(4f, 0f, side * 24f);
                    p.footL.x -= side * 0.05f;
                    p.footR.x -= side * 0.05f;
                    p.hips.y += 0.06f;
                    if (side > 0f) p.handR = new Vector3(0.52f, 0.62f, 0.12f); else p.handL = new Vector3(-0.52f, 0.62f, 0.12f);
                    return p;
                }

                case Move.Air:
                {
                    float up = Mathf.InverseLerp(-9f, 9f, v.y), flap = Mathf.Sin(t * 17f) * 0.05f * (1f - up);
                    var rise = new Pose
                    {
                        hips = new Vector3(0f, 0.94f, 0f), footL = new Vector3(-0.12f, 0.50f, 0.26f), footR = new Vector3(0.12f, 0.16f, -0.34f),
                        handL = new Vector3(-0.42f, 0.20f, -0.26f), handR = new Vector3(0.36f, 0.62f, 0.34f), spine = new Vector3(10f, 0f, 0f), body = new Vector3(4f, 0f, 0f),
                    };
                    var fall = new Pose
                    {
                        hips = new Vector3(0f, 0.94f, 0f), footL = new Vector3(-0.17f, 0.30f, 0.20f), footR = new Vector3(0.17f, 0.16f, -0.10f),
                        handL = new Vector3(-0.58f, 0.74f + flap, 0f), handR = new Vector3(0.58f, 0.74f - flap, 0f), spine = new Vector3(12f, 0f, 0f), body = Vector3.zero,
                    };
                    if (_flip < 1f)     // tuck for the somersault
                    {
                        rise.footL = new Vector3(-0.11f, 0.62f, 0.20f); rise.footR = new Vector3(0.11f, 0.58f, 0.16f);
                        rise.handL = new Vector3(-0.2f, 0.12f, 0.34f); rise.handR = new Vector3(0.2f, 0.12f, 0.34f);
                        rise.spine = new Vector3(38f, 0f, 0f);
                        rate = 24f;
                        return rise;
                    }
                    rate = 12f;
                    return Pose.Lerp(fall, rise, up);
                }

                case Move.Dash:
                    rate = 34f;
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.95f, 0f), footL = new Vector3(-0.1f, 0.12f, -0.22f), footR = new Vector3(0.1f, 0.30f, 0.02f),
                        handL = new Vector3(-0.3f, 0.12f, -0.34f), handR = new Vector3(0.3f, 0.12f, -0.34f), spine = new Vector3(14f, 0f, 0f), body = new Vector3(52f, 0f, 0f),
                    };

                case Move.Slide:
                    rate = 22f;
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.27f, -0.12f), footL = new Vector3(-0.13f, 0.16f, 0.76f), footR = new Vector3(0.12f, 0.08f, 0.42f),
                        handL = new Vector3(-0.42f, 0.02f, -0.18f), handR = new Vector3(0.34f, 0.46f, 0.32f), spine = new Vector3(-34f, 14f, 0f), body = Vector3.zero,
                    };

                case Move.Vault:        // one hand on it, legs through to the side
                    rate = 30f;
                    return new Pose
                    {
                        hips = new Vector3(0.05f, 0.52f, -0.05f), footL = new Vector3(-0.14f, 0.10f, 0.42f), footR = new Vector3(0.05f, 0.16f, 0.30f),
                        handL = new Vector3(-0.45f, 0.55f, 0.20f), handR = new Vector3(0.3f, 0f, 0.2f), spine = new Vector3(20f, 8f, 0f), body = new Vector3(0f, 0f, -42f),
                    };

                case Move.Grind:        // side on, low, arms out for balance
                {
                    float wobble = Mathf.Sin(t * 6.3f) * 0.6f + Mathf.Sin(t * 3.7f);
                    rate = 14f;
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.68f + 0.02f * wobble, 0f), footL = new Vector3(-0.30f, 0.09f, 0f), footR = new Vector3(0.27f, 0.09f, 0f),
                        handL = new Vector3(-0.62f, 0.52f + 0.07f * wobble, 0.10f), handR = new Vector3(0.60f, 0.62f - 0.07f * wobble, 0.05f),
                        spine = new Vector3(24f, -12f, 4f * wobble), body = new Vector3(0f, 78f, 2.5f * wobble),
                    };
                }

                case Move.Glide:
                {
                    float trail = Mathf.Clamp01(speed / 12f), kick = Mathf.Sin(t * 2.6f) * 0.05f;
                    rate = 11f;
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.95f, 0f), footL = new Vector3(-0.10f, 0.16f, -0.10f + kick), footR = new Vector3(0.10f, 0.24f, -0.20f - kick),
                        handL = new Vector3(-0.27f, 0.99f, 0.06f), handR = new Vector3(0.27f, 0.99f, 0.06f), spine = new Vector3(-6f, 0f, 0f), body = new Vector3(20f * trail, 0f, 0f),
                    };
                }

                case Move.Slam:
                    rate = 24f;
                    if (motor.StateTime < 0.13f) return Tuck();
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.95f, 0f), footL = new Vector3(-0.13f, 0.50f, 0.26f), footR = new Vector3(0.11f, 0.20f, -0.16f),
                        handL = new Vector3(-0.42f, 0.92f, -0.12f), handR = new Vector3(0.18f, 0.02f, 0.40f), spine = new Vector3(22f, -14f, 0f), body = new Vector3(8f, 0f, 0f),
                    };

                case Move.WallSlide:
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.86f, -0.08f), footL = new Vector3(-0.14f, 0.40f, 0.30f), footR = new Vector3(0.14f, 0.12f, 0.30f),
                        handL = new Vector3(-0.24f, 0.78f, 0.30f), handR = new Vector3(0.24f, 0.62f, 0.30f), spine = new Vector3(-6f, 0f, 0f), body = Vector3.zero,
                    };

                case Move.Hang:
                {
                    float sway = Mathf.Sin(t * 5f) * 0.05f * Mathf.Exp(-motor.StateTime);
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.86f, -0.02f), footL = new Vector3(-0.1f, 0.06f, 0.10f + sway), footR = new Vector3(0.1f, 0.18f, 0.22f - sway),
                        handL = new Vector3(-0.24f, 1f, 0.3f), handR = new Vector3(0.24f, 1f, 0.3f), spine = Vector3.zero, body = Vector3.zero,
                    };
                }

                case Move.Mantle:
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.86f, -0.05f), footL = new Vector3(-0.12f, 0.52f, 0.26f), footR = new Vector3(0.12f, 0.12f, -0.12f),
                        handL = new Vector3(-0.24f, 0.1f, 0.3f), handR = new Vector3(0.24f, 0.1f, 0.3f), spine = new Vector3(34f, 0f, 0f), body = Vector3.zero,
                    };

                default:    // Swing: the body hangs off the rope and the legs trail or kick
                {
                    Vector3 rope = motor.Hook != null ? Quaternion.Inverse(heading) * (motor.Hook.transform.position - motor.Chest).normalized : Vector3.up;
                    float pitch = Mathf.Clamp(Mathf.Atan2(rope.z, rope.y) * Mathf.Rad2Deg, -80f, 80f) * 0.75f, roll = Mathf.Clamp(-Mathf.Atan2(rope.x, rope.y) * Mathf.Rad2Deg, -50f, 50f) * 0.75f;
                    float kick = Mathf.Clamp(v.y * 0.03f, -0.3f, 0.3f);
                    rate = 14f;
                    return new Pose
                    {
                        hips = new Vector3(0f, 0.92f, 0f), footL = new Vector3(-0.1f, 0.22f, 0.12f + kick), footR = new Vector3(0.1f, 0.08f, -0.10f + kick),
                        handL = new Vector3(-0.44f, 0.34f, -0.16f), handR = new Vector3(0.2f, 1f, 0.1f), spine = Vector3.zero, body = new Vector3(pitch, 0f, roll),
                    };
                }
            }
        }

        static Pose Tuck() => new Pose
        {
            hips = new Vector3(0f, 0.40f, 0f), footL = new Vector3(-0.11f, 0.12f, 0.16f), footR = new Vector3(0.11f, 0.09f, 0.10f),
            handL = new Vector3(-0.2f, 0.08f, 0.36f), handR = new Vector3(0.2f, 0.08f, 0.36f), spine = new Vector3(52f, 0f, 0f), body = Vector3.zero,
        };

        Pose Run(float speed, float dt, float wallSide, out float rate)
        {
            _pitchL = _pitchR = 0f;
            if (motor.Crouched)
            {
                rate = 34f;
                return new Pose
                {
                    hips = new Vector3(0f, 0.44f, -0.06f), footL = new Vector3(-0.17f, 0.08f, 0.24f), footR = new Vector3(0.15f, 0.13f, -0.32f),
                    handL = new Vector3(-0.50f, 0.52f, -0.34f), handR = new Vector3(0.2f, 0f, 0.4f), spine = new Vector3(44f, 12f, 0f), body = Vector3.zero,
                };
            }
            float a = Mathf.Clamp01(speed / 10f), go = Mathf.Clamp01(speed / 2.5f);
            float stride = Mathf.Lerp(1.1f, 3.5f, Mathf.InverseLerp(1f, 13f, speed));      // metres per full cycle, so the feet do not skate
            _phase += speed / (stride * 1.05f) * Mathf.PI * dt;
            int step = Mathf.FloorToInt(_phase / Mathf.PI);
            if (step != _lastStep && speed > 2f)
            {
                FootDown = true;
                FootWorld = motor.RenderPosition - (wallSide != 0f ? motor.WallNormal * 0.3f : Vector3.zero);
            }
            _lastStep = step;

            // toes up at the strike, heel up through the push
            float Heel(float phase) { float s = Mathf.Sin(phase); return go * (Mathf.Lerp(-16f, 52f, Mathf.Pow((1f - s) * 0.5f, 1.4f)) + Mathf.Max(0f, Mathf.Cos(phase)) * 14f * a); }
            _pitchL = Heel(_phase);
            _pitchR = Heel(_phase + Mathf.PI);
            Vector3 Foot(float side, float phase)
            {
                float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
                float swing = Mathf.Max(0f, c);                                         // forward swing is off the ground
                float lift = swing * (0.14f + 0.26f * a) + Mathf.Max(0f, -s) * a * 0.24f;  // heel kicks up behind
                return new Vector3(side * Mathf.Lerp(0.13f, 0.07f, a), 0.07f + lift * go, (s * 0.52f * Mathf.Lerp(0.5f, 1f, a) - 0.04f * a) * go);
            }
            Vector3 Hand(float side, float phase)
            {
                float s = Mathf.Sin(phase) * go;
                return new Vector3(side * (0.27f - 0.05f * Mathf.Abs(s)), Mathf.Lerp(0.02f, 0.2f + 0.16f * s, go * 0.9f), Mathf.Lerp(0.04f, 0.12f + 0.32f * a * s, go));
            }
            float breathe = Mathf.Sin(Time.time * 2.2f) * 0.008f * (1f - go);
            rate = speed < 1f ? 12f : 40f;
            return new Pose
            {
                hips = new Vector3(0f, 0.93f - 0.04f * a + breathe + Mathf.Abs(Mathf.Cos(_phase)) * 0.06f * a, 0f),
                footL = Foot(-1f, _phase), footR = Foot(1f, _phase + Mathf.PI),
                handL = Hand(-1f, _phase + Mathf.PI), handR = Hand(1f, _phase),
                spine = new Vector3(5f * go + 13f * a, Mathf.Sin(_phase) * 11f * go, 0f),
                body = new Vector3(5f * a, 0f, 0f),
            };
        }

        // ------------------------------------------------------------------ bones

        // Middle joint of a two-bone chain. Pulls the end in when it is out of reach.
        static Vector3 Bend(Vector3 a, ref Vector3 end, float l1, float l2, Vector3 pole)
        {
            Vector3 d = end - a;
            float len = Mathf.Clamp(d.magnitude, 0.12f, (l1 + l2) * 0.995f);
            Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.down;
            end = a + dir * len;
            float along = (l1 * l1 - l2 * l2 + len * len) / (2f * len);
            Vector3 side = Vector3.ProjectOnPlane(pole, dir).normalized;
            return a + dir * along + side * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
        }

        void Leg(int k, float side, Vector3 foot, Vector3 root, Quaternion body, Quaternion turn, float pitch)
        {
            HumanBodyBones thigh = HumanBodyBones.LeftUpperLeg + k, shin = HumanBodyBones.LeftLowerLeg + k, ankle = HumanBodyBones.LeftFoot + k;
            bool planted = motor.State == Move.Ground && _roll >= 1f || motor.State == Move.Grind || motor.State == Move.WallRun;
            if (planted)
            {
                Vector3 off = foot - root;
                if (motor.State == Move.Ground) foot.y -= (_slope.x * off.x + _slope.z * off.z) / _slope.y;
                foot.y += Mathf.Sin(Mathf.Max(0f, pitch) * Mathf.Deg2Rad) * 0.13f;        // rolls over the ball of the foot, not through the floor
            }
            foot.y += planted ? 0.02f : 0f;
            Vector3 hip = _bone[(int)thigh].position, pole = body * new Vector3(side * 0.12f, 0.2f, 1f);
            Vector3 knee = Bend(hip, ref foot, _thigh, _shin, pole);
            Aim(thigh, Vector3.down, Vector3.forward, knee - hip, pole);
            Aim(shin, Vector3.down, Vector3.forward, foot - knee, pole);
            Vector3 down = (foot - knee).normalized, ahead = body * Vector3.forward;
            if (planted)
            {
                Quaternion sole = (motor.State == Move.Ground ? Quaternion.FromToRotation(Vector3.up, _slope) : Quaternion.identity) * turn;
                if (motor.State == Move.Ground) sole = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, _slope), _slope);
                Turn(ankle, sole * Quaternion.Euler(pitch, 0f, 0f));
                Turn(HumanBodyBones.LeftToes + k, sole * Quaternion.Euler(Mathf.Min(pitch, pitch * 0.35f), 0f, 0f));
            }
            else
            {
                Quaternion loose = Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, down).normalized + down * 0.45f, -down);
                Turn(ankle, loose);
                Turn(HumanBodyBones.LeftToes + k, loose);
            }
        }

        void Arm(int k, float side, Vector3 hand, Quaternion torso, bool flat, Vector3 forward, Vector3 right, float curl)
        {
            HumanBodyBones upper = HumanBodyBones.LeftUpperArm + k, fore = HumanBodyBones.LeftLowerArm + k, wrist = HumanBodyBones.LeftHand + k;
            Vector3 rest = Vector3.right * side;
            // the collar bone gives a little when the arm goes up
            Vector3 reach = Quaternion.Inverse(torso) * (hand - _bone[(int)upper].position);
            Turn(HumanBodyBones.LeftShoulder + k, torso * Quaternion.Euler(0f, 0f, side * Mathf.Clamp(reach.y * 40f, -6f, 22f)));
            Vector3 shoulder = _bone[(int)upper].position;
            float raised = Mathf.InverseLerp(-0.1f, 0.4f, reach.y);
            Vector3 pole = torso * Vector3.Lerp(new Vector3(side * 0.45f, -0.5f, -1f), new Vector3(side, -0.35f, -0.35f), raised);
            Vector3 elbow = Bend(shoulder, ref hand, _upperArm, _forearm, pole);
            Aim(upper, rest, Vector3.back, elbow - shoulder, pole);
            Aim(fore, rest, Vector3.back, hand - elbow, pole);
            if (flat) Aim(wrist, rest, Vector3.back, forward - Vector3.up * 0.1f, right * side);
            else Aim(wrist, rest, Vector3.back, hand - elbow + torso * Vector3.forward * (_forearm * 0.2f), pole);
            if (flat) curl = 14f;
            for (int i = 0; i < 12; i++)        // index to little, three joints each
            {
                int b = (int)(k == 0 ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal) + i;
                if (_bone[b] != null) _bone[b].localRotation = _restLocal[b] * Quaternion.AngleAxis(-side * curl, _curlAxis[b]);
            }
        }

        // ------------------------------------------------------------------ skeleton

        readonly Transform[] _bone = new Transform[(int)HumanBodyBones.LastBone];
        readonly Quaternion[] _rest = new Quaternion[(int)HumanBodyBones.LastBone], _restLocal = new Quaternion[(int)HumanBodyBones.LastBone];
        readonly Vector3[] _curlAxis = new Vector3[(int)HumanBodyBones.LastBone];
        readonly Quaternion[] _straight = new Quaternion[(int)HumanBodyBones.LastBone];     // takes the rest direction of a limb to the axis the poses use
        Vector3 _hipsOffset;
        float _thigh, _shin, _upperArm, _forearm;

        void Measure()
        {
            var t = model.transform;
            t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < _bone.Length; i++)
            {
                _straight[i] = Quaternion.identity;
                if ((_bone[i] = model.GetBoneTransform((HumanBodyBones)i)) == null) continue;
                _rest[i] = _bone[i].rotation;
                _restLocal[i] = _bone[i].localRotation;
                _curlAxis[i] = Quaternion.Inverse(_rest[i]) * Vector3.forward;
            }
            Vector3 P(HumanBodyBones b) => _bone[(int)b].position;
            t.localScale *= HipHeight / P(HumanBodyBones.LeftUpperLeg).y;
            _hipsOffset = P(HumanBodyBones.Hips) - (P(HumanBodyBones.LeftUpperLeg) + P(HumanBodyBones.RightUpperLeg)) * 0.5f;
            _thigh = Vector3.Distance(P(HumanBodyBones.LeftUpperLeg), P(HumanBodyBones.LeftLowerLeg));
            _shin = Vector3.Distance(P(HumanBodyBones.LeftLowerLeg), P(HumanBodyBones.LeftFoot));
            _upperArm = Vector3.Distance(P(HumanBodyBones.LeftUpperArm), P(HumanBodyBones.LeftLowerArm));
            _forearm = Vector3.Distance(P(HumanBodyBones.LeftLowerArm), P(HumanBodyBones.LeftHand));
            for (int k = 0; k < 2; k++)
            {
                void Straighten(HumanBodyBones a, HumanBodyBones b, Vector3 axis) => _straight[(int)a + k] = Quaternion.FromToRotation(P(b + k) - P(a + k), axis);
                Vector3 outward = k == 0 ? Vector3.left : Vector3.right;
                Straighten(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, Vector3.down);
                Straighten(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, Vector3.down);
                Straighten(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, outward);
                Straighten(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, outward);
            }
        }

        /// <summary>Puts a bone where the turn would carry it from the rest pose.</summary>
        void Turn(HumanBodyBones b, Quaternion turn) { if (_bone[(int)b] != null) _bone[(int)b].rotation = turn * _straight[(int)b] * _rest[(int)b]; }

        void Aim(HumanBodyBones b, Vector3 rest, Vector3 restHint, Vector3 to, Vector3 hint) =>
            Turn(b, Quaternion.LookRotation(to, hint) * Quaternion.Inverse(Quaternion.LookRotation(rest, restHint)));

        // ------------------------------------------------------------------ scarf

        void Cloth(Vector3 neck, Quaternion torso, float dt)
        {
            const float gap = 0.082f;
            const int sub = 2;
            for (int k = 0; k < scarf.Length; k++)
            {
                Vector3[] p = _cloth[k], q = _clothPrev[k];
                Vector3 pin = neck + torso * new Vector3((k - 0.5f) * 0.1f, 0f, 0f);
                if (!_started || (p[0] - pin).sqrMagnitude > 9f)
                    for (int i = 0; i < p.Length; i++) p[i] = q[i] = pin + Vector3.down * (gap * i * 0.4f) - motor.Facing * (gap * i * 0.9f);
                float h = dt / sub;
                Vector3 from = p[0];
                for (int s = 1; s <= sub; s++)
                {
                    p[0] = Vector3.Lerp(from, pin, s / (float)sub);
                    for (int i = 1; i < p.Length; i++)
                    {
                        float f = Time.time * 7f + k * 7f - i * 0.45f;
                        Vector3 gust = new Vector3(Mathf.PerlinNoise(f, 1f) - 0.5f, Mathf.PerlinNoise(f, 5f) - 0.42f, Mathf.PerlinNoise(f, 9f) - 0.5f) * 60f + new Vector3(2.5f, 0f, 1f);
                        Vector3 vel = (p[i] - q[i]) * Mathf.Exp(-5f * h);
                        q[i] = p[i];
                        p[i] += vel + (gust + Vector3.down * 9f) * (h * h);
                    }
                    for (int it = 0; it < 4; it++)
                        for (int i = 1; i < p.Length; i++)
                        {
                            Vector3 d = p[i] - p[i - 1];
                            float len = Mathf.Max(d.magnitude, 1e-4f);
                            Vector3 fix = d * ((len - gap) / len);
                            if (i == 1) p[i] -= fix; else { p[i] -= fix * 0.5f; p[i - 1] += fix * 0.5f; }
                        }
                }
                // a wave runs down it with the wind; drawn only, the cloth itself stays calm
                float gale = Mathf.Clamp01(motor.Velocity.magnitude / 12f);
                Vector3 across = Vector3.Cross(p[^1] - p[0], Vector3.up).normalized, over = Vector3.Cross(across, p[^1] - p[0]).normalized;
                for (int i = 0; i < p.Length; i++)
                {
                    float w = i / (p.Length - 1f), a = i * 0.95f - Time.time * 19f + k * 1.7f;
                    _drawn[i] = p[i] + (over * Mathf.Sin(a) + across * (0.6f * Mathf.Sin(a * 0.7f + 1f))) * (0.085f * w * (0.25f + gale));
                }
                scarf[k].SetPositions(_drawn);
            }
        }
    }
}
