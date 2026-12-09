using UnityEngine;

namespace Shader2DShowcase
{
    /// <summary>
    /// Drives the Liquid Orb shader with spring physics: hovering sets the target fill from the
    /// pointer height, the level change and pointer motion feed a damped slosh, and a click
    /// takes a gulp. Writes _Fill, _Slosh and _Wobble to the orb's material instance.
    /// </summary>
    public class Shader2DLiquidOrb : MonoBehaviour
    {
        public Shader2DPanel panel;
        public Renderer target;
        [Range(0f, 1f)] public float idleFill = 0.62f;
        public float fillSpring = 6f;
        public float sloshStiffness = 28f;
        public float sloshDamping = 2.6f;

        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int SloshId = Shader.PropertyToID("_Slosh");
        static readonly int WobbleId = Shader.PropertyToID("_Wobble");

        Material _mat;
        float _fill, _fillVel, _slosh, _sloshVel, _lastPointerX;
        int _seenClicks;

        void Start()
        {
            _fill = idleFill;
            if (panel != null) _seenClicks = panel.Clicks;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float targetFill = idleFill + Mathf.Sin(Time.time * 0.35f) * 0.18f; // slowly "drains" and refills
            float pointerDX = 0f;
            if (panel != null)
            {
                if (panel.Hover > 0.5f)
                {
                    targetFill = Mathf.InverseLerp(0.14f, 0.86f, panel.PointerUV.y);
                    pointerDX = (panel.PointerUV.x - _lastPointerX) / Mathf.Max(dt, 1e-4f);
                }
                _lastPointerX = panel.PointerUV.x;
                if (panel.Clicks != _seenClicks)
                {
                    _seenClicks = panel.Clicks;
                    _fill = Mathf.Max(0.05f, _fill - 0.35f);  // gulp
                    _sloshVel += Random.value > 0.5f ? 3.5f : -3.5f;
                }
            }

            // Fill follows its target on a critically-ish damped spring; level changes kick the slosh.
            float accel = (targetFill - _fill) * fillSpring * fillSpring - _fillVel * 2f * fillSpring;
            _fillVel += accel * dt;
            _fill = Mathf.Clamp01(_fill + _fillVel * dt);

            float sloshAccel = -_slosh * sloshStiffness - _sloshVel * sloshDamping + Mathf.Clamp(pointerDX, -6f, 6f) * 2.5f + _fillVel * 3f * Mathf.Sin(Time.time * 7f);
            _sloshVel += sloshAccel * dt;
            _slosh = Mathf.Clamp(_slosh + _sloshVel * dt, -0.9f, 0.9f);

            if (target == null) return;
            if (_mat == null) _mat = target.material; // same instance Shader2DPanel already created
            _mat.SetFloat(FillId, _fill);
            _mat.SetFloat(SloshId, _slosh);
            _mat.SetFloat(WobbleId, Mathf.Clamp01(Mathf.Abs(_sloshVel) * 0.25f + Mathf.Abs(_slosh)));
        }
    }
}
