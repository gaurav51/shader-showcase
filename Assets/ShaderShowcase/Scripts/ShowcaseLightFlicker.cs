using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>Flickers a light: smooth noise for fire, sharp random strobes for electricity.</summary>
    [RequireComponent(typeof(Light))]
    public class ShowcaseLightFlicker : MonoBehaviour
    {
        public enum Mode { Fire, Electric }

        public Mode mode = Mode.Fire;
        public float speed = 6f;
        [Range(0f, 1f)] public float amount = 0.4f;

        Light _light;
        float _baseIntensity;
        float _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        void Update()
        {
            float t = Time.time * speed + _seed;
            float k;
            if (mode == Mode.Fire)
            {
                k = Mathf.PerlinNoise(t, _seed) * 0.7f + Mathf.PerlinNoise(t * 2.7f, _seed + 5f) * 0.3f;
            }
            else
            {
                // Matches the arc shader re-striking: a new random level each step.
                float step = Mathf.Floor(Time.time * 14f);
                k = Mathf.Repeat(Mathf.Sin(step * 12.9898f + _seed) * 43758.5453f, 1f);
                k = k > 0.3f ? k : 0.1f;
            }
            _light.intensity = _baseIntensity * (1f - amount + amount * 2f * k);
        }
    }
}
