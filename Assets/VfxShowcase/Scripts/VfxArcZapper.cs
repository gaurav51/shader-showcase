using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Re-aims electric arc quads (ShaderShowcase/ElectricArc material, x = along the arc)
    /// between a source and random targets: fixed conductor points or random spots on a sphere.
    /// Each quad is stretched between its end points and turned around that axis to face the
    /// camera, then re-strikes after a short random interval.
    /// </summary>
    public class VfxArcZapper : MonoBehaviour
    {
        public Transform source;
        public Transform[] conductors;
        public Transform[] arcs;
        public float strayRadius = 1.4f;
        [Range(0f, 1f)] public float conductorChance = 0.65f;
        public Vector2 strikeInterval = new Vector2(0.08f, 0.35f);
        public float width = 0.5f;
        public Light flashLight;
        public float flashIntensity = 6f;

        Vector3[] _targets;
        float[] _timers;
        float _flash;

        void Start()
        {
            _targets = new Vector3[arcs.Length];
            _timers = new float[arcs.Length];
            for (int i = 0; i < arcs.Length; i++) Restrike(i);
        }

        void Restrike(int i)
        {
            if (conductors != null && conductors.Length > 0 && Random.value < conductorChance)
                _targets[i] = conductors[Random.Range(0, conductors.Length)].position;
            else
                _targets[i] = source.position + Random.onUnitSphere * strayRadius * Random.Range(0.6f, 1f);
            _timers[i] = Random.Range(strikeInterval.x, strikeInterval.y);
            _flash = 1f;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            Vector3 camPos = cam != null ? cam.transform.position : source.position + Vector3.back * 10f;
            for (int i = 0; i < arcs.Length; i++)
            {
                _timers[i] -= Time.deltaTime;
                if (_timers[i] <= 0f) Restrike(i);

                Vector3 a = source.position, b = _targets[i];
                Vector3 axis = b - a;
                float len = axis.magnitude;
                if (len < 1e-3f) continue;
                axis /= len;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 toCam = (camPos - mid).normalized;
                Vector3 up = Vector3.Cross(toCam, axis);
                if (up.sqrMagnitude < 1e-4f) up = Vector3.up;
                Vector3 fwd = Vector3.Cross(axis, up.normalized);
                var t = arcs[i];
                t.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up.normalized));
                t.localScale = new Vector3(len, Mathf.Max(width, len * 0.3f), 1f);
            }

            if (flashLight != null)
            {
                _flash = Mathf.MoveTowards(_flash, 0.35f, Time.deltaTime * 8f);
                flashLight.intensity = flashIntensity * (_flash + Random.value * 0.25f);
            }
        }
    }
}
