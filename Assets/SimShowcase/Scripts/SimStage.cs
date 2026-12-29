using UnityEngine;
using UnityEngine.InputSystem;

namespace SimShowcase
{
    /// <summary>
    /// Runs one GPU simulation at a time and lets you play with it. Each one
    /// draws into a texture shown on a quad that covers the view.
    /// Move: stir. Hold left: gather. Let go: blast. 1-9, 0, -, Tab: change simulation. Space: next chapter, in the ones that have them. R: restart it.
    /// Right-drag and scroll: orbit and zoom the 3D ones. T: auto tour. H: hide the text.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SimStage : MonoBehaviour
    {
        public ComputeShader particles, fluid, slime, reaction, tank, genesis, fire, deep, civ, kardashev, horizon;
        public Material particleMaterial, tankMaterial, genesisMaterial, fireMaterial, deepMaterial, civMaterial, kardashevMaterial;
        public Renderer screen;
        public bool tour = true;
        public float secondsPerSim = 70f;

        public const int SimCount = 11;
        const float FadeSeconds = 0.6f, ScreenDistance = 5f, SimAspect = 16f / 9f;

        static readonly int TexId = Shader.PropertyToID("_Tex"), ModeId = Shader.PropertyToID("_Mode"), FadeId = Shader.PropertyToID("_Fade");

        public int Current { get; private set; } = -1;
        public Sim Active { get; private set; }

        Camera _cam;
        Material _mat;
        MaterialPropertyBlock _block;
        float _yaw = 20f, _pitch, _distance, _age, _fade, _fps = 60f;
        int _next = -1;
        bool _held, _hud = true;
        Vector2 _uv = new Vector2(0.5f, 0.5f);

        void Start()
        {
            if (!SystemInfo.supportsComputeShaders)
            {
                Debug.LogError("[Sims] This graphics device has no compute shader support.");
                enabled = false;
                return;
            }
            Select(5);                     // the world makes the best entrance
        }

        void OnDestroy() => Release();

        /// <summary>Start a simulation from scratch, freeing the one before it.</summary>
        public void Select(int index)
        {
            Release();
            _cam = GetComponent<Camera>();
            _block ??= new MaterialPropertyBlock();
            Current = (index % SimCount + SimCount) % SimCount;
            switch (Current)
            {
                case 0:
                    _mat = new Material(particleMaterial) { hideFlags = HideFlags.HideAndDontSave };   // the asset stays untouched
                    Active = new ParticleSim(particles, _mat);
                    break;
                case 1: Active = new FluidSim(fluid); break;
                case 2: Active = new SlimeSim(slime); break;
                case 3: Active = new ReactionSim(reaction); break;
                case 4:
                    _mat = new Material(tankMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new TankSim(tank, _mat);
                    break;
                case 5:
                    _mat = new Material(genesisMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new GenesisSim(genesis, _mat);
                    break;
                case 6:
                    _mat = new Material(fireMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new FireSim(fire, _mat);
                    break;
                case 7:
                    _mat = new Material(deepMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new DeepSim(deep, _mat);
                    break;
                case 8:
                    _mat = new Material(civMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new CivSim(civ, _mat);
                    break;
                case 9:
                    _mat = new Material(kardashevMaterial) { hideFlags = HideFlags.HideAndDontSave };
                    Active = new KardashevSim(kardashev, _mat);
                    break;
                default: Active = new HorizonSim(horizon); break;
            }
            screen.enabled = true;
            _age = 0f;
            (_pitch, _distance) = (Active.View.x, Active.View.y);
        }

        public void Release()
        {
            Active?.Dispose();
            Active = null;
            if (_mat == null) return;
            if (Application.isPlaying) Destroy(_mat);
            else DestroyImmediate(_mat);
        }

        void Update()
        {
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.05f);
            Keys();

            _age += Time.deltaTime;
            if (tour && _next < 0 && _age > (Active.Stay > 0f ? Active.Stay : secondsPerSim)) _next = Current + 1;
            _fade = Mathf.MoveTowards(_fade, _next < 0 ? 1f : 0f, Time.deltaTime / FadeSeconds);
            if (_next >= 0 && _fade <= 0f) { Select(_next); _next = -1; }

            var mouse = Mouse.current;
            Vector2 uv = _uv;
            bool hold = false;
            if (mouse != null)
            {
                uv = ToSim(mouse.position.ReadValue() / new Vector2(Screen.width, Screen.height));
                hold = mouse.leftButton.isPressed;
                if (mouse.rightButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    _yaw += d.x * 0.2f;
                    _pitch = Mathf.Clamp(_pitch - d.y * 0.2f, -80f, 80f);
                }
                _distance = Mathf.Clamp(_distance * (1f - Mathf.Clamp(mouse.scroll.ReadValue().y / 120f, -1f, 1f) * 0.08f), 3f, 25f);
            }
            _yaw += Time.deltaTime * Active.Drift;
            Tick(Mathf.Min(Time.deltaTime, 1f / 30f), uv, hold, _fade, Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame);
        }

        /// <summary>Advance and draw one step. Update calls this with the mouse, the capture tool with a script.</summary>
        public void Tick(float dt, Vector2 uv, bool hold, float fade, bool next = false)
        {
            if (Active == null) return;
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = transform.rotation * new Vector3(0f, 0f, -_distance);

            Vector2 size = ScreenSize();
            float fov = 2f * Mathf.Atan(size.y * 0.5f / ScreenDistance) * Mathf.Rad2Deg;
            var input = new SimInput
            {
                view = _cam.worldToCameraMatrix, proj = Matrix4x4.Perspective(fov, SimAspect, 0.1f, 100f), focus = _distance,
                dt = dt, uv = uv, delta = uv - _uv, hold = hold, burst = _held && !hold, next = next,
                ray = _cam.ViewportPointToRay(ToView(uv)),
            };
            _uv = uv;
            _held = hold;
            Active.Step(input);

            screen.transform.localPosition = new Vector3(0f, 0f, ScreenDistance);
            screen.transform.localScale = new Vector3(size.x, size.y, 1f);
            _block.SetTexture(TexId, Active.Output);
            _block.SetFloat(ModeId, Active.DisplayMode);
            _block.SetFloat(FadeId, fade);
            screen.SetPropertyBlock(_block);
        }

        // The quad keeps the simulation's shape and grows until it covers the view, so odd window
        // shapes crop it. These map between the window and the simulation.
        Vector2 ViewSize()
        {
            float h = 2f * ScreenDistance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Vector2(h * _cam.aspect, h);
        }

        Vector2 ScreenSize()
        {
            Vector2 v = ViewSize();
            float h = Mathf.Max(v.y, v.x / SimAspect);
            return new Vector2(h * SimAspect, h);
        }

        Vector2 ToSim(Vector2 view) => (view - Vector2.one * 0.5f) * ViewSize() / ScreenSize() + Vector2.one * 0.5f;
        Vector2 ToView(Vector2 uv) => (uv - Vector2.one * 0.5f) * ScreenSize() / ViewSize() + Vector2.one * 0.5f;

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            for (int i = 0; i < 10; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) _next = i;
            if (kb.minusKey.wasPressedThisFrame) _next = 10;
            if (kb.tabKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) _next = Current + 1;
            if (kb.leftArrowKey.wasPressedThisFrame) _next = Current - 1 + SimCount;
            if (kb.rKey.wasPressedThisFrame) _next = Current;
            if (kb.tKey.wasPressedThisFrame) { tour = !tour; _age = 0f; }
            if (kb.hKey.wasPressedThisFrame) _hud = !_hud;
        }

        GUIStyle _title, _sub, _body;

        void OnGUI()
        {
            if (!_hud || Active == null) return;
            _title ??= new GUIStyle { fontSize = 34, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sub ??= new GUIStyle { fontSize = 16, fontStyle = FontStyle.Italic, normal = { textColor = new Color(0.8f, 0.85f, 1f) } };
            _body ??= new GUIStyle { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.85f, 0.87f, 0.95f) } };
            float s = Mathf.Max(1f, Screen.height / 1080f), h = Screen.height / s;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GUI.Label(new Rect(28, 22, 900, 44), Active.title, _title);
            GUI.Label(new Rect(28, 64, 900, 24), Active.subtitle, _sub);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(12f - _age));       // the explanation bows out
            GUI.Label(new Rect(28, 94, 480, 120), Active.notes, _body);
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.Label(new Rect(28, h - 34, 1200, 24),
                $"Move: stir   Hold: gather   Let go: blast   1-9, 0, -, Tab: simulation   Space: next chapter   R: restart   Right-drag, scroll: orbit   T: tour ({(tour ? "on" : "off")})   H: hide   {_fps:0} fps", _body);
            GUI.color = Color.white;
        }
    }
}
