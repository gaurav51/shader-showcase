using UnityEngine;
using UnityEngine.UI;

namespace UIShaders
{
    /// <summary>
    /// Drives a UI/Game/Segmented Bar from one number, the way fighting and action games do.
    /// Set <see cref="value"/>: on damage the bar drops at once and the lost chunk hangs as a
    /// bright chip, then drains away; on a heal the target shows as a ghost and the bar fills up
    /// to it. Hits that land while the chip hangs keep it hanging, so combos read as one chunk.
    ///
    /// A private material copy is made at play time, so the shared asset is left alone.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("UI/Game Bar Trail")]
    public class UIBarTrail : MonoBehaviour
    {
        [Range(0f, 1f)]
        public float value = 1f;

        [Tooltip("Seconds the damage chip hangs before it drains.")]
        public float hold = 0.45f;

        [Tooltip("Bar lengths per second the damage chip drains.")]
        public float drainSpeed = 0.55f;

        [Tooltip("Bar lengths per second a heal fills.")]
        public float healSpeed = 0.35f;

        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int TrailId = Shader.PropertyToID("_Trail");

        Graphic _graphic;
        Material _copy;
        float _trail;
        float _last;
        float _holdLeft;

        void Awake()
        {
            _graphic = GetComponent<Graphic>();
            _trail = _last = Mathf.Clamp01(value);
            if (_graphic == null || _graphic.material == null) return;
            _copy = Instantiate(_graphic.material);
            _copy.name = _graphic.material.name + " (runtime)";
            _graphic.material = _copy;
        }

        /// <summary>Jumps the bar to <see cref="value"/> with no chip or heal animation.</summary>
        public void Snap()
        {
            _trail = _last = Mathf.Clamp01(value);
            _holdLeft = 0f;
        }

        void Update()
        {
            float v = Mathf.Clamp01(value);
            if (v < _last - 1e-4f) _holdLeft = hold;
            _last = v;

            if (_trail > v)
            {
                if (_holdLeft > 0f) _holdLeft -= Time.deltaTime;
                else _trail = Mathf.MoveTowards(_trail, v, drainSpeed * Time.deltaTime);
            }
            else if (_trail < v)
            {
                _trail = Mathf.MoveTowards(_trail, v, healSpeed * Time.deltaTime);
            }

            if (_copy == null) return;
            _copy.SetFloat(FillId, v);
            _copy.SetFloat(TrailId, _trail);
        }

        void OnDestroy()
        {
            if (_copy != null) Destroy(_copy);
        }
    }
}
