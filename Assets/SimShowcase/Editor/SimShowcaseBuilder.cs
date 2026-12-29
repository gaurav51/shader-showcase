using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SimShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Living Simulations" scene and renders its screenshots.
    /// Menu: Tools > Living Simulations
    /// </summary>
    public static class SimShowcaseBuilder
    {
        const string Root = "Assets/SimShowcase", Gen = Root + "/Generated";
        public const string ScenePath = "Assets/Scenes/LivingSimulations.unity";

        [MenuItem("Tools/Living Simulations/Build Scene")]
        static void BuildFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        [MenuItem("Tools/Living Simulations/Open Scene")]
        static void OpenFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }

        [MenuItem("Tools/Living Simulations/Capture Screenshots")]
        static void CaptureFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Capture(); }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Root, "Generated");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;

            var go = new GameObject("Simulation Stage") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.004f, 0.005f, 0.012f);
            cam.allowHDR = true;
            go.AddComponent<AudioListener>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Screen";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 5f);
            var screen = quad.GetComponent<MeshRenderer>();
            screen.sharedMaterial = Mat("SimShowcase/Display", "SimDisplay");
            screen.shadowCastingMode = ShadowCastingMode.Off;
            screen.enabled = false;

            var stage = go.AddComponent<SimStage>();
            stage.screen = screen;
            stage.particleMaterial = Mat("SimShowcase/Particles", "SimParticles");
            stage.particles = Compute("SimParticles");
            stage.fluid = Compute("SimFluid");
            stage.slime = Compute("SimSlime");
            stage.reaction = Compute("SimReaction");
            stage.fire = Compute("Fire");
            stage.fireMaterial = Mat("SimShowcase/FireTrace", "FireTrace");
            stage.deep = Compute("Deep");
            stage.deepMaterial = Mat("SimShowcase/Deep", "Deep");
            stage.civ = Compute("Civ");
            stage.civMaterial = Mat("SimShowcase/Civ", "Civ");
            stage.kardashev = Compute("Kardashev");
            stage.kardashevMaterial = Mat("SimShowcase/Kardashev", "Kardashev");
            stage.horizon = Compute("Horizon");
            stage.genesis = Compute("Genesis");
            stage.genesisMaterial = Mat("SimShowcase/GenesisTrace", "GenesisTrace");
            stage.tank = Compute("Tank");
            stage.tankMaterial = Mat("SimShowcase/TankTrace", "TankTrace");

            var volume = new GameObject("Post FX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sims] Built {ScenePath}");
        }

        static ComputeShader Compute(string name)
        {
            var cs = AssetDatabase.LoadAssetAtPath<ComputeShader>($"{Root}/Shaders/{name}.compute");
            if (cs == null) throw new FileNotFoundException($"[Sims] Missing compute shader {name}");
            return cs;
        }

        static Material Mat(string shader, string name)
        {
            string path = $"{Gen}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static VolumeProfile Profile()
        {
            string path = $"{Gen}/SimPostFX.asset";
            var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (old != null) return old;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.8f);
            bloom.intensity.Override(0.75f);
            bloom.scatter.Override(0.7f);
            bloom.highQualityFiltering.Override(true);
            p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.5f);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            AssetDatabase.SaveAssets();
            return p;
        }

        // simulation, seconds to run before the shot, file name
        static readonly (int sim, float seconds, string name)[] Shots =
        {
            (0, 9f, "sparks-galaxy"), (0, 20f, "sparks-star"), (0, 31f, "sparks-knot"),
            (0, 42f, "sparks-dna"), (0, 53f, "sparks-calabi-yau"), (0, 64f, "sparks-attractor"),
            (1, 14f, "living-ink"), (2, 16f, "slime-minds"), (3, 24f, "turing-metal"),
            (4, 2.6f, "tank-dam-break"), (4, 7f, "tank-first-waves"), (4, 14f, "tank-rough-sea"), (4, 29f, "tank-maelstrom"), (4, 46f, "tank-no-gravity"), (4, 62f, "tank-fountain"),
            (5, 12f, "genesis-birth"), (5, 26f, "genesis-dusk"), (5, 43f, "genesis-cities"), (5, 50f, "genesis-eruption"), (5, 72f, "genesis-ice-age"), (5, 91f, "genesis-storm"),
            (6, 9f, "fire-pyre"), (6, 17.3f, "fire-fireball"), (6, 38f, "fire-tornado"), (6, 56f, "fire-painted-smoke"),
            (7, 6f, "deep-reef"), (7, 14f, "deep-streams"), (7, 38f, "deep-bait-ball"), (7, 45f, "deep-hunt"), (7, 56f, "deep-living-light"),
            (8, 7f, "civ-first-fire"), (8, 21f, "civ-first-cities"), (8, 39f, "civ-stone-and-sail"), (8, 49.5f, "civ-steam"), (8, 62f, "civ-electric"),
            (8, 69f, "civ-skyline"), (8, 87f, "civ-starward"), (8, 93f, "civ-elevator"), (8, 114f, "civ-the-quiet"),
            (9, 3f, "kardashev-young-world"), (9, 9f, "kardashev-cities"), (9, 23f, "kardashev-type-1"), (9, 37f, "kardashev-swarm"), (9, 47f, "kardashev-type-2"), (9, 53f, "kardashev-exodus"),
            (9, 61f, "kardashev-galaxy"), (9, 69f, "kardashev-type-3"), (9, 87f, "kardashev-web"), (9, 94f, "kardashev-type-4"), (9, 102f, "kardashev-beyond"),
            (10, 16f, "horizon-star"), (10, 22.5f, "horizon-torn-apart"), (10, 48f, "horizon-feast"), (10, 68f, "horizon-dance"), (10, 71.5f, "horizon-merger"),
            (10, 80.5f, "horizon-fall"), (10, 85.5f, "horizon-inside"), (10, 97f, "horizon-white-hole"),
        };

        /// <summary>Runs each simulation with a scripted pointer and saves Screenshots/sim-*.png and an overview.</summary>
        public static void Capture()
        {
            const int w = 1920, h = 1080, tw = 640, th = 360;
            int rows = (Shots.Length + 2) / 3;
            const float dt = 1f / 30f;
            EditorSceneManager.OpenScene(ScenePath);
            var stage = Object.FindFirstObjectByType<SimStage>();
            var cam = stage.GetComponent<Camera>();
            var rt = new RenderTexture(w, h, 24, GraphicsFormat.R8G8B8A8_SRGB);
            var small = new RenderTexture(tw, th, 0, GraphicsFormat.R8G8B8A8_SRGB);
            var overview = new Texture2D(tw * 3, th * rows, TextureFormat.RGB24, false);
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            float t = 0f;
            for (int i = 0; i < Shots.Length; i++)
            {
                if (stage.Current != Shots[i].sim || stage.Active == null) { stage.Select(Shots[i].sim); t = 0f; }
                for (; t < Shots[i].seconds; t += dt)
                    stage.Tick(dt, new Vector2(0.5f + 0.3f * Mathf.Sin(t * 0.9f), 0.5f + 0.3f * Mathf.Cos(t * 1.3f)), false, 1f);
                cam.Render();

                RenderTexture.active = rt;
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                File.WriteAllBytes($"Screenshots/sim-{Shots[i].name}.png", shot.EncodeToPNG());
                Graphics.Blit(rt, small);
                RenderTexture.active = small;
                overview.ReadPixels(new Rect(0, 0, tw, th), i % 3 * tw, (rows - 1 - i / 3) * th);
                RenderTexture.active = null;
            }
            File.WriteAllBytes("Screenshots/sim-overview.png", overview.EncodeToPNG());
            stage.Release();
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(small);
            Object.DestroyImmediate(overview);
            Object.DestroyImmediate(shot);
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[Sims] Captured Screenshots/sim-*.png");
        }

        public static void BuildAndCapture() { Build(); Capture(); }
    }
}
