using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Drives an orbital laser strike on a loop: a targeting reticle locks on and tightens while
    /// energy converges and a thin guide beam flickers; then the main beam slams down, holds with
    /// a boiling core and decays, while the ground melts white-hot and cools. Everything is driven
    /// from one clock so beam, light, reticle, melt glow and particle emitters stay in sync.
    /// Material values go through MaterialPropertyBlocks so the shared materials stay untouched.
    /// </summary>
    public class VfxLaserStrike : MonoBehaviour
    {
        public float period = 6.5f;
        public float chargeTime = 2.4f;
        public float beamTime = 1.5f;

        [Header("Reticle")]
        public Renderer reticle;
        public float reticleIntensity = 1.4f;

        [Header("Beam")]
        public Transform guideBeam;
        public Transform beam;
        public Transform beamCore;
        public float beamWidth = 1.1f;
        public float coreWidth = 0.4f;

        [Header("Ground")]
        public Renderer melt;
        public Color meltHot = new Color(6f, 3.5f, 1.4f);
        public Color meltCool = new Color(1.2f, 0.12f, 0.02f);
        public Light flash;
        public float flashIntensity = 60f;

        [Header("Particles")]
        public ParticleSystem charge;
        public ParticleSystem impact;
        public ParticleSystem[] sustain;

        MaterialPropertyBlock _mpb;
        bool _fired;
        float _lastCycle;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float t = Time.time % period;
            if (t < _lastCycle) _fired = false;        // new cycle
            _lastCycle = t;

            float fireAt = chargeTime;
            float endBeam = chargeTime + beamTime;
            bool charging = t < fireAt;
            bool firing = t >= fireAt && t < endBeam;

            // Reticle: fades in, tightens, blinks faster as lock-on nears; dims after firing.
            if (reticle != null)
            {
                float k = charging ? Mathf.SmoothStep(0f, 1f, t / 0.5f) : Mathf.Clamp01(1f - (t - fireAt) / 0.6f);
                float blink = charging ? 0.75f + 0.25f * Mathf.Sign(Mathf.Sin(t * Mathf.Lerp(4f, 26f, t / fireAt))) : 1f;
                float s = charging ? Mathf.Lerp(1.7f, 1f, Mathf.SmoothStep(0f, 1f, t / fireAt)) : 1f;
                reticle.transform.localScale = new Vector3(s, s, s) * _reticleBase;
                SetFloat(reticle, IntensityId, reticleIntensity * k * blink);
            }

            // Guide beam: a flickering hairline during the last second of the charge.
            if (guideBeam != null)
            {
                float g = charging ? Mathf.Clamp01((t - (fireAt - 1.1f)) / 0.3f) : 0f;
                g *= Random.value > 0.25f ? 1f : 0.3f;
                SetBeam(guideBeam, 0.06f, g);
            }

            // Main beam: slam in, swell, hold with a shimmer, then pinch out.
            float w = 0f;
            if (firing)
            {
                float bt = t - fireAt;
                float attack = Mathf.Clamp01(bt / 0.08f);
                float release = Mathf.Clamp01((endBeam - t) / 0.35f);
                float swell = 1f + 0.25f * Mathf.Exp(-bt * 6f);
                w = attack * release * swell * (0.92f + 0.08f * Mathf.Sin(bt * 60f));
            }
            if (beam != null) SetBeam(beam, beamWidth, w);
            if (beamCore != null) SetBeam(beamCore, coreWidth, w);

            if (!_fired && t >= fireAt)
            {
                _fired = true;
                if (impact != null) { impact.Stop(true, ParticleSystemStopBehavior.StopEmitting); impact.Play(true); }
            }

            if (charge != null)
            {
                var em = charge.emission;
                em.enabled = charging && t > 0.3f;
            }
            if (sustain != null)
                foreach (var ps in sustain)
                {
                    if (ps == null) continue;
                    var em = ps.emission;
                    em.enabled = firing;
                }

            // Melt: white-hot while the beam is on, then cools through orange to dull red and out.
            if (melt != null)
            {
                Color c;
                if (charging) c = meltCool * (0.35f * (1f - Mathf.Clamp01(t / fireAt)));   // last embers fade out
                else if (firing) c = meltHot * Mathf.Clamp01((t - fireAt) / 0.15f);
                else
                {
                    float ct = (t - endBeam) / Mathf.Max(period - endBeam, 0.01f);
                    c = Color.Lerp(meltHot, meltCool, Mathf.Clamp01(ct * 2.5f)) * Mathf.Lerp(1f, 0.35f, ct);
                }
                melt.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                melt.SetPropertyBlock(_mpb);
            }

            if (flash != null)
            {
                float f = firing ? w * (1f + 1.5f * Mathf.Exp(-(t - fireAt) * 5f)) : 0f;
                if (charging) f = 0.06f * Mathf.Clamp01(t / fireAt);
                flash.intensity = flashIntensity * f;
            }
        }

        float _reticleBase = 1f;
        void Awake()
        {
            if (reticle != null) _reticleBase = reticle.transform.localScale.x;
        }

        void SetBeam(Transform tr, float width, float k)
        {
            var s = tr.localScale;
            tr.localScale = new Vector3(width * Mathf.Max(k, 0.001f), s.y, width * Mathf.Max(k, 0.001f));
            var r = tr.GetComponent<Renderer>();
            if (r != null)
            {
                r.enabled = k > 0.001f;
                SetFloat(r, IntensityId, Mathf.Clamp01(k) * 1.0f + 0.0001f);
            }
        }

        void SetFloat(Renderer r, int id, float v)
        {
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(id, v);
            r.SetPropertyBlock(_mpb);
        }
    }
}
