using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>
    /// Sways a flask and feeds its motion into the WobblyLiquid shader as a damped
    /// spring, so the liquid surface sloshes and settles.
    /// </summary>
    public class ShowcaseLiquidWobble : MonoBehaviour
    {
        static readonly int WobbleXId = Shader.PropertyToID("_WobbleX");
        static readonly int WobbleZId = Shader.PropertyToID("_WobbleZ");

        public Renderer liquid;
        public float swayAngle = 22f;
        public float swaySpeed = 1.4f;
        public float maxWobble = 0.35f;
        public float wobbleSpeed = 1.6f;
        public float recovery = 1.5f;

        MaterialPropertyBlock _mpb;
        Vector3 _lastPos;
        Vector3 _lastEuler;
        float _addX, _addZ, _time;
        Quaternion _baseRotation;

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
            _baseRotation = transform.localRotation;
            _lastPos = transform.position;
            _lastEuler = transform.rotation.eulerAngles;
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            _time += dt;

            // Sway: smooth tilt with a sharp "jolt" every few seconds.
            float t = Time.time * swaySpeed;
            float jolt = Mathf.Sin(t * 0.37f) > 0.85f ? Mathf.Sin(t * 9f) * 0.6f : 0f;
            float tiltZ = (Mathf.Sin(t) + jolt) * swayAngle;
            float tiltX = Mathf.Sin(t * 0.7f + 1f) * swayAngle * 0.5f;
            transform.localRotation = _baseRotation * Quaternion.Euler(tiltX, 0f, tiltZ);

            // Spring decays toward rest.
            _addX = Mathf.Lerp(_addX, 0f, dt * recovery);
            _addZ = Mathf.Lerp(_addZ, 0f, dt * recovery);

            float pulse = 2f * Mathf.PI * wobbleSpeed;
            float wobbleX = _addX * Mathf.Sin(pulse * _time);
            float wobbleZ = _addZ * Mathf.Sin(pulse * _time);

            Vector3 velocity = (_lastPos - transform.position) / dt;
            Vector3 euler = transform.rotation.eulerAngles;
            Vector3 angular = new Vector3(Mathf.DeltaAngle(_lastEuler.x, euler.x), 0f, Mathf.DeltaAngle(_lastEuler.z, euler.z)) / dt;

            _addX += Mathf.Clamp((velocity.x + angular.z * 0.01f) * maxWobble, -maxWobble, maxWobble);
            _addZ += Mathf.Clamp((velocity.z + angular.x * 0.01f) * maxWobble, -maxWobble, maxWobble);
            _addX = Mathf.Clamp(_addX, -maxWobble, maxWobble);
            _addZ = Mathf.Clamp(_addZ, -maxWobble, maxWobble);

            if (liquid != null)
            {
                liquid.GetPropertyBlock(_mpb);
                _mpb.SetFloat(WobbleXId, wobbleX);
                _mpb.SetFloat(WobbleZId, wobbleZ);
                liquid.SetPropertyBlock(_mpb);
            }

            _lastPos = transform.position;
            _lastEuler = euler;
        }
    }
}
