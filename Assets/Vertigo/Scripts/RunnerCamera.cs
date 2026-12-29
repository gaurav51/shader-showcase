using UnityEngine;

namespace Vertigo
{
    /// <summary>
    /// Follow camera. The player always owns it; when they leave it alone it drifts round behind the run.
    /// Speed pulls it back and widens the lens, walls tilt it, landings and dashes kick it.
    /// </summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(50)]
    public class RunnerCamera : MonoBehaviour
    {
        public RunnerMotor motor;
        public RunnerAvatar avatar;
        public float distance = 5.4f, fov = 62f;

        public float Yaw { get; private set; }
        public Camera Cam { get; private set; }

        float _pitch = 13f, _idle = 9f, _dist, _roll, _trauma, _kick, _swing, _fast, _shaft, _pull;
        Vector3 _focus, _side;

        void Awake()
        {
            Cam = GetComponent<Camera>();
            _dist = distance;
        }

        public void Look(Vector2 degrees)
        {
            if (degrees.sqrMagnitude < 1e-6f) return;
            Yaw += degrees.x;
            _pitch = Mathf.Clamp(_pitch - degrees.y, -45f, 75f);
            _idle = 0f;
        }

        public void Shake(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);
        public void Kick(float degrees) => _kick = degrees;

        public void Snap(Vector3 facing)
        {
            Yaw = Quaternion.LookRotation(facing).eulerAngles.y;
            _pitch = 13f;
            _idle = 9f;
            _focus = motor.RenderPosition + Vector3.up * 1.5f;
            _dist = distance;
            _roll = _trauma = _kick = 0f;
        }

        float Free(Vector3 dir, float reach) =>
            Physics.SphereCast(_focus, 0.28f, dir, out var hit, reach, RunnerMotor.Solid, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.8f, hit.distance) : reach;

        static float Ease(float rate) => 1f - Mathf.Exp(-rate * Time.deltaTime);

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            var s = motor.State;
            Vector3 v = motor.Velocity, flat = new Vector3(v.x, 0f, v.z);
            float speed = flat.magnitude;
            _fast = Mathf.Lerp(_fast, Mathf.InverseLerp(6f, 20f, v.magnitude), Ease(s == Move.Dash ? 14f : 4f));

            // drift behind the run once the player has let go of the camera
            _idle += dt;
            _shaft = s == Move.WallSlide ? 1.2f : s == Move.Ground ? 0f : _shaft - dt;     // kicking between walls must not spin the view
            Vector3 view = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            if (_idle > 0.9f && speed > 3f && Vector3.Dot(view, flat / speed) > -0.35f && _shaft <= 0f)
            {
                float want = Quaternion.LookRotation(flat).eulerAngles.y;
                float rate = (s == Move.WallRun ? 3.2f : 2.1f) * Mathf.Clamp01(speed / 10f) * Mathf.Clamp01((_idle - 0.9f) * 2f);
                Yaw = Mathf.LerpAngle(Yaw, want, Ease(rate));
                float tilt = Mathf.Clamp(13f - v.y * 0.7f, 4f, 30f);
                if (s == Move.Swing) tilt = 4f;
                if (s == Move.Glide || s == Move.Bar) tilt = 13f;
                _pitch = Mathf.Lerp(_pitch, tilt, Ease(1.4f));
            }

            Vector3 at = motor.RenderPosition + Vector3.up * (motor.Low ? 1.1f : 1.55f) + flat * 0.05f;
            float climb = s == Move.Slam ? 40f : s == Move.Bar ? 4f : s == Move.Air || s == Move.Dash ? (v.y < -14f ? 16f : 6.5f) : 11f;    // hops do not bounce the view
            _side = Vector3.Lerp(_side, s == Move.WallRun ? motor.WallNormal * 1.2f : s == Move.Zip ? Vector3.Cross(Vector3.up, motor.Facing) * 1.7f : Vector3.zero, Ease(4f));      // step out from a wall or a line so it does not fill the view
            at += _side;
            _focus = new Vector3(Mathf.Lerp(_focus.x, at.x, Ease(20f)), Mathf.Lerp(_focus.y, at.y, Ease(climb)), Mathf.Lerp(_focus.z, at.z, Ease(20f)));

            _swing = Mathf.Lerp(_swing, s == Move.Swing ? 1f : s == Move.Glide ? 0.7f : s == Move.Grind || s == Move.Zip || s == Move.Bar ? 0.4f : 0f, Ease(3f));
            float wantDist = distance + 1.3f * _fast + 2.6f * _swing;
            Quaternion look = Quaternion.Euler(_pitch, Yaw, 0f);
            Vector3 back = look * Vector3.back;
            float free = Free(back, wantDist);
            if (free < wantDist * 0.7f && _idle > 0.5f)     // blocked: swing round to the nearest side with a view
                for (float off = 20f; off <= 100f; off += 20f)
                {
                    float left = Free(Quaternion.Euler(_pitch, Yaw - off, 0f) * Vector3.back, wantDist), right = Free(Quaternion.Euler(_pitch, Yaw + off, 0f) * Vector3.back, wantDist);
                    if (Mathf.Max(left, right) < Mathf.Max(free + 1f, wantDist * 0.8f)) continue;
                    Yaw += (right > left ? off : -off) * Ease(6f);
                    break;
                }
            wantDist = free;
            _dist = wantDist < _dist ? Mathf.SmoothDamp(_dist, wantDist, ref _pull, 0.05f, 60f, dt) : Mathf.Lerp(_dist, wantDist, Ease(4f));

            avatar.Hide(_dist < 0.9f);       // backed into a corner: see past the runner, not into them

            float lean = s == Move.WallRun ? Mathf.Sign(Vector3.Dot(motor.WallNormal, look * Vector3.right)) * -8f : 0f;
            _roll = Mathf.Lerp(_roll, lean, Ease(7f));
            _kick = Mathf.Lerp(_kick, 0f, Ease(6f));
            _trauma = Mathf.Max(0f, _trauma - dt * 1.9f);
            float shake = _trauma * _trauma, t = Time.time * 24f;
            float N(float k) => (Mathf.PerlinNoise(t, k) - 0.5f) * 2f * shake;

            transform.SetPositionAndRotation(_focus + back * _dist, look * Quaternion.Euler(N(1f) * 2.5f, N(9f) * 2.5f, _roll + N(5f) * 3f));
            Cam.fieldOfView = fov + 17f * _fast + _kick;
        }
    }
}
