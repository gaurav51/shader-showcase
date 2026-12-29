using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Entropy
{
    /// <summary>Slow orbit that glides between framings, with trauma-based shake. Right-drag orbits, scroll zooms.</summary>
    [RequireComponent(typeof(Camera))]
    public class EntropyCamera : MonoBehaviour
    {
        public float drift = 4f;    // degrees per second
        public Transform keyLight;  // turns with the camera, so shapes are never lit from behind

        public Camera Camera { get; private set; }
        /// <summary>View direction and screen-right, both level with the floor.</summary>
        public Vector3 Flat => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
        public Vector3 Right => Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;

        float _yaw = 20f, _pitch = 10f, _distance = 40f, _look = 6f;
        float _toPitch = 10f, _toDistance = 30f, _toLook = 8f;
        float _vPitch, _vDistance, _vLook, _userPitch, _zoom = 1f, _trauma;

        void Awake() => Camera = GetComponent<Camera>();

        public void Frame(float distance, float pitch, float look)
        {
            _toDistance = distance;
            _toPitch = pitch;
            _toLook = look;
        }

        public void Shake(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        void LateUpdate()
        {
            Vector2 drag = Vector2.zero;
            float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed) drag = mouse.delta.ReadValue();
                scroll = mouse.scroll.ReadValue().y;
            }
#else
            if (Input.GetMouseButton(1)) drag = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
            scroll = Input.mouseScrollDelta.y;
#endif
            float dt = Tween.RealDelta;
            if (dt <= 0f) return;
            _yaw += drift * dt + drag.x * 0.2f;
            _userPitch = Mathf.Clamp(_userPitch - drag.y * 0.15f, -40f, 60f);
            if (scroll != 0f) _zoom = Mathf.Clamp(_zoom * (1f - Mathf.Sign(scroll) * 0.06f), 0.4f, 1.8f);

            _pitch = Mathf.SmoothDamp(_pitch, _toPitch, ref _vPitch, 1.1f, 1000f, dt);
            _distance = Mathf.SmoothDamp(_distance, _toDistance, ref _vDistance, 1.1f, 1000f, dt);
            _look = Mathf.SmoothDamp(_look, _toLook, ref _vLook, 1.1f, 1000f, dt);

            _trauma = Mathf.Max(0f, _trauma - dt * 0.8f);
            float s = _trauma * _trauma, t = Time.realtimeSinceStartup * 22f;
            float N(float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f * s;

            keyLight.rotation = Quaternion.Euler(46f, _yaw + 42f, 0f);

            // never below the floor
            var rot = Quaternion.Euler(Mathf.Clamp(_pitch + _userPitch, 1f, 85f), _yaw, 0f);
            Vector3 pos = new Vector3(0f, _look, 0f) - rot * Vector3.forward * (_distance * _zoom);
            pos.y = Mathf.Max(pos.y, 0.6f);
            transform.SetPositionAndRotation(pos + rot * new Vector3(N(1f), N(5f), 0f) * 0.5f, rot * Quaternion.Euler(N(9f) * 1.5f, N(13f) * 1.5f, N(17f) * 2.5f));
        }
    }
}
