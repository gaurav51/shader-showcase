using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Entropy
{
    /// <summary>
    /// 1,600 rigidbodies that tweens build into a shape and physics then destroys, over and over.
    /// A block is always in one of three states: Free (PhysX owns it), Flying (a tween owns it) or
    /// Held (it follows its slot in the shape). Tweens start from wherever physics left the block, and
    /// flying blocks stay solid, so they plough through rubble that has not taken off yet.
    /// Everything is drawn from one buffer in two calls: the blocks, and their reflection in the floor.
    /// </summary>
    public class EntropyShow : MonoBehaviour
    {
        class Act
        {
            public string title, line;
            public Slot[] slots;
            public Vector3 centre;
            public Quaternion tilt = Quaternion.identity;
            public float spin;                          // degrees per second
            public float flight = 1.7f, spread = 2.4f;  // seconds per block, seconds between first and last
            public int turns;                           // whole turns round the centre on the way in
            public Func<float, float> ease = Tween.InOutCubic;
            public Color a, b, c;                       // palette
            public float distance, pitch, look;         // camera
            public Func<IEnumerator> destroy;
        }

        enum State : byte { Free, Flying, Held }

        [StructLayout(LayoutKind.Sequential)]
        struct Instance { public Vector4 posHeat, rot, halfBevel, color; }

        public Mesh blockMesh, propMesh;
        public Material blockMaterial, mirrorMaterial;
        public ParticleSystem sparks;
        public EntropyCamera cam;
        public EntropyAudio sound;

        /// <summary>Raised once a frame when everything has been queued for drawing. The recorder uses it.</summary>
        public event Action Drawn;

        const int N = EntropyShapes.Count, MaxLinks = 40;
        const float Step = 0.02f, Gravity = -14f;
        // Shapes must turn dynamic before they are touched; polling once a frame is too coarse for that.
        static readonly WaitForFixedUpdate PhysicsStep = new WaitForFixedUpdate();

        Act[] _acts;
        Act _act;

        readonly Rigidbody[] _rb = new Rigidbody[N];
        readonly Transform[] _tf = new Transform[N];
        readonly State[] _state = new State[N];
        readonly Vector3[] _fromPos = new Vector3[N], _fromSize = new Vector3[N], _prevPos = new Vector3[N], _pos = new Vector3[N];
        readonly Quaternion[] _fromRot = new Quaternion[N], _prevRot = new Quaternion[N], _rot = new Quaternion[N];
        readonly float[] _start = new float[N], _began = new float[N], _duration = new float[N], _heat = new float[N];
        readonly Color[] _fromColor = new Color[N], _color = new Color[N];
        readonly Dictionary<Collider, int> _index = new Dictionary<Collider, int>(N);
        readonly Collider[] _hits = new Collider[N];

        Rigidbody _striker;             // meteor, wrecking ball, domino drop and singularity
        Vector3 _strikerPrev, _strikerPos;
        float _strikerHeat;
        Vector3? _anchor;               // top of the wrecking ball's chain
        float _angle, _pulse = 1f, _well, _gravity = Gravity, _slow = 1f;
        bool _healing, _skip;

        Vector4 _glow, _shock;          // xyz + strength; xz + radius + strength
        Color _glowColor = Color.white;

        GraphicsBuffer _blockBuffer, _propBuffer;
        MaterialPropertyBlock _blockProps, _propProps;
        readonly Instance[] _blocks = new Instance[N], _props = new Instance[MaxLinks + 1];

        public string Title => _act.title;
        public string Line => _act.line;
        public int ActIndex { get; private set; }
        /// <summary>Blocks that a tween, not PhysX, is moving right now.</summary>
        public int Tweened { get; private set; }
        /// <summary>True from the moment a shape is complete until it is destroyed.</summary>
        public bool Built { get; private set; }

        /// <summary>Furthest any block is from its slot. Near zero when a shape is complete.</summary>
        public float WorstError()
        {
            float worst = 0f;
            for (int i = 0; i < N; i++)
            {
                float e = Vector3.Distance(_rb[i].position, Target(i).pos);
                if (!(e <= worst)) worst = e;   // also lets NaN through
            }
            return worst;
        }

        // ------------------------------------------------------------------ set-up

        void Awake()
        {
            Color C(float r, float g, float b) => new Color(r, g, b);
            _acts = new[]
            {
                new Act { title = "ORBIT", line = "a planet, until something finds it", slots = EntropyShapes.Planet(), destroy = Meteor,
                    centre = new Vector3(0f, 10.5f, 0f), tilt = Quaternion.Euler(14f, 0f, -19f), spin = 14f, turns = 1, spread = 2.8f,
                    a = C(0.03f, 0.16f, 0.42f), b = C(0.1f, 0.62f, 0.72f), c = C(0.98f, 0.62f, 0.25f), distance = 28f, pitch = 8f, look = 9.2f },
                new Act { title = "BABEL", line = "forty courses, no mortar", slots = EntropyShapes.Tower(), destroy = WreckingBall,
                    flight = 1.3f, spread = 3.6f, ease = Tween.OutCubic, turns = 1,
                    a = C(0.93f, 0.86f, 0.74f), b = C(0.86f, 0.3f, 0.12f), c = C(0.3f, 0.05f, 0.09f), distance = 35f, pitch = 9f, look = 8.5f },
                new Act { title = "BLOOM", line = "one push, sixteen hundred dominoes", slots = EntropyShapes.Bloom(), destroy = Dominoes,
                    flight = 1.2f, spread = 2.8f, ease = Tween.InOutBack,
                    a = C(1f, 0.82f, 0.3f), b = C(0.93f, 0.16f, 0.4f), c = C(0.2f, 0.07f, 0.5f), distance = 31f, pitch = 42f, look = 0f },
                new Act { title = "KNOT", line = "a loop with nowhere to go but in", slots = EntropyShapes.Knot(), destroy = Singularity,
                    centre = new Vector3(0f, 9f, 0f), tilt = Quaternion.Euler(-62f, 0f, 0f), spin = 28f, spread = 3.4f, flight = 1.5f,
                    a = C(0.02f, 0.75f, 0.85f), b = C(0.32f, 0.2f, 0.95f), c = C(0.98f, 0.2f, 0.62f), distance = 29f, pitch = 8f, look = 8.5f },
                new Act { title = "HEART", line = "it was always going to be too much", slots = EntropyShapes.Heart(), destroy = Heartbeat,
                    centre = new Vector3(0f, 8.6f, 0f), spin = 0f, spread = 2.2f, flight = 1.8f, ease = Tween.InOutBack,
                    a = C(0.42f, 0.01f, 0.05f), b = C(0.9f, 0.04f, 0.1f), c = C(1f, 0.32f, 0.4f), distance = 29f, pitch = 5f, look = 7.6f },
            };
            _act = _acts[0];

            Time.fixedDeltaTime = Step;
            Physics.defaultMaxDepenetrationVelocity = 3f;   // a crowded release should shove, not detonate

            var floor = new GameObject("Floor Collider").AddComponent<BoxCollider>();
            floor.transform.SetParent(transform);
            floor.size = new Vector3(600f, 10f, 600f);
            floor.center = Vector3.down * 5f;
            floor.sharedMaterial = new PhysicsMaterial { dynamicFriction = 0.6f, staticFriction = 0.7f, bounciness = 0.15f };

            var blockPhysics = new PhysicsMaterial { dynamicFriction = 0.45f, staticFriction = 0.55f, bounciness = 0.1f };
            var pile = new System.Random(3);
            float R() => (float)pile.NextDouble() * 2f - 1f;
            for (int i = 0; i < N; i++)
            {
                var go = new GameObject("Block");
                go.transform.SetParent(transform);
                go.transform.SetPositionAndRotation(new Vector3(R() * 13f, 1f + (R() + 1f) * 5f, R() * 13f), Quaternion.Euler(R() * 180f, R() * 180f, R() * 180f));
                go.transform.localScale = _acts[0].slots[i].size;
                var col = go.AddComponent<BoxCollider>();
                col.sharedMaterial = blockPhysics;
                _index[col] = i;
                _rb[i] = go.AddComponent<Rigidbody>();
                _rb[i].maxLinearVelocity = 70f;
                _rb[i].mass = 0.5f;
                _tf[i] = go.transform;
                _prevPos[i] = _pos[i] = go.transform.position;
                _prevRot[i] = _rot[i] = go.transform.rotation;
                _color[i] = new Color(0.12f, 0.13f, 0.16f);
                _start[i] = float.PositiveInfinity;
            }

            var ball = new GameObject("Striker");
            ball.transform.SetParent(transform);
            ball.AddComponent<SphereCollider>();
            _striker = ball.AddComponent<Rigidbody>();
            _striker.isKinematic = true;
            ball.SetActive(false);

            int stride = Marshal.SizeOf<Instance>();
            _blockBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, N, stride);
            _propBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _props.Length, stride);
            _blockProps = new MaterialPropertyBlock();
            _blockProps.SetBuffer("_Pieces", _blockBuffer);
            _propProps = new MaterialPropertyBlock();
            _propProps.SetBuffer("_Pieces", _propBuffer);
        }

        void Start() => Play(0);

        void OnDestroy()
        {
            _blockBuffer?.Dispose();
            _propBuffer?.Dispose();
            Time.timeScale = 1f;
            Physics.gravity = new Vector3(0f, -9.81f, 0f);
            Physics.defaultMaxDepenetrationVelocity = 10f;
        }

        // ------------------------------------------------------------------ the show

        /// <summary>Drops whatever is going on and starts building the given act.</summary>
        public void Play(int act)
        {
            StopAllCoroutines();
            HideStriker();
            Built = _healing = _skip = false;
            _slow = _pulse = 1f;
            _well = 0f;
            _gravity = Gravity;
            _glow.w = _shock.w = 0f;
            for (int i = 0; i < N; i++)
                if (_state[i] != State.Free) Release(i);
            StartCoroutine(Show(act));
        }

        IEnumerator Show(int first)
        {
            yield return Wait(1.6f);
            for (int a = first; ; a = (a + 1) % _acts.Length)
            {
                Assemble(a);
                while (Tweened < N || !AllHeld()) yield return null;
                Built = true;
                yield return Wait(2.6f);
                yield return _act.destroy();
                yield return Wait(1.2f);
                HideStriker();
            }
        }

        void Assemble(int a)
        {
            ActIndex = a;
            _act = _acts[a];
            _angle = 0f;
            _healing = true;
            _skip = false;
            StartCoroutine(Tween.Run(_gravity, Gravity, 0.5f, Tween.Linear, g => _gravity = g));
            cam.Frame(_act.distance, _act.pitch, _act.look);
            for (int i = 0; i < N; i++)
                Fly(i, _act.slots[i].order * _act.spread + UnityEngine.Random.value * 0.2f, _act.flight);
        }

        void Fly(int i, float delay, float duration)
        {
            _start[i] = Time.fixedTime + delay;
            _duration[i] = duration;
        }

        bool AllHeld()
        {
            for (int i = 0; i < N; i++) if (_state[i] != State.Held) return false;
            return true;
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !_skip; t += Tween.RealDelta) yield return null;
            _skip = false;
        }

        IEnumerator Meteor()
        {
            Vector3 target = _act.centre + new Vector3(0f, 0.6f, 0f);
            Vector3 from = target + cam.transform.right * 46f + Vector3.up * 26f + cam.Flat * 26f;
            Vector3 dir = (target - from).normalized;
            ShowStriker(from, 2.6f, 1f, 1500f);
            _striker.isKinematic = false;
            _striker.useGravity = false;
            _striker.linearVelocity = dir * 42f;
            Trail(true);
            _glowColor = new Color(1f, 0.45f, 0.15f);
            _glow.w = 30f;
            StartCoroutine(Tween.Run(1f, 0.55f, 0.7f, Tween.OutCubic, Slow));
            while (Vector3.Distance(_striker.position, target) > 7f) yield return PhysicsStep;

            _gravity = 0f;
            ReleaseAll();
            Vector3 hit = target - dir * 4.4f;
            Impact(hit, 1f, 220);
            Slow(0.08f);
            yield return Wait(1.1f);
            Push(target, 14f, 9f);
            StartCoroutine(Tween.Run(200f, 0f, 2.2f, Tween.OutCubic, w => _glow.w = w));
            yield return Tween.Run(0.08f, 1f, 2.8f, Tween.InCubic, Slow);
            Trail(false);
            _striker.useGravity = true;
            // gravity is a tween as well: the debris hangs, then remembers to fall
            yield return Tween.Run(0f, Gravity, 2.2f, Tween.InCubic, g => _gravity = g);
            Shock(Vector3.zero, 30f, 1.6f, 0.6f);
            yield return Wait(1.2f);
        }

        IEnumerator WreckingBall()
        {
            const float length = 16f;
            Vector3 side = cam.Right;
            Vector3 anchor = -side * 5.2f + Vector3.up * 25f;
            Vector3 hang = Quaternion.AngleAxis(-74f, cam.Flat) * Vector3.down * length;   // pulled back, away from the tower
            if (Vector3.Dot(hang, side) > 0f) hang = Quaternion.AngleAxis(74f, cam.Flat) * Vector3.down * length;

            ShowStriker(anchor + hang + Vector3.up * 30f, 3.4f, 0f, 900f);
            yield return Tween.Run(30f, 0f, 1.6f, Tween.OutBack, y =>
            {
                _anchor = anchor + Vector3.up * y;
                _striker.MovePosition(anchor + hang + Vector3.up * y);
            });
            yield return Wait(0.35f);

            _striker.isKinematic = false;
            _striker.useGravity = true;
            var joint = _striker.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedAnchor = anchor;
            joint.anchor = Vector3.zero;
            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
            joint.linearLimit = new SoftJointLimit { limit = length };

            // The tower turns real just before it is touched.
            while (Flat(_striker.position).magnitude > 4.6f + 1.7f + 0.9f) yield return PhysicsStep;
            ReleaseAll();
            while (Flat(_striker.position).magnitude > 4.6f + 1.7f) yield return PhysicsStep;
            Impact(_striker.position + side * 1.7f, 0.8f, 160);
            _glowColor = new Color(1f, 0.6f, 0.3f);
            StartCoroutine(Tween.Run(60f, 0f, 1f, Tween.OutCubic, w => _glow.w = w));
            yield return Tween.Run(0.14f, 1f, 2f, Tween.InQuad, Slow);
            yield return Wait(4.2f);

            Destroy(joint);
            _striker.isKinematic = true;
            Vector3 ball = _striker.position;
            sparks.Stop();
            yield return Tween.Run(0f, 45f, 1.3f, Tween.InCubic, y =>
            {
                _anchor = anchor + Vector3.up * y;
                _striker.MovePosition(ball + Vector3.up * y);
            });
            _anchor = null;
        }

        IEnumerator Dominoes()
        {
            ShowStriker(Vector3.up * 24f, 2.4f, 1f, 60f);
            _glowColor = new Color(1f, 0.7f, 0.3f);
            StartCoroutine(Tween.Run(0f, 26f, 0.6f, Tween.Linear, w => _glow.w = w));
            Trail(true);
            yield return Tween.Run(24f, 1.2f, 1.1f, Tween.InCubic, y => _striker.MovePosition(Vector3.up * y));
            Trail(false);
            ReleaseAll();
            Impact(Vector3.zero, 0.7f, 200);
            Shock(Vector3.zero, 17f, 3.4f, 1f);
            // Only the innermost ring is pushed. PhysX carries it to the other 1,568.
            for (int i = 0; i < 32; i++)
            {
                Vector3 outward = Flat(_rb[i].position).normalized;
                _rb[i].linearVelocity = outward * 0.9f;
                _rb[i].angularVelocity = Vector3.Cross(Vector3.up, outward) * 1.4f;
            }
            StartCoroutine(Tween.Run(60f, 0f, 2.5f, Tween.OutCubic, w => _glow.w = w));
            StartCoroutine(Tween.Run(1f, 0f, 2.5f, Tween.InQuad, h => _strikerHeat = h));
            cam.Frame(27f, 26f, 0.5f);
            yield return Tween.Run(0.45f, 1f, 3f, Tween.InQuad, Slow);
            yield return Wait(2.4f);
            yield return Tween.Run(1.2f, -1.6f, 0.6f, Tween.InQuad, y => _striker.MovePosition(Vector3.up * y));
        }

        IEnumerator Singularity()
        {
            Vector3 c = _act.centre;
            _gravity = 0f;
            ShowStriker(c, 0.01f, -1f, 100f);
            _glowColor = new Color(0.45f, 0.35f, 1f);
            StartCoroutine(Tween.Run(0f, 40f, 1.2f, Tween.Linear, w => { _glow = c; _glow.w = w; }));
            yield return Tween.Run(0.01f, 2.6f, 0.9f, Tween.OutElastic, Size);
            sound.Boom(0.4f, 0.6f);
            ReleaseAll();
            cam.Frame(26f, 22f, 8.5f);
            yield return Tween.Run(0f, 1f, 2.4f, Tween.InQuad, w => _well = w);
            yield return Wait(3.2f);

            // collapse, one held breath, then all of it back at once
            StartCoroutine(Tween.Run(1f, 3f, 0.7f, Tween.InCubic, w => _well = w));
            yield return Tween.Run(2.6f, 0.05f, 0.7f, Tween.InCubic, Size);
            _well = 0f;
            HideStriker();
            Slow(0.05f);
            yield return Wait(0.35f);
            Impact(c, 1f, 400);
            Shock(Vector3.zero, 40f, 1.8f, 1f);
            Push(c, 40f, 21f);
            StartCoroutine(Tween.Run(420f, 0f, 2.6f, Tween.OutCubic, w => _glow.w = w));
            cam.Frame(33f, 8f, 9f);
            StartCoroutine(Tween.Run(0f, Gravity, 3f, Tween.InQuad, g => _gravity = g));
            yield return Tween.Run(0.05f, 1f, 2f, Tween.InQuad, Slow);
            yield return Wait(1f);
        }

        IEnumerator Heartbeat()
        {
            _glowColor = new Color(1f, 0.12f, 0.16f);
            _glow = _act.centre;
            for (int beat = 0; beat < 7; beat++)
            {
                float k = beat / 6f, size = Mathf.Lerp(0.09f, 0.26f, k);
                sound.Boom(0.35f + 0.5f * k, 1.5f);
                cam.Shake(0.12f + 0.3f * k * k);
                yield return Tween.Run(0f, 1f, Mathf.Lerp(0.95f, 0.36f, k), Tween.Linear, t =>
                {
                    // lub, then a smaller dub
                    float p = Mathf.Exp(-9f * t) * Mathf.Sin(Mathf.Min(t * 9f, Mathf.PI)) * 2.4f;
                    if (t > 0.3f) p += Mathf.Exp(-9f * (t - 0.3f)) * Mathf.Sin(Mathf.Min((t - 0.3f) * 9f, Mathf.PI)) * 1.3f;
                    _pulse = 1f + size * p;
                    _glow.w = 90f * k * p;
                });
            }
            yield return Tween.Run(1f, 0.72f, 0.45f, Tween.InOutCubic, p => _pulse = p);
            _gravity = 0f;
            ReleaseAll();
            Impact(_act.centre, 1f, 400);
            Shock(Vector3.zero, 36f, 1.8f, 1f);
            Push(_act.centre - Vector3.up * 1.5f, 30f, 19f);
            StartCoroutine(Tween.Run(320f, 0f, 2.6f, Tween.OutCubic, w => _glow.w = w));
            cam.Frame(32f, 7f, 9f);
            StartCoroutine(Tween.Run(-1f, Gravity * 0.6f, 3.4f, Tween.InQuad, g => _gravity = g));
            yield return Tween.Run(0.07f, 1f, 2.4f, Tween.InQuad, Slow);
            _pulse = 1f;
            yield return Wait(2.4f);
        }

        // ------------------------------------------------------------------ verbs the acts are made of

        void ReleaseAll()
        {
            Built = _healing = false;
            for (int i = 0; i < N; i++)
            {
                _start[i] = float.PositiveInfinity;
                if (_state[i] != State.Free) Release(i);
            }
        }

        // Hands a block to PhysX with the speed its tween was giving it.
        void Release(int i)
        {
            Vector3 size = _tf[i].localScale;
            _state[i] = State.Free;
            _rb[i].isKinematic = false;
            _rb[i].mass = Mathf.Max(0.05f, size.x * size.y * size.z * 3f);
            _rb[i].linearVelocity = (_pos[i] - _prevPos[i]) / Step;
        }

        /// <summary>Radial kick that fades with distance. Unlike AddExplosionForce it ignores mass.</summary>
        void Push(Vector3 from, float radius, float speed)
        {
            for (int i = 0; i < N; i++)
            {
                if (_rb[i].isKinematic) continue;
                Vector3 d = _rb[i].position - from;
                float k = 1f - d.magnitude / radius;
                if (k <= 0f) continue;
                _rb[i].AddForce(d.normalized * (speed * k * UnityEngine.Random.Range(0.6f, 1.2f)), ForceMode.VelocityChange);
                _rb[i].AddTorque(UnityEngine.Random.insideUnitSphere * (speed * k), ForceMode.VelocityChange);
            }
        }

        /// <summary>Knocks blocks loose around a point. In a finished shape they fly back and heal it.</summary>
        public void Blast(Vector3 point)
        {
            int n = Physics.OverlapSphereNonAlloc(point, 2.6f, _hits);
            for (int h = 0; h < n; h++)
            {
                if (!_index.TryGetValue(_hits[h], out int i)) continue;
                if (_state[i] == State.Held)
                {
                    Release(i);
                    if (_healing) Fly(i, 1.3f + UnityEngine.Random.value * 0.8f, 0.9f);
                }
                if (_state[i] == State.Free)
                    _rb[i].AddForce(((_rb[i].position - point).normalized + Vector3.up * 0.4f - cam.transform.forward * 0.6f) * UnityEngine.Random.Range(6f, 14f), ForceMode.VelocityChange);
            }
            Impact(point, 0.3f, 50);
            StartCoroutine(Tween.Run(25f, 0f, 0.6f, Tween.OutCubic, w => _glow.w = w));
        }

        void Impact(Vector3 at, float power, int sparkCount)
        {
            _glow = new Vector4(at.x, at.y, at.z, _glow.w);
            cam.Shake(power);
            sound.Boom(power, 1f);
            sparks.Emit(new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true }, sparkCount);
        }

        void Shock(Vector3 at, float radius, float seconds, float strength) =>
            StartCoroutine(Tween.Run(0f, 1f, seconds, Tween.OutCubic, t => _shock = new Vector4(at.x, at.z, radius * t, strength * (1f - t))));

        void Slow(float scale) => _slow = scale;
        void Size(float d) => _striker.transform.localScale = Vector3.one * Mathf.Max(0.01f, d);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void Trail(bool on) { var e = sparks.emission; e.enabled = on; }

        void ShowStriker(Vector3 at, float diameter, float heat, float mass)
        {
            _striker.gameObject.SetActive(true);
            _striker.isKinematic = true;
            _striker.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            _striker.mass = mass;
            _striker.transform.position = _striker.position = _strikerPos = _strikerPrev = at;
            Size(diameter);
            _strikerHeat = heat;
        }

        void HideStriker()
        {
            Trail(false);
            if (_striker.TryGetComponent(out ConfigurableJoint joint)) Destroy(joint);
            _striker.isKinematic = true;
            _striker.gameObject.SetActive(false);
            _anchor = null;
        }

        // ------------------------------------------------------------------ simulation

        (Vector3 pos, Quaternion rot) Target(int i)
        {
            ref Slot s = ref _act.slots[i];
            Quaternion q = _act.tilt * Quaternion.AngleAxis(_angle * s.spin, Vector3.up);
            return (_act.centre + q * (s.pos * _pulse), q * s.rot);
        }

        void FixedUpdate()
        {
            Physics.gravity = new Vector3(0f, _gravity, 0f);
            _angle += _act.spin * Step;
            float now = Time.fixedTime, cool = Mathf.Exp(-Step * 3.2f);
            int tweened = 0;

            for (int i = 0; i < N; i++)
            {
                _prevPos[i] = _pos[i];
                _prevRot[i] = _rot[i];
                _tf[i].GetPositionAndRotation(out _pos[i], out _rot[i]);
                float speed = (_pos[i] - _prevPos[i]).magnitude / Step;
                _heat[i] = Mathf.Max(_heat[i] * cool, Mathf.InverseLerp(5f, 34f, speed));

                if (now >= _start[i])
                {
                    _start[i] = float.PositiveInfinity;
                    _state[i] = State.Flying;
                    _rb[i].isKinematic = true;
                    _fromPos[i] = _pos[i];
                    _fromRot[i] = _rot[i];
                    _fromSize[i] = _tf[i].localScale;
                    _fromColor[i] = _color[i];
                    _began[i] = now;
                }
                if (_state[i] == State.Free)
                {
                    if (_well > 0f) Attract(i);
                    continue;
                }

                tweened++;
                var (pos, rot) = Target(i);
                if (_state[i] == State.Flying)
                {
                    float t = (now - _began[i]) / _duration[i];
                    if (t >= 1f)
                    {
                        _state[i] = State.Held;
                        _tf[i].localScale = _act.slots[i].size;
                        _color[i] = Palette(_act.slots[i].tint);
                        _heat[i] = Mathf.Max(_heat[i], 0.55f);
                        sound.Tick(_act.slots[i].order);
                    }
                    else
                    {
                        float e = _act.ease(t), smooth = Mathf.SmoothStep(0f, 1f, t);
                        pos = Swirl(_fromPos[i], pos, e, Built ? 0 : _act.turns);
                        rot = Quaternion.Slerp(_fromRot[i], rot, smooth);
                        _tf[i].localScale = Vector3.Lerp(_fromSize[i], _act.slots[i].size, smooth);
                        _color[i] = Color.Lerp(_fromColor[i], Palette(_act.slots[i].tint), smooth);
                    }
                }
                _rb[i].Move(pos, rot);
            }
            Tweened = tweened;

            _strikerPrev = _strikerPos;
            _strikerPos = _striker.position;
        }

        // Interpolates in cylinder coordinates about the vertical axis, so blocks spiral in like a tornado.
        static Vector3 Swirl(Vector3 a, Vector3 b, float e, int turns)
        {
            float ra = new Vector2(a.x, a.z).magnitude, rb = new Vector2(b.x, b.z).magnitude;
            float ta = Mathf.Atan2(a.z, a.x), tb = Mathf.Atan2(b.z, b.x);
            float back = Mathf.DeltaAngle(ta * Mathf.Rad2Deg, tb * Mathf.Rad2Deg) * Mathf.Deg2Rad + turns * Mathf.PI * 2f;
            float angle = tb - back * (1f - e), r = Mathf.LerpUnclamped(ra, rb, e);
            float lift = 4f * e * (1f - e) * 2.5f;
            return new Vector3(Mathf.Cos(angle) * r, Mathf.Max(0.2f, Mathf.LerpUnclamped(a.y, b.y, e) + lift), Mathf.Sin(angle) * r);
        }

        Color Palette(float t) => t < 0.5f ? Color.Lerp(_act.a, _act.b, t * 2f) : Color.Lerp(_act.b, _act.c, t * 2f - 1f);

        // Pulls toward the centre, flattens into a disc and swirls.
        void Attract(int i)
        {
            Vector3 d = _act.centre - _pos[i], v = _rb[i].linearVelocity;
            float r = d.magnitude;
            Vector3 orbit = Vector3.Cross(Vector3.up, d).normalized * Mathf.Sqrt(110f * _well / Mathf.Max(r, 1.5f)) * 1.6f;
            Vector3 want = orbit + d.normalized * (3.5f * _well * _well) + Vector3.up * (d.y * 1.6f);
            _rb[i].AddForce((want - v) * (3.2f * _well), ForceMode.Acceleration);
        }

        // ------------------------------------------------------------------ input and drawing

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) _skip = true;
                for (int d = 0; d < _acts.Length; d++)
                    if (kb[Key.Digit1 + d].wasPressedThisFrame) Play(d);
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Click(mouse.position.ReadValue());
#else
            if (Input.GetKeyDown(KeyCode.Space)) _skip = true;
            for (int d = 0; d < _acts.Length; d++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + d)) Play(d);
            if (Input.GetMouseButtonDown(0)) Click(Input.mousePosition);
#endif
        }

        void Click(Vector2 screen)
        {
            if (Physics.Raycast(cam.Camera.ScreenPointToRay(screen), out var hit, 200f)) Blast(hit.point);
        }

        void LateUpdate()
        {
            float k = Mathf.Clamp01((Time.time - Time.fixedTime) / Step);
            for (int i = 0; i < N; i++)
            {
                Vector3 p = Vector3.Lerp(_prevPos[i], _pos[i], k), half = _tf[i].localScale * 0.5f;
                Quaternion q = Quaternion.Slerp(_prevRot[i], _rot[i], k);
                _blocks[i] = Pack(p, q, half, Mathf.Min(0.05f, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.8f), _color[i], _heat[i]);
            }
            _blockBuffer.SetData(_blocks);

            int props = 0;
            Vector3 ball = Vector3.Lerp(_strikerPrev, _strikerPos, k);
            if (_striker.gameObject.activeSelf)
            {
                float r = _striker.transform.localScale.x * 0.5f;
                _props[props++] = Pack(ball, Quaternion.identity, Vector3.one * r, r, new Color(0.05f, 0.05f, 0.06f), _strikerHeat);
                if (_strikerHeat > 0f && _glow.w > 0f && sparks.emission.enabled) _glow = new Vector4(ball.x, ball.y, ball.z, _glow.w);
                sparks.transform.position = ball;
            }
            if (_anchor is Vector3 top)
            {
                Vector3 d = ball - top;
                float length = d.magnitude;
                int links = Mathf.Min(MaxLinks, Mathf.CeilToInt(length / 0.62f));
                Quaternion along = Quaternion.FromToRotation(Vector3.up, d / length);
                for (int i = 0; i < links; i++)
                    _props[props++] = Pack(top + d * ((i + 0.5f) / links), along * Quaternion.Euler(0f, i % 2 * 90f, 0f),
                        new Vector3(0.17f, 0.4f, 0.07f), 0.07f, new Color(0.1f, 0.1f, 0.11f), 0f);
            }
            _propBuffer.SetData(_props);

            Shader.SetGlobalVector("_EntropyGlow", _glow);
            Shader.SetGlobalColor("_EntropyGlowColor", _glowColor);
            Shader.SetGlobalVector("_EntropyShock", _shock);
            Draw(blockMesh, _blockProps, N);
            if (props > 0) Draw(propMesh, _propProps, props);

            // Last, so that everything in a frame agrees on the scale its delta time was made with.
            Time.timeScale = _slow;
            Drawn?.Invoke();
        }

        static Instance Pack(Vector3 p, Quaternion q, Vector3 half, float bevel, Color c, float heat) => new Instance
        {
            posHeat = new Vector4(p.x, p.y, p.z, heat), rot = new Vector4(q.x, q.y, q.z, q.w),
            halfBevel = new Vector4(half.x, half.y, half.z, bevel), color = c.linear
        };

        void Draw(Mesh mesh, MaterialPropertyBlock props, int count)
        {
            var rp = new RenderParams(blockMaterial)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 400f), matProps = props,
                shadowCastingMode = ShadowCastingMode.On, receiveShadows = true
            };
            Graphics.RenderMeshPrimitives(rp, mesh, 0, count);
            rp.material = mirrorMaterial;
            rp.shadowCastingMode = ShadowCastingMode.Off;
            Graphics.RenderMeshPrimitives(rp, mesh, 0, count);
        }
    }
}
