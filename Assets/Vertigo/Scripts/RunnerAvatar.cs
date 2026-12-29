using UnityEngine;

namespace Vertigo
{
    /// <summary>
    /// The body. No clips and no rig: every frame the state picks where the hips, hands and feet want to be, those
    /// targets are eased, and two-bone IK fills in knees and elbows. Lean, squash and the scarf come from the motion.
    /// Local space is feet at the origin, facing +z.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class RunnerAvatar : MonoBehaviour
    {
        public RunnerMotor motor;
        [Tooltip("Hips, torso, head, then left and right: thigh, shin, foot, upper arm, forearm, hand")] public Transform[] parts;
        public LineRenderer[] scarf;

        public const float Thigh = 0.46f, Shin = 0.46f, UpperArm = 0.30f, Forearm = 0.29f;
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
        float _phase, _squash, _squashV, _flip = 1f, _lean, _blend, _hookSide;
        Vector3 _facing = Vector3.forward, _lastVel;
        Vector3[][] _cloth, _clothPrev;
        Vector3[] _drawn;
        bool _started, _hidden;
        int _lastStep;

        void Awake()
        {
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
                case Vertigo.Beat.Land: _squashV -= Mathf.Clamp(power * 0.42f, 1f, 9f); break;
                case Vertigo.Beat.Respawn: _started = false; break;
            }
            if (b != Vertigo.Beat.DoubleJump && b != Vertigo.Beat.Land) _flip = 1f;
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
            float stretch = 1f + _squash + (motor.State == Move.Air ? Mathf.Clamp(Mathf.Abs(v.y) * 0.004f, 0f, 0.1f) : 0f);

            // bank into turns
            Vector3 accel = Quaternion.Inverse(heading) * (v - _lastVel) / dt;
            _lastVel = v;
            _lean = Mathf.Lerp(_lean, motor.State == Move.Ground || motor.State == Move.Slide ? Mathf.Clamp(-accel.x * 0.35f, -20f, 20f) : 0f, 1f - Mathf.Exp(-8f * dt));

            Pose want = Want(heading, v, speed, dt, out float rate);
            _pose = _started ? Pose.Lerp(_pose, want, 1f - Mathf.Exp(-rate * dt)) : want;

            _flip = Mathf.MoveTowards(_flip, 1f, dt / 0.42f);
            float spin = _flip < 1f ? 360f * Mathf.SmoothStep(0f, 1f, _flip) : 0f;

            // whole body turns about the hips
            Vector3 pivot = Vector3.up * _pose.hips.y;
            Quaternion body = heading * Quaternion.Euler(_pose.body.x + spin, _pose.body.y, _pose.body.z + _lean);
            Vector3 root = motor.RenderPosition;
            float wide = 1f / Mathf.Sqrt(stretch);
            Vector3 World(Vector3 p)
            {
                p = body * (p - pivot) + pivot;
                return root + new Vector3(p.x, p.y * stretch, p.z);
            }

            Vector3 hips = World(_pose.hips);
            Quaternion torso = body * Quaternion.Euler(_pose.spine);
            Vector3 neck = hips + torso * new Vector3(0f, 0.56f, 0f) * stretch;
            Quaternion gaze = Quaternion.Slerp(torso, heading * Quaternion.Euler(Mathf.Clamp(-v.y * 1.1f, -18f, 18f), 0f, 0f), _flip < 1f ? 0f : 0.7f);
            Set(0, hips, torso, wide, stretch);
            Set(1, hips, torso, wide, stretch);
            Set(2, neck, gaze, wide, stretch);

            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -1f : 1f;
                int at = 3 + k * 6;
                Vector3 hip = hips + torso * new Vector3(side * 0.1f, -0.02f, 0f), foot = World(k == 0 ? _pose.footL : _pose.footR);
                Vector3 knee = Bend(hip, ref foot, Thigh, Shin, body * new Vector3(side * 0.15f, 0.2f, 1f));
                Vector3 shin = (foot - knee).normalized;
                Bone(at, hip, knee, body * Vector3.forward);
                Bone(at + 1, knee, foot, body * Vector3.forward);
                Vector3 toe = Vector3.ProjectOnPlane(body * Vector3.forward, shin).normalized;
                bool planted = motor.State == Move.Ground && foot.y - root.y < 0.12f;
                parts[at + 2].SetPositionAndRotation(foot, planted ? heading : Quaternion.LookRotation(toe - shin * -0.35f, -shin));

                Vector3 shoulder = hips + torso * new Vector3(side * 0.2f, 0.47f * stretch, 0f);
                Vector3 hand = hips + torso * (k == 0 ? _pose.handL : _pose.handR);
                // hands that hold something real go exactly there
                if (motor.State == Move.Swing && motor.Hook != null && k == 1) hand = shoulder + (motor.Hook.transform.position - shoulder).normalized * 0.57f;
                else if (motor.State == Move.Hang || motor.State == Move.Mantle)
                    hand = motor.LedgePoint + Vector3.Cross(Vector3.up, -motor.WallNormal) * (side * 0.24f) + Vector3.up * 0.03f;
                Vector3 elbow = Bend(shoulder, ref hand, UpperArm, Forearm, torso * new Vector3(side * 0.5f, -0.5f, -1f));
                Bone(at + 3, shoulder, elbow, torso * Vector3.forward);
                Bone(at + 4, elbow, hand, torso * Vector3.forward);
                parts[at + 5].SetPositionAndRotation(hand, Quaternion.LookRotation((hand - elbow).normalized, torso * Vector3.up));
                if (k == 1) HandWorld = hand;
            }

            Cloth(neck - body * Vector3.forward * 0.09f - Vector3.up * 0.02f, torso, dt);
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
                    p.footL.x += side * 0.12f;
                    p.footR.x += side * 0.12f;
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
                        handL = new Vector3(-0.38f, 0.50f, -0.22f), handR = new Vector3(0.34f, 0.72f, 0.30f), spine = new Vector3(10f, 0f, 0f), body = new Vector3(4f, 0f, 0f),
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

        Pose Run(float speed, float dt, float wallSide, out float rate)
        {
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
                hips = new Vector3(0f, 0.92f - 0.05f * a + breathe + Mathf.Abs(Mathf.Cos(_phase)) * 0.06f * a, 0f),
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

        void Bone(int k, Vector3 from, Vector3 to, Vector3 hint) => parts[k].SetPositionAndRotation(from, Quaternion.LookRotation(to - from, hint));

        void Set(int k, Vector3 at, Quaternion rot, float wide, float tall)
        {
            parts[k].SetPositionAndRotation(at, rot);
            parts[k].localScale = new Vector3(wide, tall, wide);
        }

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
