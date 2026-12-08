using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Spiral galaxy drawn with a ParticleSystem whose particles are placed by script every frame.
    /// Uses the density-wave trick: every star moves on an ellipse, and each ellipse is turned a
    /// little more than the one inside it. The ellipses crowd together along two spiral arms that
    /// stay stable while the stars themselves keep orbiting at their own (differential) speeds.
    /// A second system adds large, faint nebula glows that follow the arms, plus the bright core.
    /// </summary>
    public class VfxGalaxy : MonoBehaviour
    {
        public ParticleSystem stars;
        public ParticleSystem nebula;
        public int starCount = 14000;
        public int nebulaCount = 260;
        public float radius = 5.5f;
        public float coreRadius = 0.9f;
        [Tooltip("Extra ellipse rotation per unit radius (radians) - how tightly the arms wind.")]
        public float twist = 1.15f;
        [Tooltip("Ellipse minor/major ratio in the arm region.")]
        public float eccentricity = 0.72f;
        public float patternSpeed = 0.06f;
        public float orbitSpeed = 0.55f;
        public float thickness = 0.12f;
        public Color coreColor = new Color(1.6f, 1.2f, 0.75f);
        public Color armColor = new Color(0.55f, 0.7f, 1.6f);
        public Color outerColor = new Color(0.35f, 0.4f, 1.0f);
        public Color hiiColor = new Color(1.8f, 0.45f, 1.1f);
        public int seed = 11;

        struct Star { public float a, ecc, phase, height, size, bright; public Color32 color; public uint seed; }

        Star[] _stars, _neb;
        ParticleSystem.Particle[] _pStars, _pNeb;
        float _time;

        void OnEnable()
        {
            Generate();
        }

        void Generate()
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            float Gauss() { float u = Mathf.Max(R(), 1e-6f), v = R(); return Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(2f * Mathf.PI * v); }

            _stars = new Star[starCount];
            for (int i = 0; i < starCount; i++)
            {
                // Exponential disc + a dense bulge.
                bool bulge = R() < 0.22f;
                float a = bulge ? Mathf.Abs(Gauss()) * coreRadius * 0.6f : -Mathf.Log(1f - R() * 0.985f) * radius * 0.28f + coreRadius * 0.15f;
                a = Mathf.Min(a, radius * 1.15f);
                float t = Mathf.Clamp01(a / radius);
                var s = new Star
                {
                    a = a,
                    ecc = Mathf.Lerp(1f, eccentricity, Mathf.SmoothStep(0f, 1f, a / (coreRadius * 1.5f))),
                    phase = R() * Mathf.PI * 2f,
                    height = Gauss() * thickness * (bulge ? 2.2f : Mathf.Lerp(1f, 0.5f, t)),
                    size = (bulge ? 0.11f : 0.085f) * Mathf.Lerp(0.6f, 1.6f, R() * R()),
                    bright = Mathf.Lerp(0.35f, 1f, R()),
                    seed = (uint)rnd.Next()
                };
                Color c = bulge ? coreColor : Color.Lerp(Color.Lerp(coreColor, armColor, Mathf.SmoothStep(0f, 0.45f, t)), outerColor, Mathf.SmoothStep(0.45f, 1f, t));
                c = Color.Lerp(c, Color.white, R() * 0.35f);
                if (!bulge && R() < 0.025f) { c = hiiColor; s.size *= 2.2f; } // star-forming knots
                s.color = Encode(c * s.bright);
                _stars[i] = s;
            }

            _neb = new Star[nebulaCount];
            for (int i = 0; i < nebulaCount; i++)
            {
                float a = Mathf.Lerp(coreRadius * 0.8f, radius, Mathf.Sqrt(R()));
                float t = a / radius;
                Color c = Color.Lerp(armColor, hiiColor, R() < 0.3f ? 0.8f : 0.1f) * Mathf.Lerp(0.6f, 0.25f, t);
                c.a = 0.35f;
                _neb[i] = new Star
                {
                    a = a,
                    ecc = eccentricity,
                    phase = R() * Mathf.PI * 2f,
                    height = Gauss() * thickness * 0.5f,
                    size = Mathf.Lerp(1.4f, 2.4f, R()) * Mathf.Lerp(1f, 0.7f, t),
                    color = Encode(c),
                    seed = (uint)rnd.Next()
                };
            }

            _pStars = new ParticleSystem.Particle[starCount + 1];
            _pNeb = new ParticleSystem.Particle[nebulaCount];
            ConfigureSystem(stars, starCount + 1);
            ConfigureSystem(nebula, nebulaCount);
        }

        // HDR colours above 1 are carried through the 8-bit vertex colour by pre-dividing by 2;
        // the galaxy materials multiply by 2 again via their _Color.
        static Color32 Encode(Color c) => new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a);

        static void ConfigureSystem(ParticleSystem ps, int max)
        {
            if (ps == null) return;
            var main = ps.main;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission;
            em.enabled = false;
        }

        void LateUpdate()
        {
            if (_stars == null || stars == null) return;
            _time = Time.time;

            float pattern = _time * patternSpeed;
            for (int i = 0; i < _stars.Length; i++)
                _pStars[i] = Place(ref _stars[i], pattern, 1f);

            // Bright core sprite.
            var core = new ParticleSystem.Particle
            {
                position = Vector3.zero,
                startSize = coreRadius * 3.2f,
                startColor = Encode(coreColor * 0.9f),
                startLifetime = 1e6f,
                remainingLifetime = 1e6f,
                randomSeed = 1
            };
            _pStars[_stars.Length] = core;
            stars.SetParticles(_pStars, _pStars.Length);

            if (nebula != null)
            {
                for (int i = 0; i < _neb.Length; i++)
                    _pNeb[i] = Place(ref _neb[i], pattern, 0.6f);
                nebula.SetParticles(_pNeb, _pNeb.Length);
            }
        }

        ParticleSystem.Particle Place(ref Star s, float pattern, float speedScale)
        {
            // Keplerian-ish: inner stars orbit faster (flat rotation curve outside the core).
            float omega = orbitSpeed * speedScale / Mathf.Max(s.a, coreRadius * 0.5f);
            float theta = s.phase + _time * omega;
            float tilt = s.a * twist + pattern;
            float x = s.a * Mathf.Cos(theta);
            float z = s.a * s.ecc * Mathf.Sin(theta);
            float ct = Mathf.Cos(tilt), st = Mathf.Sin(tilt);
            var pos = new Vector3(x * ct - z * st, s.height, x * st + z * ct);
            return new ParticleSystem.Particle
            {
                position = pos,
                startSize = s.size,
                startColor = s.color,
                startLifetime = 1e6f,
                remainingLifetime = 1e6f,
                randomSeed = s.seed
            };
        }
    }
}
