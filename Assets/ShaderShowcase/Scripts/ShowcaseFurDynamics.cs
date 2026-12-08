using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace ShaderShowcase
{
    /// <summary>
    /// Makes shell fur react to movement. A virtual strand tip hangs off the object on a
    /// damped spring: when the object accelerates the tip lags behind, when it stops the
    /// tip overshoots and wobbles back, and fast motion trails the fur through the air.
    /// Rotation drags each strand against its spin. The result goes to the Fur shader as
    /// _FurInertia / _FurSpin; gravity itself is applied in world space by the shader.
    ///
    /// Works when the object is moved by anything: a script, an animation, the Transform
    /// handles in the Scene view (also outside Play mode), or the built-in mouse grab:
    /// in Play mode, left-drag the object to throw it around and let go to see it spring home.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-50)] // grab before the camera reads the mouse
    public class ShowcaseFurDynamics : MonoBehaviour
    {
        static readonly int InertiaId = Shader.PropertyToID("_FurInertia");
        static readonly int SpinId = Shader.PropertyToID("_FurSpin");

        /// <summary>True while any fur object is held with the mouse (the camera stops orbiting).</summary>
        public static bool IsGrabbing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsGrabbing = false;

        [Header("Fur response")]
        [Tooltip("How quickly the strands spring back (higher = stiffer, faster wobble).")]
        public float springiness = 55f;
        [Tooltip("0 = wobbles forever, 1 = no overshoot.")]
        [Range(0f, 1f)] public float damping = 0.35f;
        [Tooltip("How far acceleration throws the fur (bend per m/s²).")]
        public float inertia = 0.11f;
        [Tooltip("How far the fur trails behind steady motion (bend per m/s).")]
        public float airDrag = 0.3f;
        [Tooltip("How much spinning drags the strands (bend per rad/s per metre).")]
        public float spinDrag = 0.9f;
        public float maxBend = 2.4f;

        [Header("Idle hopping (Play mode)")]
        public bool hop = true;
        public float hopHeight = 0.6f;
        public float hopSideways = 0.45f;
        public float hopInterval = 2.4f;
        public float hopDuration = 0.5f;
        public float turnDegrees = 35f;
        [Range(0f, 0.4f)] public float squash = 0.14f;

        [Header("Mouse grab (Play mode)")]
        public bool grabbable = true;
        public float grabFollow = 18f;
        public float maxGrabDistance = 3.5f;
        public float returnSpring = 30f;
        [Range(0f, 1f)] public float returnDamping = 0.3f;

        Renderer _renderer;
        MaterialPropertyBlock _mpb;

        // Strand-tip spring, stored as offset from rest (world space) and its velocity.
        Vector3 _offset, _offsetVel;
        Vector3 _spin, _spinVel;
        Vector3 _lastPos, _velocity;
        Quaternion _lastRot;
        bool _hasLast;

        // Idle / grab motion.
        Vector3 _homePos, _homeScale;
        Quaternion _homeRot;
        Vector3 _bodyVel;
        float _hopClock;
        int _hopIndex;
        bool _grabbed, _returning;
        Plane _grabPlane;
        Vector3 _grabOffset;
        Camera _grabCam;

#if UNITY_EDITOR
        double _lastEditorTime;
#endif

        /// <summary>The bend currently sent to the shader (world space).</summary>
        public Vector3 CurrentBend => _offset;

        void OnEnable()
        {
            _renderer = GetComponent<Renderer>();
            _mpb ??= new MaterialPropertyBlock();
            _hasLast = false;
            _homePos = transform.localPosition;
            _homeRot = transform.localRotation;
            _homeScale = transform.localScale;
            _hopClock = hopInterval * 0.5f;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                _lastEditorTime = EditorApplication.timeSinceStartup;
                EditorApplication.update += EditorTick;
            }
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= EditorTick;
#endif
            if (_grabbed) { _grabbed = false; IsGrabbing = false; }
            if (_renderer != null) _renderer.SetPropertyBlock(null);
        }

        void Start()
        {
            if (Application.isPlaying && grabbable && GetComponent<Collider>() == null)
            {
                // Generous sphere so the fluffy outline is easy to catch.
                var c = gameObject.AddComponent<SphereCollider>();
                c.radius = 0.62f;
            }
        }

        void Update()
        {
            if (!Application.isPlaying) return; // edit mode ticks from EditorApplication.update
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            HandleGrab(dt);
            if (!_grabbed && !_returning && hop) Hop(dt);
            Step(dt);
        }

#if UNITY_EDITOR
        // Outside Play mode Update only runs on scene changes, so tick from the editor loop
        // and keep the Scene view repainting until the fur has settled.
        void EditorTick()
        {
            if (this == null) { EditorApplication.update -= EditorTick; return; }
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Min((float)(now - _lastEditorTime), 0.05f);
            _lastEditorTime = now;
            if (dt <= 0f) return;
            bool wasMoving = !IsSettled;
            Step(dt);
            if (wasMoving || !IsSettled) SceneView.RepaintAll();
        }
#endif

        bool IsSettled => _offset.sqrMagnitude < 1e-6f && _offsetVel.sqrMagnitude < 1e-5f
                          && _spin.sqrMagnitude < 1e-6f && _spinVel.sqrMagnitude < 1e-5f;

        /// <summary>Advances the fur spring by dt using how the transform moved since the last step.</summary>
        public void Step(float dt)
        {
            Vector3 pos = transform.position;
            Quaternion rot = transform.rotation;
            if (!_hasLast) { _lastPos = pos; _lastRot = rot; _hasLast = true; }

            // A big jump in one step (teleport, inspector edit) resets instead of flinging the fur.
            if ((pos - _lastPos).sqrMagnitude > 4f) { _lastPos = pos; _velocity = Vector3.zero; }

            Vector3 newVel = (pos - _lastPos) / dt;
            Vector3 accel = (newVel - _velocity) / dt;
            _velocity = newVel;

            // Angular velocity from this step's rotation change.
            (rot * Quaternion.Inverse(_lastRot)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            Vector3 omega = float.IsFinite(axis.x) ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
            omega = Vector3.ClampMagnitude(omega, 20f);
            _lastPos = pos;
            _lastRot = rot;

            // Where the tip wants to be: pushed back against acceleration and velocity.
            Vector3 target = -accel * inertia - _velocity * airDrag;
            Vector3 spinTarget = omega * spinDrag;

            // Damped spring toward the target, in small sub-steps for stability.
            float k = springiness;
            float c = 2f * Mathf.Sqrt(k) * damping;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                _offsetVel += (k * (target - _offset) - c * _offsetVel) * h;
                _offset += _offsetVel * h;
                _spinVel += (k * (spinTarget - _spin) - c * _spinVel) * h;
                _spin += _spinVel * h;
            }
            _offset = Vector3.ClampMagnitude(_offset, maxBend);
            _spin = Vector3.ClampMagnitude(_spin, maxBend);
            if (IsSettled) { _offset = _offsetVel = _spin = _spinVel = Vector3.zero; }

            if (_renderer != null)
            {
                _renderer.GetPropertyBlock(_mpb);
                _mpb.SetVector(InertiaId, _offset);
                _mpb.SetVector(SpinId, _spin);
                _renderer.SetPropertyBlock(_mpb);
            }
        }

        // ---------- Idle hopping ----------

        void Hop(float dt)
        {
            _hopClock += dt;
            if (_hopClock >= hopInterval) { _hopClock -= hopInterval; _hopIndex++; }

            // Hop i goes from spot (i-1) to spot i; spots cycle centre, right, centre, left.
            int Spot(int i) => ((i % 4) + 4) % 4;
            float SpotX(int i) => (Spot(i) == 1 ? 1f : Spot(i) == 3 ? -1f : 0f) * hopSideways;
            float SpotYaw(int i) => (Spot(i) == 1 ? -1f : Spot(i) == 3 ? 1f : 0f) * turnDegrees;

            float p = Mathf.Clamp01(_hopClock / hopDuration);
            float e = p * p * (3f - 2f * p);
            float x = Mathf.Lerp(SpotX(_hopIndex - 1), SpotX(_hopIndex), e);
            float y = 4f * hopHeight * p * (1f - p);
            float yaw = Mathf.LerpAngle(SpotYaw(_hopIndex - 1), SpotYaw(_hopIndex), Mathf.Clamp01(_hopClock / (hopDuration * 1.6f)));

            // Stretch in the air, squash on landing, crouch just before the next take-off.
            float s = 0f;
            float landT = _hopClock - hopDuration;
            if (p < 1f) s = -Mathf.Sin(p * Mathf.PI) * 0.5f;
            else if (landT < 0.35f) s = Mathf.Sin(landT / 0.35f * Mathf.PI) * Mathf.Exp(-landT * 4f);
            float untilNext = hopInterval - _hopClock;
            if (untilNext < 0.18f) s = Mathf.Sin(untilNext / 0.18f * Mathf.PI) * 0.6f;
            s *= squash;

            transform.localPosition = _homePos + new Vector3(x, y, 0f);
            transform.localRotation = _homeRot * Quaternion.Euler(0f, yaw, 0f);
            transform.localScale = Vector3.Scale(_homeScale, new Vector3(1f + s * 0.5f, 1f - s, 1f + s * 0.5f));
        }

        // ---------- Mouse grab ----------

        void HandleGrab(float dt)
        {
            if (!grabbable) return;
            bool pressed = MousePressedThisFrame();
            bool held = MouseHeld();
            Vector2 mouse = MousePosition();

            if (pressed && !IsGrabbing)
            {
                var cam = Camera.main;
                if (cam != null && Physics.Raycast(cam.ScreenPointToRay(mouse), out var hit, 500f)
                    && hit.collider != null && hit.collider.gameObject == gameObject)
                {
                    _grabbed = true;
                    IsGrabbing = true;
                    _returning = false;
                    _grabCam = cam;
                    _grabPlane = new Plane(-cam.transform.forward, hit.point);
                    _grabOffset = transform.position - hit.point;
                    transform.localScale = _homeScale;
                }
            }

            if (_grabbed)
            {
                if (!held || _grabCam == null)
                {
                    _grabbed = false;
                    IsGrabbing = false;
                    _returning = true;
                    _bodyVel = _velocity; // keep the throw's momentum
                }
                else
                {
                    var ray = _grabCam.ScreenPointToRay(mouse);
                    if (_grabPlane.Raycast(ray, out float d))
                    {
                        Vector3 want = ray.GetPoint(d) + _grabOffset;
                        Vector3 home = HomeWorld();
                        want = home + Vector3.ClampMagnitude(want - home, maxGrabDistance);
                        transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-grabFollow * dt));
                    }
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, _homeRot, 1f - Mathf.Exp(-4f * dt));
                }
            }
            else if (_returning)
            {
                // Bouncy spring back to the plinth.
                Vector3 home = HomeWorld();
                float k = returnSpring;
                float c = 2f * Mathf.Sqrt(k) * returnDamping;
                _bodyVel += (k * (home - transform.position) - c * _bodyVel) * dt;
                transform.position += _bodyVel * dt;
                transform.localRotation = Quaternion.Slerp(transform.localRotation, _homeRot, 1f - Mathf.Exp(-4f * dt));
                if ((transform.position - home).sqrMagnitude < 1e-4f && _bodyVel.sqrMagnitude < 1e-3f)
                {
                    _returning = false;
                    transform.localPosition = _homePos;
                    _hopClock = 0f;
                    _hopIndex = (_hopIndex & ~3) + 4; // resume hopping from the centre spot
                }
            }
        }

        Vector3 HomeWorld() => transform.parent != null ? transform.parent.TransformPoint(_homePos) : _homePos;

#if ENABLE_INPUT_SYSTEM
        static bool MousePressedThisFrame() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        static bool MouseHeld() => Mouse.current != null && Mouse.current.leftButton.isPressed;
        static Vector2 MousePosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        static bool MousePressedThisFrame() => Input.GetMouseButtonDown(0);
        static bool MouseHeld() => Input.GetMouseButton(0);
        static Vector2 MousePosition() => Input.mousePosition;
#endif
    }
}
