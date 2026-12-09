using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Shader2DShowcase
{
    /// <summary>
    /// Orthographic camera for the 2D shader gallery.
    /// Overview frames the whole wall. Click a panel (or 1-9, Tab, arrows) to fly to it; while
    /// focused, clicks on the panel go to its shader. Space / 0 / Esc: overview. Right or middle
    /// drag: pan. Scroll: zoom at the cursor. T: guided tour (starts by itself when idle).
    /// Also routes the pointer to every panel and publishes it globally as _WorldPointer.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class Shader2DGalleryCamera : MonoBehaviour
    {
        [Tooltip("World-space rectangle the overview must show (centre and size).")]
        public Rect overviewBounds = new Rect(-14f, -8f, 28f, 16f);
        public float overviewMargin = 0.6f;
        [Tooltip("Ortho half-height when focused on a panel, relative to the panel's content height.")]
        public float focusSizeFactor = 0.86f;
        [Tooltip("Shift the panel up on screen when focused to leave room for the HUD card.")]
        public float focusDropFactor = 0.14f;
        public float smoothTime = 0.45f;
        public float idleSecondsBeforeAutoTour = 15f;
        public float autoTourSecondsPerExhibit = 7f;

        public Shader2DPanel[] Panels { get; private set; }
        public int FocusIndex { get; private set; } = -1;
        public bool AutoTour { get; private set; }
        public Shader2DPanel HoveredPanel { get; private set; }
        public Camera Cam { get; private set; }

        static readonly int WorldPointerId = Shader.PropertyToID("_WorldPointer");

        Vector2 _pivot, _pivotTarget, _pivotVel;
        float _size, _sizeTarget, _sizeVel;
        float _lastInputTime, _tourTimer;
        Vector2 _pressScreen;
        bool _pressed;

        void Awake()
        {
            Cam = GetComponent<Camera>();
            Cam.orthographic = true;
        }

        void Start()
        {
            Panels = FindObjectsByType<Shader2DPanel>(FindObjectsSortMode.None).OrderBy(p => p.order).ToArray();
            _pivot = _pivotTarget = overviewBounds.center;
            _size = _sizeTarget = OverviewSize();
            _lastInputTime = Time.time;
            Apply();
        }

        float OverviewSize()
        {
            float aspect = Mathf.Max(0.1f, Cam.aspect);
            float h = overviewBounds.height * 0.5f + overviewMargin;
            float w = (overviewBounds.width * 0.5f + overviewMargin) / aspect;
            return Mathf.Max(h, w);
        }

        public void Focus(int index)
        {
            if (Panels == null || Panels.Length == 0) return;
            if (FocusIndex >= 0 && FocusIndex < Panels.Length) Panels[FocusIndex].Focused = false;
            if (index < 0)
            {
                FocusIndex = -1;
                _pivotTarget = overviewBounds.center;
                _sizeTarget = OverviewSize();
                return;
            }
            FocusIndex = (index % Panels.Length + Panels.Length) % Panels.Length;
            var p = Panels[FocusIndex];
            p.Focused = true;
            float size = p.contentSize.y * focusSizeFactor;
            float aspect = Mathf.Max(0.1f, Cam.aspect);
            size = Mathf.Max(size, p.contentSize.x * 0.75f / aspect);
            _sizeTarget = size;
            _pivotTarget = (Vector2)p.transform.position - new Vector2(0f, size * focusDropFactor * 2f);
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
                AutoTour = true;
                _tourTimer = 0f;
                Focus(FocusIndex + 1);
            }

            if (FocusIndex < 0 && !AutoTour && Time.time - _lastInputTime > 0.5f)
                _sizeTarget = Mathf.Lerp(_sizeTarget, OverviewSize(), Time.deltaTime); // follow window resizes

            _pivot = Vector2.SmoothDamp(_pivot, _pivotTarget, ref _pivotVel, smoothTime);
            _size = Mathf.SmoothDamp(_size, _sizeTarget, ref _sizeVel, smoothTime);
            Apply();
        }

        void Apply()
        {
            transform.position = new Vector3(_pivot.x, _pivot.y, -10f);
            transform.rotation = Quaternion.identity;
            Cam.orthographicSize = _size;
        }

        void HandleInput()
        {
            int count = Panels?.Length ?? 0;
            bool any = false;

            int digit = In.Digit();
            if (digit == 0) { Focus(-1); AutoTour = false; any = true; }
            else if (digit > 0 && digit <= count) { Focus(digit - 1); AutoTour = false; any = true; }
            if (In.Next()) { Focus(FocusIndex + 1); AutoTour = false; any = true; }
            if (In.Prev()) { Focus(FocusIndex < 0 ? count - 1 : FocusIndex - 1); AutoTour = false; any = true; }
            if (In.Tour()) { AutoTour = !AutoTour; _tourTimer = 0f; if (AutoTour) Focus(FocusIndex + 1); any = true; }

            // Pointer -> world.
            Vector2 mouse = In.MousePosition();
            bool inWindow = mouse.x >= 0 && mouse.y >= 0 && mouse.x <= Screen.width && mouse.y <= Screen.height;
            Vector2 world = Cam.ScreenToWorldPoint(new Vector3(mouse.x, mouse.y, 10f));
            Shader.SetGlobalVector(WorldPointerId, new Vector4(world.x, world.y, inWindow ? 1f : 0f, 0f));

            // Hover.
            HoveredPanel = null;
            if (inWindow && Panels != null)
                foreach (var p in Panels)
                    if (p.Contains(world)) { HoveredPanel = p; break; }
            bool down = In.LeftHeld();
            if (Panels != null)
                foreach (var p in Panels)
                    p.SetPointer(world, p == HoveredPanel, down);

            // Click (press + release without much movement).
            if (In.LeftPressed()) { _pressed = true; _pressScreen = mouse; }
            if (_pressed && In.LeftReleased())
            {
                _pressed = false;
                if ((mouse - _pressScreen).sqrMagnitude < 100f && HoveredPanel != null)
                {
                    int idx = System.Array.IndexOf(Panels, HoveredPanel);
                    if (idx == FocusIndex) HoveredPanel.Click(world);
                    else Focus(idx);
                    AutoTour = false;
                    any = true;
                }
            }
            if (In.MouseMoved()) any |= inWindow && HoveredPanel != null;

            // Pan.
            Vector2 drag = In.PanDelta();
            if (drag.sqrMagnitude > 0f)
            {
                float worldPerPixel = _size * 2f / Mathf.Max(1, Screen.height);
                _pivotTarget -= drag * worldPerPixel;
                _pivot -= drag * worldPerPixel;
                AutoTour = false;
                any = true;
            }

            // Zoom at the cursor.
            float scroll = In.Scroll();
            if (Mathf.Abs(scroll) > 0.01f && inWindow)
            {
                float newSize = Mathf.Clamp(_sizeTarget * (1f - scroll * 0.12f), 1.2f, OverviewSize() * 1.4f);
                Vector2 toCursor = world - _pivotTarget;
                _pivotTarget = world - toCursor * (newSize / _sizeTarget);
                _sizeTarget = newSize;
                AutoTour = false;
                any = true;
            }

            if (any) _lastInputTime = Time.time;
        }

        /// <summary>Input System with a legacy Input Manager fallback.</summary>
        static class In
        {
#if ENABLE_INPUT_SYSTEM
            static readonly Key[] Digits = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

            public static int Digit()
            {
                var kb = Keyboard.current;
                if (kb == null) return -1;
                if (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) return 0;
                for (int i = 0; i < Digits.Length; i++)
                    if (kb[Digits[i]].wasPressedThisFrame) return i;
                return -1;
            }

            public static bool Next() => Keyboard.current != null && (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame);
            public static bool Prev() => Keyboard.current != null && Keyboard.current.leftArrowKey.wasPressedThisFrame;
            public static bool Tour() => Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame;
            public static Vector2 MousePosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1, -1);
            public static bool MouseMoved() => Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 0.5f;
            public static bool LeftHeld() => Mouse.current != null && Mouse.current.leftButton.isPressed;
            public static bool LeftPressed() => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            public static bool LeftReleased() => Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame;

            public static Vector2 PanDelta()
            {
                var m = Mouse.current;
                if (m == null) return Vector2.zero;
                return (m.rightButton.isPressed || m.middleButton.isPressed) ? m.delta.ReadValue() : Vector2.zero;
            }

            public static float Scroll()
            {
                var m = Mouse.current;
                return m == null ? 0f : Mathf.Clamp(m.scroll.ReadValue().y / 120f, -3f, 3f);
            }
#else
            public static int Digit()
            {
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)) return 0;
                for (int i = 0; i <= 9; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha0 + i)) return i;
                return -1;
            }

            public static bool Next() => Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow);
            public static bool Prev() => Input.GetKeyDown(KeyCode.LeftArrow);
            public static bool Tour() => Input.GetKeyDown(KeyCode.T);
            public static Vector2 MousePosition() => Input.mousePosition;
            public static bool MouseMoved() => Mathf.Abs(Input.GetAxis("Mouse X")) + Mathf.Abs(Input.GetAxis("Mouse Y")) > 0.01f;
            public static bool LeftHeld() => Input.GetMouseButton(0);
            public static bool LeftPressed() => Input.GetMouseButtonDown(0);
            public static bool LeftReleased() => Input.GetMouseButtonUp(0);

            public static Vector2 PanDelta()
            {
                if (!Input.GetMouseButton(1) && !Input.GetMouseButton(2)) return Vector2.zero;
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
            }

            public static float Scroll() => Input.mouseScrollDelta.y;
#endif
        }
    }
}
