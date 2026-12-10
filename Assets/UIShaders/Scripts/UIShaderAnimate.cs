using UnityEngine;
using UnityEngine.UI;

namespace UIShaders
{
    /// <summary>
    /// Animates one float on this Graphic's material. Health bars, radial cooldowns and
    /// dissolves in shipping games are the same idea: gameplay sets the float, this just
    /// loops it for a demo or a placeholder meter.
    ///
    /// A private material copy is made at play time, so the shared asset is left alone.
    /// From your own code, skip this and call <c>image.material.SetFloat("_Fill", value)</c>
    /// on an instanced material.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("UI/Game Shader Animate")]
    public class UIShaderAnimate : MonoBehaviour
    {
        public enum Wave
        {
            PingPong,
            Saw,
            Hold
        }

        [Tooltip("Shader property to drive. Progress uses _Fill, Dissolve uses _Dissolve.")]
        public string property = "_Fill";

        public Wave wave = Wave.PingPong;

        [Tooltip("Cycles per second.")]
        public float speed = 0.3f;

        public float min = 0f;
        public float max = 1f;

        Graphic _graphic;
        Material _copy;

        void Awake()
        {
            _graphic = GetComponent<Graphic>();
            if (_graphic == null || _graphic.material == null) return;
            _copy = Instantiate(_graphic.material);
            _copy.name = _graphic.material.name + " (runtime)";
            _graphic.material = _copy;
        }

        void Update()
        {
            if (_copy == null || wave == Wave.Hold || !_copy.HasProperty(property)) return;
            float u = wave == Wave.Saw ? Mathf.Repeat(Time.time * speed, 1f) : Mathf.PingPong(Time.time * speed, 1f);
            _copy.SetFloat(property, Mathf.Lerp(min, max, u));
        }

        void OnDestroy()
        {
            if (_copy != null) Destroy(_copy);
        }
    }
}
