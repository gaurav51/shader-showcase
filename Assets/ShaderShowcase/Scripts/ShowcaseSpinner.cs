using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>Spins and gently bobs a display object.</summary>
    public class ShowcaseSpinner : MonoBehaviour
    {
        public Vector3 degreesPerSecond = new Vector3(0f, 30f, 0f);
        public Space space = Space.Self;
        public float bobHeight = 0.15f;
        public float bobSpeed = 1.2f;
        [Tooltip("If > 0, swings back and forth around local Y instead of only spinning.")]
        public float swingAngle = 0f;
        public float swingSpeed = 0.8f;

        Vector3 _basePosition;
        Quaternion _baseRotation;
        float _phase;

        void Awake()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
            _phase = Random.value * Mathf.PI * 2f;
        }

        void Update()
        {
            if (swingAngle > 0f)
                transform.localRotation = _baseRotation * Quaternion.Euler(Mathf.Sin(Time.time * swingSpeed * 0.7f) * swingAngle * 0.35f, Mathf.Sin(Time.time * swingSpeed) * swingAngle, 0f);
            else
                transform.Rotate(degreesPerSecond * Time.deltaTime, space);
            if (bobHeight > 0f)
            {
                float y = Mathf.Sin(Time.time * bobSpeed + _phase) * bobHeight;
                transform.localPosition = _basePosition + new Vector3(0f, y, 0f);
            }
        }
    }
}
