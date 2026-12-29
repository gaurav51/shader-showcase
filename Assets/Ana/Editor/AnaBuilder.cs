using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ana.EditorTools
{
    /// <summary>Makes the materials, the post-processing profile and the scene. Nothing is imported.</summary>
    public static class AnaBuilder
    {
        const string Gen = "Assets/Ana/Generated/"; public const string ScenePath = "Assets/Scenes/Ana.unity";

        [MenuItem("Tools/Ana/Build Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(AnaAudio)) { tag = "MainCamera" };
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = 0.1f; cam.farClipPlane = 10f;
            var extra = camGo.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true; extra.renderShadows = false;
            extra.requiresColorOption = CameraOverrideOption.Off; extra.requiresDepthOption = CameraOverrideOption.Off;

            new GameObject("Post", typeof(Volume)).GetComponent<Volume>().sharedProfile = Profile();
            var game = new GameObject("Game").AddComponent<AnaGame>();
            game.cam = cam; game.sound = camGo.GetComponent<AnaAudio>();
            game.hud = new GameObject("HUD").AddComponent<AnaHUD>();
            game.trace = Mat("Trace", "Hidden/Ana/Trace"); game.view = Mat("View", "Hidden/Ana/View");
            RenderSettings.skybox = null; RenderSettings.fog = false;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ana] built " + ScenePath);
        }

        static Material Mat(string name, string shader)
        {
            string path = Gen + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        static VolumeProfile Profile()
        {
            string path = Gen + "Post.asset"; AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true); bloom.threshold.value = 1.05f; bloom.intensity.value = 0.5f; bloom.scatter.value = 0.7f;
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var grade = p.Add<ColorAdjustments>(true); grade.postExposure.value = 0.25f; grade.contrast.value = 8f; grade.saturation.value = 12f; grade.colorFilter.value = Color.white; grade.hueShift.value = 0f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.24f; vig.smoothness.value = 0.6f; vig.color.value = Color.black;
            foreach (VolumeComponent c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            return p;
        }

        /// <summary>Checks the parts that would break the walk silently: the polytopes, and that every puzzle can and must be solved through ana.</summary>
        [MenuItem("Tools/Ana/Self Check")]
        public static void SelfCheck()
        {
            void Must(bool ok, string what) { if (!ok) throw new System.Exception("Ana self-check failed: " + what); }
            Object.DestroyImmediate(AnaWorld.MakeNoise());
            int total = AnaWorld.MakeNormals().Length;
            int[] counts = { 5, 4, 1, 5, 17, 54 };
            for (int i = 0; i < 6; i++) Must((int)AnaWorld.PolytopeInfo[i].y == counts[i], $"polytope {i} has {AnaWorld.PolytopeInfo[i].y} cell directions, expected {counts[i]}");
            Must(total <= 96, "too many normals for the shader array");

            Vector3 v = AnaWorld.Vault, t = AnaWorld.Tower, b = AnaWorld.Bridge, l = AnaWorld.Lake;
            for (int a = 0; a < 360; a += 5)
            {
                Vector3 o = Quaternion.Euler(0, a, 0) * Vector3.forward;
                bool wall = false; for (float r = 14f; r > 0f; r -= 0.25f) wall |= AnaWorld.InWall(v + o * r, AnaWorld.Floor(v + o * r));
                Must(wall, $"the dome is open at {a} degrees");
                bool water = false; for (float r = 80f; r > 0f; r -= 0.5f) water |= AnaWorld.Floor(l + o * r) < -0.9f;
                Must(water, $"the island can be reached on foot at {a} degrees");
                Must(AnaWorld.Floor(t + o * 6.5f) - AnaWorld.Floor(t + o * 8f) > 20f, $"the tower can be climbed at {a} degrees");
            }
            for (float w = -4f; w < 14f; w += 0.25f) Must(!AnaWorld.InWall(v + Vector3.up * w, 3f), "the dome's centre is blocked along ana");
            void Walkable(Vector3 from, Vector3 to, string what)
            {
                float y = AnaWorld.Floor(from); int n = Mathf.CeilToInt((to - from).magnitude / 0.25f);
                for (int i = 1; i <= n; i++) { float f = AnaWorld.Floor(Vector3.Lerp(from, to, i / (float)n)); Must(f - y < 0.55f && f > -0.9f, $"{what} is blocked at {i * 0.25f} m"); y = f; }
            }
            Walkable(t + Vector3.up * 76f, t, "the tower's slope");
            Walkable(b - Vector3.up * 42f, l, "the bridge");
            Debug.Log("[Ana] self-check passed");
        }
    }
}
