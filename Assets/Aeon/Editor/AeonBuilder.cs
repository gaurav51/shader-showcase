using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aeon.EditorTools
{
    /// <summary>Makes the materials, the post-processing profile and the scene. Nothing is imported.</summary>
    public static class AeonBuilder
    {
        const string Gen = "Assets/Aeon/Generated/"; public const string ScenePath = "Assets/Scenes/Aeon.unity";

        [MenuItem("Tools/Aeon/Build Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(AeonAudio)) { tag = "MainCamera" };
            var cam = camGo.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.Skybox; cam.fieldOfView = 38f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 90f; cam.transform.position = new Vector3(0, 16, -28); cam.transform.LookAt(Vector3.zero);
            var extra = camGo.AddComponent<UniversalAdditionalCameraData>(); extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; extra.antialiasingQuality = AntialiasingQuality.High;
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(30, 150, 0);
            new GameObject("Post", typeof(Volume)).GetComponent<Volume>().sharedProfile = Profile();
            var game = new GameObject("Game").AddComponent<AeonGame>(); game.cam = cam; game.sun = sun; game.sound = camGo.GetComponent<AeonAudio>(); game.hud = new GameObject("HUD").AddComponent<AeonHUD>();
            game.ground = Mat("Ground", "Aeon/Land", 0); game.sea = Mat("Sea", "Aeon/Land", 1); game.side = Mat("Side", "Aeon/Land", 2); game.thing = Mat("Thing", "Aeon/Thing", -1); game.glow = Mat("Glow", "Aeon/Glow", -1);
            RenderSettings.skybox = Mat("Sky", "Aeon/Sky", -1); RenderSettings.sun = sun; RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets(); Debug.Log("[Aeon] built " + ScenePath);
        }

        static Material Mat(string name, string shader, int part)
        {
            string path = Gen + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            if (part >= 0) { m.SetFloat("_Part", part); EditorUtility.SetDirty(m); }
            return m;
        }

        static VolumeProfile Profile()
        {
            string path = Gen + "Post.asset"; AssetDatabase.DeleteAsset(path); var p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true); bloom.threshold.value = 1.0f; bloom.intensity.value = 0.65f; bloom.scatter.value = 0.66f;
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.ACES;
            var grade = p.Add<ColorAdjustments>(true); grade.postExposure.value = 0.45f; grade.contrast.value = 8f; grade.saturation.value = 14f; grade.colorFilter.value = Color.white; grade.hueShift.value = 0f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.26f; vig.smoothness.value = 0.6f; vig.color.value = Color.black;
            foreach (VolumeComponent c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            return p;
        }

        /// <summary>Checks what would quietly spoil the game: moments under water or off the island, and years that do not run forward.</summary>
        [MenuItem("Tools/Aeon/Self Check")]
        public static void SelfCheck()
        {
            void Must(bool ok, string what) { if (!ok) throw new System.Exception("Aeon self-check failed: " + what); }
            var w = new AeonWorld();
            try
            {
                var go = new GameObject("check"); go.SetActive(false); var game = go.AddComponent<AeonGame>(); float last = -1f;
                foreach (AeonGame.Memory m in game.memories)
                {
                    float y = w.Height(m.at.x, m.at.y, m.when); Must(m.when > last, m.name + " is out of order"); last = m.when; Must(m.at.magnitude < 18f, m.name + " is off the island");
                    if (m != game.memories[1]) Must(y > AeonWorld.Water(m.when) - 0.02f, $"{m.name} is under water ({y:0.00} against {AeonWorld.Water(m.when):0.00})");
                }
                Object.DestroyImmediate(go);
                w.Paint(0, 0, 5f, (x, z, t) => t + 3f); Must(Mathf.Abs(w.TimeAt(0, 0) - 3f) < 0.01f && w.TimeAt(12, 0) == 0f, "painting leaks or misses"); w.Paint(0, 0, 40f, (x, z, t) => t + 50f); Must(w.TimeAt(-15, 3) == AeonWorld.End, "time runs past its end");
                Must(AeonHUD.Year(0f).Contains("4.5 billion years ago") && AeonHUD.Year(8.45f) == "today" && AeonHUD.Year(12f).Contains("5.0 billion years from now"), "the calendar is wrong");
            }
            finally { Object.DestroyImmediate(w.landTex); Object.DestroyImmediate(w.timeTex); }
            Debug.Log("[Aeon] self-check passed");
        }
    }
}
