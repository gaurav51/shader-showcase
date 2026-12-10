using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AfterlifeShowcase
{
    [System.Serializable]
    public class AfterlifeRealm
    {
        public string title;
        public string subtitle;
        [TextArea(2, 6)] public string notes;
        public Renderer renderer;
        [ColorUsage(false, true)] public Color soulColor = Color.white;
        [ColorUsage(false, true)] public Color flashColor = new Color(2.5f, 2.3f, 2.1f);
    }

    /// <summary>
    /// Drives the Afterlife scene. The camera never moves: each realm is a fractal drawn on a huge
    /// sphere around it, so this only turns the head, cross-fades realms through a flash of light
    /// and feeds the shaders their shared clock (_AfterlifeParams).
    /// Drag: look around. Click / Space: soul pulse. Scroll or Up/Down: trip intensity.
    /// 1-9 and 0 (tenth), Tab, Left/Right: change realm. J: auto journey. R: recentre. H: hide UI.
    /// </summary>
    public class AfterlifeRig : MonoBehaviour
    {
        public AfterlifeRealm[] realms;
        public Renderer veil;
        public ParticleSystem souls;
        public Volume volume;

        [Header("Journey")]
        public bool autoJourney = true;
        public float secondsPerRealm = 30f;
        public float transitionSeconds = 3.2f;
        public int startRealm;

        [Header("Feel")]
        [Range(0f, 1f)] public float trip = 0.35f;
        public float lookSensitivity = 0.18f;
        public float lookSmoothing = 0.12f;
        public float driftDegrees = 4f;

        public int Current { get; private set; }
        public int Next { get; private set; } = -1;
        public float Transition { get; private set; }
        public float RealmAge { get; private set; }
        public float Trip => trip;
        public float PulseEnvelope => Mathf.Exp(-_pulseAge * 1.6f);
        public bool AutoJourney => autoJourney;

        static readonly int ParamsId = Shader.PropertyToID("_AfterlifeParams");
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        static readonly int AgeId = Shader.PropertyToID("_RealmAge");

        Material[] _realmMats;
        Material _veilMat;
        float _dreamTime, _pulseAge = 1000f;
        float _yaw, _pitch, _yawTarget, _pitchTarget, _yawVel, _pitchVel;
        Vector2 _pressPos, _lastPointer;
        bool _pressed, _dragged, _arrivedByTransition;

        Bloom _bloom;
        ChromaticAberration _chroma;
        LensDistortion _lens;
        ColorAdjustments _color;
        float _bloomBase, _chromaBase, _hueBase;

        void Start()
        {
            _realmMats = new Material[realms.Length];
            for (int i = 0; i < realms.Length; i++)
            {
                if (realms[i].renderer == null) continue;
                _realmMats[i] = realms[i].renderer.material; // instance, so the asset is untouched
                realms[i].renderer.enabled = false;
            }
            if (veil != null) _veilMat = veil.material;

            if (volume != null)
            {
                var profile = volume.profile; // instance copy for runtime tweaks
                profile.TryGet(out _bloom);
                profile.TryGet(out _chroma);
                profile.TryGet(out _lens);
                profile.TryGet(out _color);
                if (_bloom != null) _bloomBase = _bloom.intensity.value;
                if (_chroma != null) _chromaBase = _chroma.intensity.value;
                if (_color != null) _hueBase = _color.hueShift.value;
            }

            Current = Mathf.Clamp(startRealm, 0, realms.Length - 1);
            Show(Current, 1f, 1000);
            TintSouls(realms[Current].soulColor, true);
        }

        public void GoTo(int index)
        {
            if (realms.Length == 0) return;
            index = (index % realms.Length + realms.Length) % realms.Length;
            if (index == Current && Next < 0) return;
            if (Next >= 0) FinishTransition();
            if (index == Current) return;
            Next = index;
            Transition = 0f;
            Show(Next, 0f, 1001);
            if (_veilMat != null) _veilMat.SetColor(FlashColorId, realms[Next].flashColor);
        }

        public void Pulse() => _pulseAge = 0f;

        void Show(int i, float fade, int queue)
        {
            if (_realmMats[i] == null) return;
            realms[i].renderer.enabled = true;
            _realmMats[i].renderQueue = queue;
            _realmMats[i].SetFloat(FadeId, fade);
        }

        void FinishTransition()
        {
            if (Next < 0) return;
            if (realms[Current].renderer != null) realms[Current].renderer.enabled = false;
            Current = Next;
            Next = -1;
            _arrivedByTransition = true;
            Transition = 0f;
            RealmAge = 0f;
            Show(Current, 1f, 1000);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            HandleInput();

            _dreamTime += dt * Mathf.Lerp(0.55f, 1.7f, trip);
            _pulseAge += dt;
            float pulse = PulseEnvelope;
            Shader.SetGlobalVector(ParamsId, new Vector4(_dreamTime, trip, _pulseAge, pulse));

            // Journey and cross-fade.
            RealmAge += dt;
            if (Next < 0 && autoJourney && RealmAge > secondsPerRealm) GoTo(Current + 1);
            float flash = 0f;
            if (Next >= 0)
            {
                Transition += dt / Mathf.Max(0.1f, transitionSeconds);
                float x = Mathf.Clamp01(Transition);
                flash = Mathf.Sin(x * Mathf.PI);
                flash *= flash;
                _realmMats[Next].SetFloat(FadeId, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, x)));
                TintSouls(Color.Lerp(realms[Current].soulColor, realms[Next].soulColor, x), false);
                if (Transition >= 1f) FinishTransition();
            }
            if (_veilMat != null) _veilMat.SetFloat(FlashId, flash);

            // Per-realm clock for realms that tell a story from the moment you arrive. It starts when
            // the cross-fade begins and runs on without a jump when that realm becomes current.
            if (Next >= 0 && _realmMats[Next] != null) _realmMats[Next].SetFloat(AgeId, Transition * transitionSeconds);
            if (_realmMats[Current] != null) _realmMats[Current].SetFloat(AgeId, RealmAge + (_arrivedByTransition ? transitionSeconds : 0f));

            // Head: smoothed look plus a slow dreamy drift and roll.
            _yaw = Mathf.SmoothDampAngle(_yaw, _yawTarget, ref _yawVel, lookSmoothing);
            _pitch = Mathf.SmoothDamp(_pitch, _pitchTarget, ref _pitchVel, lookSmoothing);
            float tt = Time.time;
            float drift = driftDegrees * (0.6f + trip);
            transform.rotation = Quaternion.Euler(
                _pitch + Mathf.Sin(tt * 0.05f) * drift * 0.6f,
                _yaw + Mathf.Sin(tt * 0.07f) * drift,
                Mathf.Sin(tt * 0.09f) * drift * 0.8f);

            // Post FX react to flashes, pulses and the trip.
            if (_bloom != null) _bloom.intensity.value = _bloomBase + flash * 2.5f + pulse * 1.2f;
            if (_chroma != null) _chroma.intensity.value = Mathf.Clamp01(_chromaBase + trip * 0.35f + pulse * 0.6f + flash * 0.4f);
            if (_lens != null) _lens.intensity.value = -0.08f * trip - pulse * 0.35f - flash * 0.25f;
            if (_color != null) _color.hueShift.value = Mathf.Repeat(_hueBase + 180f + Mathf.Sin(_dreamTime * 0.05f) * 30f * trip, 360f) - 180f;
        }

        void TintSouls(Color c, bool immediate)
        {
            if (souls == null) return;
            var main = souls.main;
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.5f));
            if (immediate) souls.Clear();
            if (immediate) souls.Simulate(10f, true, true);
            if (immediate) souls.Play();
        }

        // ------------------------------------------------------------------ input

        void HandleInput()
        {
            Vector2 pointer = PointerPosition();
            bool down = PointerHeld();

            if (down && !_pressed)
            {
                _pressed = true;
                _dragged = false;
                _pressPos = pointer;
                _lastPointer = pointer;
            }
            else if (down && _pressed)
            {
                Vector2 delta = pointer - _lastPointer;
                _lastPointer = pointer;
                if ((pointer - _pressPos).sqrMagnitude > 36f) _dragged = true;
                if (_dragged)
                {
                    _yawTarget -= delta.x * lookSensitivity;
                    _pitchTarget = Mathf.Clamp(_pitchTarget + delta.y * lookSensitivity, -80f, 80f);
                }
            }
            else if (!down && _pressed)
            {
                _pressed = false;
                if (!_dragged) Pulse();
            }

            float scroll = ScrollDelta();
            if (Mathf.Abs(scroll) > 0.01f) trip = Mathf.Clamp01(trip + Mathf.Clamp(scroll, -1f, 1f) * 0.05f);

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 0; i < Mathf.Min(9, realms.Length); i++)
            {
                var key = kb[Key.Digit1 + i];
                if (key != null && key.wasPressedThisFrame) GoTo(i);
            }
            if (realms.Length >= 10 && kb.digit0Key.wasPressedThisFrame) GoTo(9);
            if (kb.tabKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) GoTo((Next >= 0 ? Next : Current) + 1);
            if (kb.leftArrowKey.wasPressedThisFrame) GoTo((Next >= 0 ? Next : Current) - 1);
            if (kb.spaceKey.wasPressedThisFrame) Pulse();
            if (kb.jKey.wasPressedThisFrame) { autoJourney = !autoJourney; RealmAge = 0f; }
            if (kb.rKey.wasPressedThisFrame) { _yawTarget = 0f; _pitchTarget = 0f; }
            if (kb.upArrowKey.isPressed) trip = Mathf.Clamp01(trip + Time.deltaTime * 0.3f);
            if (kb.downArrowKey.isPressed) trip = Mathf.Clamp01(trip - Time.deltaTime * 0.3f);
#else
            for (int i = 0; i < Mathf.Min(9, realms.Length); i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) GoTo(i);
            if (realms.Length >= 10 && Input.GetKeyDown(KeyCode.Alpha0)) GoTo(9);
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow)) GoTo((Next >= 0 ? Next : Current) + 1);
            if (Input.GetKeyDown(KeyCode.LeftArrow)) GoTo((Next >= 0 ? Next : Current) - 1);
            if (Input.GetKeyDown(KeyCode.Space)) Pulse();
            if (Input.GetKeyDown(KeyCode.J)) { autoJourney = !autoJourney; RealmAge = 0f; }
            if (Input.GetKeyDown(KeyCode.R)) { _yawTarget = 0f; _pitchTarget = 0f; }
            if (Input.GetKey(KeyCode.UpArrow)) trip = Mathf.Clamp01(trip + Time.deltaTime * 0.3f);
            if (Input.GetKey(KeyCode.DownArrow)) trip = Mathf.Clamp01(trip - Time.deltaTime * 0.3f);
#endif
        }

        static Vector2 PointerPosition()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        static bool PointerHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed);
#else
            return Input.GetMouseButton(0) || Input.GetMouseButton(1);
#endif
        }

        static float ScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            // Input System reports ~120 per notch on most platforms.
            return Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
#else
            return Input.mouseScrollDelta.y;
#endif
        }
    }
}
