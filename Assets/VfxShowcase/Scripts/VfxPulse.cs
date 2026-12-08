using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Drives a light's intensity and/or a float material property from a curve that is
    /// synchronised to a looping ParticleSystem's playback time (or a free-running period),
    /// so flashes line up exactly with particle bursts.
    /// </summary>
    public class VfxPulse : MonoBehaviour
    {
        [Tooltip("Looping system to sync with. If empty, 'period' is used.")]
        public ParticleSystem sync;
        public float period = 4f;
        [Tooltip("Evaluated with time in seconds since the start of the loop.")]
        public AnimationCurve curve = AnimationCurve.Linear(0, 1, 1, 1);

        public Light targetLight;
        public float lightIntensity = 10f;

        public Renderer targetRenderer;
        public string materialProperty = "_Intensity";
        public float propertyScale = 1f;
        public float propertyBase = 0f;

        MaterialPropertyBlock _mpb;
        int _propId;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _propId = Shader.PropertyToID(materialProperty);
        }

        void LateUpdate()
        {
            float t = sync != null ? sync.time : Mathf.Repeat(Time.time, period);
            float k = curve.Evaluate(t);
            if (targetLight != null) targetLight.intensity = lightIntensity * k;
            if (targetRenderer != null)
            {
                targetRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(_propId, propertyBase + k * propertyScale);
                targetRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
