using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Procedural lightning: every so often builds a jagged bolt (recursive midpoint displacement)
    /// from a random point in the storm cloud to the ground or a lightning rod, forks a few branches
    /// off it, and flickers it through a classic strike / re-strike / decay envelope. Fires the
    /// impact and cloud-flash particle systems at the ends and drives a flash light.
    /// </summary>
    public class VfxLightning : MonoBehaviour
    {
        public Transform cloudCenter;
        public float cloudRadius = 2.5f;
        public Transform rod;
        [Range(0f, 1f)] public float rodChance = 0.4f;
        public float groundRadius = 3.5f;
        public Vector2 interval = new Vector2(0.9f, 2.6f);
        public LineRenderer[] bolts;          // [0] main bolt, the rest are branches
        public float boltWidth = 0.22f;
        public ParticleSystem impact;
        public ParticleSystem cloudFlash;
        public Light flashLight;
        public float flashIntensity = 40f;

        const float StrikeDuration = 0.45f;
        readonly Vector3[] _main = new Vector3[65];
        readonly Vector3[] _branch = new Vector3[17];
        float _next;
        float _strikeTime = -1f;
        bool _reStruck;
        Vector3 _from, _to;

        void Start()
        {
            if (bolts == null || bolts.Length == 0 || bolts[0] == null || cloudCenter == null)
            {
                Debug.LogWarning($"[VfxLightning] {name}: bolts / cloudCenter not assigned - disabling.", this);
                enabled = false;
                return;
            }
            foreach (var b in bolts) if (b != null) b.enabled = false;
            _next = Time.time + 0.6f;
            if (flashLight != null) flashLight.intensity = 0f;
        }

        void Update()
        {
            if (Time.time >= _next)
            {
                Strike();
                _next = Time.time + Random.Range(interval.x, interval.y);
            }
            if (_strikeTime < 0f) return;

            float t = Time.time - _strikeTime;
            if (t > StrikeDuration)
            {
                foreach (var b in bolts) if (b != null) b.enabled = false;
                if (flashLight != null) flashLight.intensity = 0f;
                _strikeTime = -1f;
                return;
            }
            // Strike, dim, re-strike along a slightly different path, then decay.
            if (!_reStruck && t > 0.1f) { _reStruck = true; BuildBolts(0.35f); }
            float k = t < 0.06f ? 1f : t < 0.1f ? 0.25f : t < 0.16f ? 1f : Mathf.Exp(-(t - 0.16f) * 11f);
            SetBrightness(k);
            if (flashLight != null) flashLight.intensity = flashIntensity * k * k;
        }

        void Strike()
        {
            Vector2 c = Random.insideUnitCircle * cloudRadius;
            _from = cloudCenter.position + new Vector3(c.x, Random.Range(-0.3f, 0.3f), c.y);
            if (rod != null && Random.value < rodChance) _to = rod.position;
            else
            {
                Vector2 g = Random.insideUnitCircle * groundRadius;
                _to = transform.position + new Vector3(g.x, 0.02f, g.y);
            }
            _strikeTime = Time.time;
            _reStruck = false;
            BuildBolts(1f);

            if (impact != null)
            {
                impact.transform.position = _to;
                impact.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                impact.Play(true);
            }
            if (cloudFlash != null)
            {
                cloudFlash.transform.position = _from;
                cloudFlash.Play(true);
            }
            if (flashLight != null) flashLight.transform.position = _to + Vector3.up * 2f;
        }

        void BuildBolts(float variation)
        {
            // Main bolt by midpoint displacement.
            int n = _main.Length - 1;
            _main[0] = _from;
            _main[n] = _to;
            float len = Vector3.Distance(_from, _to);
            Displace(_main, 0, n, len * 0.22f * Mathf.Lerp(0.6f, 1f, variation));
            var main = bolts[0];
            main.enabled = true;
            main.positionCount = _main.Length;
            main.SetPositions(_main);
            main.widthMultiplier = boltWidth;

            // Branches fork downward and outward from random points on the main bolt.
            for (int b = 1; b < bolts.Length; b++)
            {
                var lr = bolts[b];
                if (lr == null) continue;
                int at = Random.Range(6, n * 3 / 4);
                Vector3 start = _main[at];
                Vector3 along = (_main[Mathf.Min(at + 2, n)] - _main[at]).normalized;
                Vector3 side = Vector3.Cross(along, Random.onUnitSphere).normalized;
                Vector3 dir = (along + side * Random.Range(0.6f, 1.3f)).normalized;
                float blen = Random.Range(1.2f, 3.6f) * (1f - (float)at / n * 0.5f);
                int m = _branch.Length - 1;
                _branch[0] = start;
                _branch[m] = start + dir * blen;
                Displace(_branch, 0, m, blen * 0.25f);
                lr.enabled = true;
                lr.positionCount = _branch.Length;
                lr.SetPositions(_branch);
                lr.widthMultiplier = boltWidth * Random.Range(0.35f, 0.6f);
            }
        }

        static void Displace(Vector3[] pts, int a, int b, float amount)
        {
            if (b - a < 2) return;
            int mid = (a + b) / 2;
            Vector3 p = (pts[a] + pts[b]) * 0.5f;
            Vector3 dir = (pts[b] - pts[a]).normalized;
            Vector3 offset = Vector3.ProjectOnPlane(Random.insideUnitSphere, dir) * amount;
            pts[mid] = p + offset;
            Displace(pts, a, mid, amount * 0.55f);
            Displace(pts, mid, b, amount * 0.55f);
        }

        void SetBrightness(float k)
        {
            for (int i = 0; i < bolts.Length; i++)
            {
                var lr = bolts[i];
                if (lr == null || !lr.enabled) continue;
                float a = i == 0 ? k : k * 0.7f;
                lr.startColor = new Color(1f, 1f, 1f, a);
                lr.endColor = new Color(1f, 1f, 1f, a * (i == 0 ? 1f : 0.2f));
            }
        }
    }
}
