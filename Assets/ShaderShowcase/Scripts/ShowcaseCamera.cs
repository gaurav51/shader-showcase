using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ShaderShowcase
{
    /// <summary>
    /// Orbit camera for the shader showcase.
    /// Overview: slowly auto-orbits the stage. 1-9 / Tab / arrows: fly to an exhibit.
    /// Space or 0: back to overview. Left/right drag: orbit. Scroll: zoom.
    /// </summary>
    public class ShowcaseCamera : MonoBehaviour
    {
        public Vector3 overviewPivot = new Vector3(0f, 2.2f, 0f);
        public float overviewDistance = 19f;
        public float overviewPitch = 18f;
        public float autoOrbitSpeed = 6f;
        public float smoothTime = 0.6f;
        public float idleSecondsBeforeAutoTour = 12f;
        public float autoTourSecondsPerExhibit = 7f;

        public ShowcaseExhibit[] Exhibits { get; private set; }
        public int FocusIndex { get; private set; } = -1;
        public bool AutoTour { get; private set; }

        Vector3 _pivot, _pivotTarget, _pivotVel;
        float _yaw, _yawTarget, _yawVel;
        float _pitch, _pitchTarget, _pitchVel;
        float _dist, _distTarget, _distVel;
        float _lastInputTime;
        float _tourTimer;

        void Start()
        {
            Exhibits = FindObjectsByType<ShowcaseExhibit>(FindObjectsSortMode.None).OrderBy(e => e.order).ToArray();
            _yaw = _yawTarget = 200f;
            _pitch = _pitchTarget = overviewPitch;
            _dist = _distTarget = overviewDistance;
            _pivot = _pivotTarget = overviewPivot;
            _lastInputTime = Time.time;
        }

        public void Focus(int index)
        {
            if (Exhibits == null || Exhibits.Length == 0) return;
            if (index < 0)
            {
                FocusIndex = -1;
                _pivotTarget = overviewPivot;
                _distTarget = overviewDistance;
                _pitchTarget = overviewPitch;
                return;
            }

            FocusIndex = (index % Exhibits.Length + Exhibits.Length) % Exhibits.Length;
            var ex = Exhibits[FocusIndex];
            _pivotTarget = ex.FocusPoint;
            _distTarget = ex.focusDistance;
            _pitchTarget = ex.focusPitch;

            // Stand on the outward side of the exhibit (or the current side for the centre piece).
            Vector3 outward = ex.transform.position;
            outward.y = 0f;
            float yaw = outward.sqrMagnitude > 0.01f
                ? Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg
                : _yawTarget;
            _yawTarget = _yaw + Mathf.DeltaAngle(_yaw, yaw);
        }

        void Update()
        {
            HandleInput();

            if (AutoTour)
            {
                _tourTimer += Time.deltaTime;
                if (_tourTimer >= autoTourSecondsPerExhibit)
                {
                    _tourTimer = 0f;
                    Focus(FocusIndex + 1);
                }
            }
            else if (Time.time - _lastInputTime > idleSecondsBeforeAutoTour)
            {
                // Idle for a while -> start the guided tour.
                AutoTour = true;
                _tourTimer = 0f;
                Focus(FocusIndex + 1);
            }

            if (FocusIndex < 0)
                _yawTarget += autoOrbitSpeed * Time.deltaTime;

            _pivot = Vector3.SmoothDamp(_pivot, _pivotTarget, ref _pivotVel, smoothTime);
            _yaw = Mathf.SmoothDamp(_yaw, _yawTarget, ref _yawVel, smoothTime * 0.8f);
            _pitch = Mathf.SmoothDamp(_pitch, _pitchTarget, ref _pitchVel, smoothTime * 0.8f);
            _dist = Mathf.SmoothDamp(_dist, _distTarget, ref _distVel, smoothTime);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = _pivot + rot * new Vector3(0f, 0f, -_dist);
            transform.rotation = rot;
        }

        void HandleInput()
        {
            int count = Exhibits?.Length ?? 0;
            int digit = ReadDigit();
            bool any = false;

            if (digit == 0) { Focus(-1); AutoTour = false; any = true; }
            else if (digit > 0 && digit <= count) { Focus(digit - 1); AutoTour = false; any = true; }

            if (PressedNext()) { Focus(FocusIndex + 1); AutoTour = false; any = true; }
            if (PressedPrev()) { Focus(FocusIndex < 0 ? count - 1 : FocusIndex - 1); AutoTour = false; any = true; }
            if (PressedTour()) { AutoTour = !AutoTour; _tourTimer = 0f; if (AutoTour) Focus(FocusIndex + 1); any = true; }

            Vector2 drag = ShowcaseFurDynamics.IsGrabbing ? Vector2.zero : ReadDrag();
            if (drag.sqrMagnitude > 0f)
            {
                _yawTarget += drag.x * 0.2f;
                _pitchTarget = Mathf.Clamp(_pitchTarget - drag.y * 0.2f, -5f, 75f);
                AutoTour = false;
                any = true;
            }

            float scroll = ReadScroll();
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _distTarget = Mathf.Clamp(_distTarget * (1f - scroll * 0.1f), 2f, 40f);
                any = true;
            }

            if (any) _lastInputTime = Time.time;
        }

#if ENABLE_INPUT_SYSTEM
        static readonly Key[] DigitKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

        int ReadDigit()
        {
            var kb = Keyboard.current;
            if (kb == null) return -1;
            if (kb.spaceKey.wasPressedThisFrame) return 0;
            for (int i = 0; i < DigitKeys.Length; i++)
                if (kb[DigitKeys[i]].wasPressedThisFrame) return i;
            return -1;
        }

        bool PressedNext() => Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame);
        bool PressedPrev() => Keyboard.current != null && Keyboard.current.leftArrowKey.wasPressedThisFrame;
        bool PressedTour() => Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;

        Vector2 ReadDrag()
        {
            var m = Mouse.current;
            if (m == null) return Vector2.zero;
            return (m.leftButton.isPressed || m.rightButton.isPressed) ? m.delta.ReadValue() : Vector2.zero;
        }

        float ReadScroll()
        {
            var m = Mouse.current;
            return m == null ? 0f : Mathf.Clamp(m.scroll.ReadValue().y / 120f, -3f, 3f);
        }
#else
        int ReadDigit()
        {
            if (Input.GetKeyDown(KeyCode.Space)) return 0;
            for (int i = 0; i <= 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + i)) return i;
            return -1;
        }

        bool PressedNext() => Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow);
        bool PressedPrev() => Input.GetKeyDown(KeyCode.LeftArrow);
        bool PressedTour() => Input.GetKeyDown(KeyCode.T);

        Vector2 ReadDrag()
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)) return Vector2.zero;
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
        }

        float ReadScroll() => Input.mouseScrollDelta.y;
#endif
    }
}
