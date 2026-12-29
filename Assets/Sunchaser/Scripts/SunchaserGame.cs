using UnityEngine;
using UnityEngine.InputSystem;

namespace Sunchaser
{
    /// <summary>
    /// Ride a sand ray toward a setting sun. The sun is the only timer: speed holds it up, dawdling lets it sink.
    /// </summary>
    public class SunchaserGame : MonoBehaviour
    {
        public enum Phase { Title, Riding, Dusk }

        [Header("Wired by the builder")]
        public Camera cam;
        public SunchaserTerrain terrain;
        public SunchaserAudio sound;
        public SunchaserHUD hud;
        public Mesh rayMesh, gateMesh, ribMesh;
        public Mesh[] monolithMeshes;
        public Material rayMaterial, stoneMaterial, dustMaterial, ribbonMaterial;
        public Texture2D detail;

        [Header("Difficulty")]
        [Tooltip("Daylight lost per second at the start. The whole day is 1.")] public float drain = 0.030f;
        [Tooltip("Extra loss per second for each sun gate crossed.")] public float drainPerGate = 0.005f;
        [Tooltip("Daylight won per second for each m/s above 32.")] public float speedGain = 0.0011f;

        public Phase State { get; private set; }
        public float Light { get; private set; } = 0.62f;
        public RayMotion Motion { get; } = new RayMotion();
        public SunchaserFlock Flock { get; private set; }
        public int Gates { get; private set; }
        public float Distance => _distance;

        const string BestKey = "Sunchaser.Best";

        readonly SunchaserAtmosphere _sky = new SunchaserAtmosphere();
        SunchaserWorld _world;
        Transform _ray;
        Renderer _rayRenderer;
        TrailRenderer[] _ribbons;
        ParticleSystem _spray, _motes, _wind;
        MaterialPropertyBlock _mpb;
        readonly Vector4[] _rays = new Vector4[40], _glows = new Vector4[40];

        Transform _elder;
        Renderer _elderRenderer;
        Vector3 _elderPos;
        float _elderPhase;

        Vector3 _heading = Vector3.forward, _camPos, _camLook;
        Quaternion _rayRot = Quaternion.identity;
        float _flapPhase, _flap, _tuck, _bank, _shake, _roll, _fov = 62f, _phaseTime, _camBlend = 1f;
        float _distance, _startZ, _sprayDebt, _night, _dawn, _steer, _bruised;
        int _woken, _combo, _themeGoal;
        bool _paused, _muted;

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
            Shader.SetGlobalTexture("_ScDetail", detail);
            Shader.SetGlobalVector("_ScElder", Vector4.zero);

            Motion.pos = Dunes.OnGround(0f, 0f);
            Flock = new SunchaserFlock(new GameObject("Flock").transform, rayMesh, rayMaterial, ribbonMaterial);
            _world = new SunchaserWorld(new GameObject("World").transform, monolithMeshes, gateMesh, ribMesh, stoneMaterial, Flock);

            (_ray, _rayRenderer) = NewRay("Rider");
            _ribbons = new[]
            {
                SunchaserFlock.AddTrail(_ray, new Vector3(0.93f, 0.05f, -0.42f), ribbonMaterial, 0.26f, 1.1f, 0.9f),
                SunchaserFlock.AddTrail(_ray, new Vector3(-0.93f, 0.05f, -0.42f), ribbonMaterial, 0.26f, 1.1f, 0.9f),
            };
            (_elder, _elderRenderer) = NewRay("Elder");
            _elder.gameObject.SetActive(false);

            for (int i = 0; i < 4; i++) Flock.Spawn(Dunes.OnGround((i % 2 == 0 ? -5f : 5f) - i, 4f + i * 3f), true);

            _spray = NewParticles("Spray", 3000, 9f, ParticleSystemRenderMode.Billboard, 0.7f);
            _motes = NewParticles("Motes", 800, -0.6f, ParticleSystemRenderMode.Billboard, 0f);
            _wind = NewParticles("Wind", 400, 0f, ParticleSystemRenderMode.Stretch, 0f);
            _wind.GetComponent<ParticleSystemRenderer>().cameraVelocityScale = 0.035f;

            hud.Build(cam);
            hud.Show(true, false, false, false);
            _camPos = Motion.pos + new Vector3(-12f, 7f, -14f);
            _camLook = Motion.pos;
        }

        (Transform, Renderer) NewRay(string name)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = rayMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = rayMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return (go.transform, r);
        }

        ParticleSystem NewParticles(string name, int max, float gravity, ParticleSystemRenderMode mode, float grow)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.playOnAwake = false;
            main.gravityModifier = gravity / 9.81f;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            if (grow > 0f)
            {
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f - grow, 1f, 1f));
                var drag = ps.limitVelocityOverLifetime;
                drag.enabled = true; drag.dampen = 0.04f; drag.limit = 2f;
            }
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dustMaterial;
            r.renderMode = mode;
            r.lengthScale = 1f;
            ps.Play();
            return ps;
        }

        void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            var mouse = Mouse.current;
            bool dive = (keys != null && keys.spaceKey.isPressed) || (mouse != null && mouse.leftButton.isPressed) || (pad != null && pad.buttonSouth.isPressed);
            bool pressed = (keys != null && keys.spaceKey.wasPressedThisFrame) || (mouse != null && mouse.leftButton.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            float steer = 0f;
            if (keys != null)
            {
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) steer -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) steer += 1f;
                if (keys.mKey.wasPressedThisFrame) _muted = !_muted;
            }
            if (pad != null && Mathf.Abs(pad.leftStick.x.ReadValue()) > 0.15f) steer = pad.leftStick.x.ReadValue();
            bool pauseKey = (keys != null && (keys.pKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame)) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (pauseKey && (State == Phase.Riding || _paused)) SetPaused(!_paused);
            sound.muted = _muted || _paused;
            if (_paused) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            _phaseTime += dt;

            if (State == Phase.Title)
            {
                dive = Motion.WantsDive();
                steer = Avoid();
                if (pressed) Begin();
            }
            else if (State == Phase.Dusk)
            {
                dive = false; steer = 0f;
                if (pressed && _phaseTime > 2.5f) Begin();
            }

            if (State == Phase.Dusk) Settle(dt); else Ride(dt, steer, dive);
            Daylight(dt);
            _world.Tick(dt, Motion.pos, Motion.yaw);
            if (State != Phase.Dusk) { WakeSleepers(); CrossGates(); }

            Vector3 flat = new Vector3(Motion.vel.x, 0f, Motion.vel.z);
            if (flat.sqrMagnitude > 0.05f) _heading = Vector3.Slerp(_heading, flat.normalized, 1f - Mathf.Exp(-5f * dt)).normalized;
            Pose(dt, dive);
            Flock.Tick(dt, Motion, _heading, State == Phase.Dusk, _night, _world.near, terrain);
            Elder(dt);
            Weather(dt);
            UploadRays();
            MoveCamera(dt);
            terrain.Follow(Motion.pos, new Vector3(_camPos.x, 0f, _camPos.z), dt);
            Sound(dive);

            hud.Show(State == Phase.Title, State == Phase.Riding, State == Phase.Dusk && _phaseTime > 1.8f, State == Phase.Riding && _phaseTime < 13f);
            hud.Tick(dt, _distance, Flock.Following, Motion.Speed);
        }

        void SetPaused(bool on)
        {
            _paused = on;
            Time.timeScale = on ? 0f : 1f;
            hud.Pause(on);
        }

        void OnDisable() => Time.timeScale = 1f;

        void Begin()
        {
            State = Phase.Riding;
            _phaseTime = 0f; _camBlend = 0f; _dawn = 1f; _bruised = 0f;
            _startZ = Motion.pos.z;
            _distance = 0f; _woken = 0; _combo = 0; Gates = 0;
            if (Motion.Speed < RayMotion.Cruise) Motion.vel = _heading * 6f;
            Motion.grounded = Motion.Altitude < 0.6f;
            sound.Bell(5, 0.35f); sound.Bell(7, 0.3f); sound.Bell(10, 0.3f, 2.5f);
        }

        float Avoid()
        {
            foreach (Vector4 p in _world.near)
            {
                Vector3 to = new Vector3(p.x, 0f, p.y) - new Vector3(Motion.pos.x, 0f, Motion.pos.z);
                float ahead = Vector3.Dot(to, _heading), side = to.x * _heading.z - to.z * _heading.x;
                if (ahead > 0f && ahead < 90f && Mathf.Abs(side) < p.w + 7f) return side > 0f ? -1f : 1f;
            }
            return 0f;
        }

        void Ride(float dt, float steer, bool dive)
        {
            _steer = Mathf.Lerp(_steer, steer, 1f - Mathf.Exp(-12f * dt));
            Vector3 from = Motion.pos;
            int n = Mathf.Max(1, Mathf.CeilToInt(dt * 120f));
            for (int i = 0; i < n; i++)
            {
                switch (Motion.Step(dt / n, _steer, dive))
                {
                    case RayEvent.Perfect:
                        _combo++;
                        if (State == Phase.Riding)
                        {
                            Light = Mathf.Min(1f, Light + 0.03f);
                            hud.Pop(_combo > 1 ? "smooth  ×" + _combo : "smooth");
                        }
                        Flock.pulse = 1f;
                        sound.Bell(5 + Mathf.Min(_combo, 9), 0.28f, 1.8f, 0.4f); sound.Bell(7 + Mathf.Min(_combo, 9), 0.2f, 2.2f, 0.3f);
                        Burst(26, 7f, 0.6f); Sparkle(Motion.pos, 22, 9f);
                        break;
                    case RayEvent.Land:
                        _combo = 0;
                        Burst(34, 8f, 0.8f); _shake = Mathf.Max(_shake, 0.25f);
                        break;
                    case RayEvent.Crash:
                        _combo = 0;
                        Burst(90, 13f, 1f); _shake = 0.8f;
                        sound.Bell(-6, 0.4f, 0.8f, 0.1f);
                        break;
                }
                HitStones();
            }
            _distance = Mathf.Max(_distance, Motion.pos.z - _startZ);

            if (Motion.grounded)
            {
                terrain.Stamp(from, Motion.pos, 0.85f, 1f);
                float carve = Mathf.Abs(Motion.bank) + (dive ? 0.45f : 0.1f);
                _sprayDebt += dt * Motion.Speed * (0.35f + 2.2f * carve);
                Vector3 right = new Vector3(_heading.z, 0f, -_heading.x);
                for (; _sprayDebt > 1f; _sprayDebt -= 1f)
                {
                    float side = Random.value < 0.5f + Motion.bank * -0.45f ? 1f : -1f;
                    Puff(Vector3.Lerp(from, Motion.pos, Random.value) + right * (side * Random.Range(0.4f, 1.7f)) - _heading * 0.8f,
                        Motion.vel * 0.22f + right * (side * Random.Range(1f, 5f)) + Vector3.up * Random.Range(1f, 3.5f + 3f * carve),
                        Random.Range(1.0f, 2.8f), Random.Range(0.4f, 1.1f), 0.12f + 0.16f * carve);
                }
            }
        }

        void HitStones()
        {
            foreach (Vector4 p in _world.near)
            {
                float dx = Motion.pos.x - p.x, dz = Motion.pos.z - p.y, min = p.w + 1.1f, d2 = dx * dx + dz * dz;
                if (d2 > min * min || Motion.pos.y > p.z) continue;
                Vector3 away = new Vector3(dx, 0f, dz).normalized;
                if (away == Vector3.zero) away = Vector3.back;
                Motion.pos += away * (min - Mathf.Sqrt(d2) + 0.05f);
                float into = -Vector3.Dot(Motion.vel, away);
                if (into <= 0f) continue;
                Motion.vel = (Motion.vel + away * (into * 1.25f)) * 0.7f;
                Vector3 fwd = new Vector3(Motion.vel.x, 0f, Mathf.Max(Motion.vel.z, 8f));
                Motion.vel = fwd.normalized * Mathf.Max(Motion.vel.magnitude, 12f);
                if (_phaseTime < _bruised) continue;    // one knock is one penalty, however long the scrape lasts
                _bruised = _phaseTime + 1.5f;
                _combo = 0; _shake = 1f;
                Burst(60, 11f, 0.9f);
                sound.Bell(-8, 0.5f, 0.7f, 0.1f);
                if (State != Phase.Riding) continue;
                Light -= 0.05f;
                if (Flock.Scatter(3) > 0) hud.Pop("scattered");
            }
        }

        void Settle(float dt)
        {
            Vector3 flat = new Vector3(Motion.vel.x, 0f, Motion.vel.z) * Mathf.Exp(-0.9f * dt);
            float alt = Mathf.Lerp(Motion.Altitude, 0.1f, 1f - Mathf.Exp(-1.6f * dt));
            Vector3 p = Motion.pos + flat * dt;
            Vector3 next = Dunes.OnGround(p.x, p.z, alt);
            if (alt < 0.5f) terrain.Stamp(Motion.pos, next, 0.85f, 1f);
            Motion.pos = next;
            Motion.vel = flat;
            Motion.bank = 0f;
            Motion.grounded = true;
        }

        void Daylight(float dt)
        {
            if (State == Phase.Riding)
            {
                if (_dawn > 0f)
                {
                    _dawn -= dt / 3f;
                    Light = Mathf.Lerp(Light, 0.85f, 1f - Mathf.Exp(-2f * dt));
                }
                else
                {
                    float grace = Mathf.InverseLerp(5f, 12f, _phaseTime);
                    float loss = Mathf.Min(drain + drainPerGate * Gates, 0.08f) * grace;
                    Light = Mathf.Min(1f, Light + ((Motion.Speed - 32f) * speedGain * (Motion.Speed < 32f ? grace : 1f) - loss) * dt);
                    if (Light <= 0f) Sunset();
                }
            }
            else if (State == Phase.Title) Light = Mathf.Lerp(Light, 0.62f, dt);

            _night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.22f, Light));
            _sky.theme = Mathf.MoveTowards(_sky.theme, _themeGoal, dt * 0.35f);
            _sky.aurora = Mathf.MoveTowards(_sky.aurora, State == Phase.Dusk ? Mathf.Clamp(0.45f + Flock.Following * 0.035f, 0f, 1.3f) : 0f, dt * 0.25f);
            _sky.Apply(Light);
        }

        void Sunset()
        {
            Light = 0f;
            State = Phase.Dusk;
            _phaseTime = 0f; _camBlend = 0f;
            float best = PlayerPrefs.GetFloat(BestKey, 0f);
            bool record = _distance > best;
            if (record) { best = _distance; PlayerPrefs.SetFloat(BestKey, best); PlayerPrefs.Save(); }
            hud.End(_distance, _woken, best, record);
            sound.Bell(5, 0.3f, 3f); sound.Bell(2, 0.3f, 4f); sound.Bell(0, 0.35f, 5f);
        }

        void WakeSleepers()
        {
            float reach = 9f + Flock.Following * 0.12f;
            if (Motion.Altitude > 16f) return;
            for (int i = Flock.rays.Count - 1; i >= 0; i--)
            {
                FlockRay r = Flock.rays[i];
                if (r.state != FlockRay.State.Asleep) continue;
                float dx = r.pos.x - Motion.pos.x, dz = r.pos.z - Motion.pos.z;
                if (dx * dx + dz * dz > reach * reach) continue;
                Sparkle(r.pos, 18, 6f);
                for (int k = 0; k < 8; k++) Puff(r.pos, Random.insideUnitSphere * 5f + Vector3.up * 3f, 1.4f, 1.1f, 0.4f);
                if (Flock.Following >= SunchaserFlock.MaxFollowing) { r.state = FlockRay.State.Lost; r.age = 0f; }
                else Flock.Wake(r);
                sound.Bell(5 + _woken % 8, 0.24f, 1.5f, 0.7f);
                if (State != Phase.Riding) continue;
                _woken++;
                Light = Mathf.Min(1f, Light + 0.025f);
            }
        }

        void CrossGates()
        {
            foreach (SunchaserWorld.Gate g in _world.gates)
            {
                if (g.passed || Motion.pos.z < g.pos.z) continue;
                g.passed = true;
                if (Mathf.Abs(Motion.pos.x - g.pos.x) > SunchaserWorld.GateRadius || Motion.pos.y > g.pos.y + SunchaserWorld.GateRadius * 1.1f) { g.glow = -20f; continue; }
                _themeGoal++;
                sound.key = _themeGoal & 3;
                for (int i = 0; i < 6; i++) sound.Bell(4 + i * 2, 0.2f, 2.5f, 0.5f);
                Flock.pulse = 1f;
                Sparkle(Motion.pos, 70, 18f);
                if (State == Phase.Riding)
                {
                    Gates++;
                    Light = Mathf.Min(1f, Light + 0.16f);
                    hud.Pop("sun gate");
                }
                if (_themeGoal % 2 == 1) CallElder();
            }
        }

        void CallElder()
        {
            _elder.gameObject.SetActive(true);
            _elderPos = Motion.pos + new Vector3(Random.value < 0.5f ? -34f : 34f, 85f, -260f);
            sound.ElderSong();
        }

        void Elder(float dt)
        {
            if (!_elder.gameObject.activeSelf) return;
            _elderPos.z += (Mathf.Max(Motion.Speed, 30f) + 30f) * dt;
            float want = Mathf.Max(Dunes.Height(_elderPos.x, _elderPos.z), Motion.pos.y - 10f) + 62f;
            _elderPos.y = Mathf.Lerp(_elderPos.y, want, dt * 0.6f);
            _elderPhase += dt * 1.1f;
            const float half = 40f;
            _elder.SetPositionAndRotation(_elderPos, Quaternion.Euler(Mathf.Sin(_elderPhase - 0.6f) * 3f, 0f, Mathf.Sin(_elderPhase * 0.4f) * 5f));
            _elder.localScale = Vector3.one * half;
            _mpb.SetVector("_Anim", new Vector4(_elderPhase, 0.20f, 0f, 0f));
            _mpb.SetVector("_Skin", new Vector4(0.9f + 1.2f * _night, 1f, 0f, 1f));
            _elderRenderer.SetPropertyBlock(_mpb);
            bool gone = _elderPos.z > Motion.pos.z + 1900f;
            Shader.SetGlobalVector("_ScElder", gone ? Vector4.zero : new Vector4(_elderPos.x, _elderPos.y, _elderPos.z, half));
            if (gone) _elder.gameObject.SetActive(false);
        }

        void Pose(float dt, bool dive)
        {
            float air = Mathf.Clamp01(Motion.Altitude / 3f);
            Vector3 up = Vector3.Slerp(Dunes.Normal(Motion.pos.x, Motion.pos.z), Vector3.up, air);
            Vector3 fwd = Motion.vel.sqrMagnitude > 0.5f ? Motion.vel.normalized : Vector3.ProjectOnPlane(_heading, up).normalized;
            _bank = Mathf.Lerp(_bank, Motion.bank, 1f - Mathf.Exp(-8f * dt));
            Quaternion goal = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(0f, 0f, -_bank * 38f);
            _rayRot = Quaternion.Slerp(_rayRot, goal, 1f - Mathf.Exp(-14f * dt));
            _tuck = Mathf.Lerp(_tuck, dive && State != Phase.Dusk ? 1f : 0f, 1f - Mathf.Exp(-9f * dt));
            _flap = Mathf.Lerp(_flap, State == Phase.Dusk ? 0.05f : (0.07f + 0.30f * air) * (1f - _tuck * 0.85f), 1f - Mathf.Exp(-5f * dt));
            _flapPhase += dt * (3.2f + 4.5f * air * (1f - _tuck));
            _ray.SetPositionAndRotation(Motion.pos + up * 0.42f, _rayRot);
            _ray.localScale = Vector3.one * 2.3f;
            _mpb.SetVector("_Anim", new Vector4(_flapPhase, _flap, _tuck, _bank * 0.6f));
            _mpb.SetVector("_Skin", new Vector4(1.15f + Flock.pulse * 1.2f + _night, 1f, 0f, 0f));
            _rayRenderer.SetPropertyBlock(_mpb);
            for (int i = 0; i < 2; i++)
            {
                // Same bend the Ray shader applies, so each ribbon stays on its wingtip.
                const float w = 0.97f;
                float side = i == 0 ? 1f : -1f;
                float y = Mathf.Sin(_flapPhase - w * 2.3f - 0.5f) * _flap - _tuck * 0.10f - _bank * 0.6f * side * 0.22f + 0.10f;
                _ribbons[i].transform.localPosition = new Vector3(side * w * (1f - _tuck * 0.30f * w), y, -0.36f - _tuck * 0.62f * w * w);
                _ribbons[i].widthMultiplier = 0.10f + 0.26f * Mathf.InverseLerp(25f, 80f, Motion.Speed);
            }
        }

        void Puff(Vector3 pos, Vector3 vel, float size, float life, float alpha)
        {
            _spray.Emit(new ParticleSystem.EmitParams
            {
                position = pos + Vector3.up * 0.15f, velocity = vel, startSize = size, startLifetime = life,
                rotation = Random.value * 360f, startColor = new Color(0f, Random.value, 0f, alpha),
            }, 1);
        }

        void Burst(int n, float force, float alpha)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Puff(Motion.pos + dir * 0.8f, Motion.vel * 0.45f + dir * (force * Random.Range(0.5f, 1f)) + Vector3.up * (force * Random.Range(0.15f, 0.8f)),
                    Random.Range(1.6f, 4.2f), Random.Range(0.6f, 1.5f), 0.30f * alpha);
            }
        }

        void Sparkle(Vector3 pos, int n, float force)
        {
            for (int i = 0; i < n; i++)
                _motes.Emit(new ParticleSystem.EmitParams
                {
                    position = pos + Random.insideUnitSphere, velocity = Motion.vel * 0.8f + Random.insideUnitSphere * force + Vector3.up * 3f,
                    startSize = Random.Range(0.10f, 0.34f), startLifetime = Random.Range(0.7f, 1.9f), startColor = new Color(1f, 0f, Random.value < 0.75f ? 1f : 0f, 1f),
                }, 1);
        }

        void Weather(float dt)
        {
            // Grains drifting in the air; the camera's own speed stretches them into streaks.
            Vector3 fwd = cam.transform.forward;
            for (int i = 0; i < 3; i++)
                _wind.Emit(new ParticleSystem.EmitParams
                {
                    position = _camPos + fwd * Random.Range(15f, 60f) + Random.insideUnitSphere * 22f, velocity = new Vector3(3f, 0.3f, 0f),
                    startSize = Random.Range(0.03f, 0.075f), startLifetime = 1.6f, startColor = new Color(1f, 0f, _night, 0.55f),
                }, 1);
            // Sand smoking off the ridges ahead.
            for (int i = 0; i < 14; i++)
            {
                float x = Motion.pos.x + Random.Range(-110f, 110f), z = Motion.pos.z + Random.Range(5f, 190f);
                float y = Dunes.Height(x, z, out float crest);
                if (crest < 0.8f) continue;
                Puff(new Vector3(x, y, z), new Vector3(Random.Range(4f, 9f), Random.Range(1f, 3f), Random.Range(0f, 3f)), Random.Range(3f, 7f), Random.Range(1.2f, 2.4f), 0.10f);
            }
        }

        void UploadRays()
        {
            float strength = 0.10f + 0.62f * _night + Flock.pulse * 0.2f;
            _rays[0] = Vec(_ray.position, 2.0f);
            _glows[0] = new Vector4(strength * 1.5f, 0, 0, 0);
            int n = 1;
            foreach (FlockRay r in Flock.rays)
            {
                if (n == _rays.Length) break;
                Vector3 d = r.pos - _camPos;
                if (d.sqrMagnitude > 160f * 160f) continue;
                _rays[n] = Vec(r.pos + Vector3.up * 0.3f, r.size * 0.9f);
                _glows[n++] = new Vector4(strength * r.glow * 0.8f, 0, 0, 0);
            }
            Shader.SetGlobalVectorArray("_ScRays", _rays);
            Shader.SetGlobalVectorArray("_ScRayGlow", _glows);
            Shader.SetGlobalInt("_ScRayCount", n);
        }

        static Vector4 Vec(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);

        void MoveCamera(float dt)
        {
            Vector3 p = _ray.position, right = new Vector3(_heading.z, 0f, -_heading.x);
            float fast = Mathf.InverseLerp(25f, 95f, Motion.Speed), alt = Mathf.Min(Motion.Altitude, 40f);
            Vector3 want, look;
            float fov, stiff = 9f;
            if (State == Phase.Title)
            {
                float a = Mathf.Sin(_phaseTime * 0.13f) * 0.75f;
                want = p - (_heading * Mathf.Cos(a) + right * Mathf.Sin(a)) * 15f + Vector3.up * (4.2f + 1.2f * Mathf.Sin(_phaseTime * 0.21f));
                look = p + _heading * 18f + Vector3.up * 3.6f;
                fov = 58f; stiff = 4f;
            }
            else if (State == Phase.Dusk)
            {
                float a = Mathf.Sin(_phaseTime * 0.07f) * 0.5f;
                want = p + new Vector3(-Mathf.Sin(a) * 19f, 5.5f, -Mathf.Cos(a) * 19f);
                look = p + new Vector3(0f, 6.5f, 6f);
                fov = 62f; stiff = 1.2f;
            }
            else
            {
                want = p - _heading * (9.2f - 1.2f * fast) + Vector3.up * (3.7f + alt * 0.06f) + right * (_bank * -0.9f);
                look = p + _heading * 16f + Vector3.up * (1.6f - alt * 0.22f);
                fov = Mathf.Lerp(60f, 86f, fast);
            }
            _camBlend = Mathf.MoveTowards(_camBlend, 1f, dt / 1.6f);
            float k = 1f - Mathf.Exp(-stiff * Mathf.Lerp(0.25f, 1f, _camBlend) * dt);
            // Carry the camera with the rider, then ease the remaining offset, so speed never drags it behind.
            _camPos += Motion.vel * dt; _camLook += Motion.vel * dt;
            _camPos = Vector3.Lerp(_camPos, want, k);
            _camLook = Vector3.Lerp(_camLook, look, k);
            _camPos.y = Mathf.Max(_camPos.y, Dunes.Height(_camPos.x, _camPos.z) + 1.4f);

            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.6f);
            float t = Time.time * 22f, s = _shake * _shake * 0.6f + fast * 0.012f;
            Vector3 jitter = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (s * 2f);
            _roll = Mathf.Lerp(_roll, State == Phase.Riding ? -_bank * 9f : 0f, 1f - Mathf.Exp(-5f * dt));
            _fov = Mathf.Lerp(_fov, fov, 1f - Mathf.Exp(-3f * dt));
            Quaternion rot = Quaternion.LookRotation(_camLook - _camPos) * Quaternion.Euler(0f, 0f, _roll);
            cam.transform.SetPositionAndRotation(_camPos + rot * jitter, rot);
            cam.fieldOfView = _fov;
        }

        void Sound(bool dive)
        {
            sound.speed01 = State == Phase.Dusk ? 0f : Mathf.InverseLerp(22f, 85f, Motion.Speed);
            sound.light01 = Light;
            sound.ground01 = Motion.grounded && State != Phase.Dusk ? (dive ? 1f : 0.6f) : 0f;
            sound.air01 = Mathf.Clamp01(Motion.Altitude / 12f);
        }
    }
}
