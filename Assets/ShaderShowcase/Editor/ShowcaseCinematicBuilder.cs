using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShaderShowcase.EditorTools
{
    /// <summary>
    /// Builds "ShaderShowcaseCinematic": a copy of the showcase scene driven by a Timeline
    /// that flies the camera past every exhibit with title cards.
    /// Menu: Tools > Shader Showcase > Build Cinematic Timeline Scene
    /// </summary>
    public static class ShowcaseCinematicBuilder
    {
        public const string CinematicPath = "Assets/Scenes/ShaderShowcaseCinematic.unity";
        const string TimelinePath = "Assets/ShaderShowcase/Generated/ShowcaseCinematic.playable";

        public const float ShotSeconds = 4f;
        const float IntroSeconds = 7f, OutroSeconds = 8f;

        static float MinPitch(float pivotY, float dist)
            => -Mathf.Asin(Mathf.Clamp((pivotY - 1.2f) / dist, -1f, 1f)) * Mathf.Rad2Deg;

        [MenuItem("Tools/Shader Showcase/Build Cinematic Timeline Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            if (!File.Exists(ShaderShowcaseBuilder.ScenePath)) ShaderShowcaseBuilder.Build();

            // Start from a copy of the interactive scene.
            var src = EditorSceneManager.OpenScene(ShaderShowcaseBuilder.ScenePath, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(src, CinematicPath, true);
            var scene = EditorSceneManager.OpenScene(CinematicPath, OpenSceneMode.Single);

            // Swap the interactive camera + HUD for the cinematic rig.
            var showcaseCam = Object.FindFirstObjectByType<ShowcaseCamera>();
            var camGo = showcaseCam.gameObject;
            Object.DestroyImmediate(showcaseCam);
            foreach (var hud in Object.FindObjectsByType<ShowcaseHUD>(FindObjectsSortMode.None)) Object.DestroyImmediate(hud.gameObject);
            var rig = camGo.AddComponent<ShowcaseCinematicRig>();
            // Title cards replace the floating 3D labels, which would crowd close-ups.
            foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) Object.DestroyImmediate(tm.gameObject);

            var exhibits = Object.FindObjectsByType<ShowcaseExhibit>(FindObjectsSortMode.None).OrderBy(e => e.order).ToArray();

            // ---------- Timeline ----------
            AssetDatabase.DeleteAsset(TimelinePath);
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, TimelinePath);
            var track = timeline.CreateTrack<ShowcaseShotTrack>(null, "Camera & Titles");
            double t = 0;

            ShowcaseShotBehaviour Shot(string name, float seconds)
            {
                var clip = track.CreateClip<ShowcaseShotClip>();
                clip.displayName = name;
                clip.start = t;
                clip.duration = seconds;
                t += seconds;
                return ((ShowcaseShotClip)clip.asset).template;
            }

            Vector3 centre = new Vector3(0f, 2.2f, 0f);

            // Intro: high drone shot sweeping in over the archipelago.
            {
                var s = Shot("Intro", IntroSeconds);
                s.pivot = centre;
                s.yawFrom = 150f; s.yawTo = 215f;
                s.pitchFrom = 42f; s.pitchTo = 26f;
                s.distFrom = 90f; s.distTo = 58f;
                s.fovFrom = 45f; s.fovTo = 50f;
                s.titleStyle = 1;
                s.title = "SHADER SHOWCASE";
                s.subtitle = $"{exhibits.Length} hand-written HLSL shaders  ·  Unity 6  ·  URP";
                s.fadeIn = 1.6f; s.fadeOut = 0.25f;
            }

            for (int i = 0; i < exhibits.Length; i++)
            {
                var ex = exhibits[i];
                Vector3 o = ex.transform.position; o.y = 0f;
                float baseYaw = o.sqrMagnitude > 0.01f ? Mathf.Atan2(-o.x, -o.z) * Mathf.Rad2Deg : 200f + i * 40f;
                float sweep = (i % 2 == 0 ? 1f : -1f) * 22f;
                bool up = i % 3 == 1; // vary the move: some shots crane up, some push in low

                var s = Shot(ex.title, ShotSeconds);
                s.pivot = ex.FocusPoint;
                s.yawFrom = baseYaw - sweep; s.yawTo = baseYaw + sweep * 0.6f;
                s.pitchFrom = ex.focusPitch + (up ? -4f : 7f);
                s.pitchTo = ex.focusPitch + (up ? 5f : 0f);
                s.distFrom = ex.focusDistance * 1.3f; s.distTo = ex.focusDistance * 0.92f;
                s.fovFrom = 50f; s.fovTo = 46f;
                if (s.pivot.y >= 0f)
                {
                    // Keep above-water shots above the waves.
                    s.pitchFrom = Mathf.Max(s.pitchFrom, MinPitch(s.pivot.y, s.distFrom));
                    s.pitchTo = Mathf.Max(s.pitchTo, MinPitch(s.pivot.y, s.distTo));
                }
                s.titleStyle = 0;
                s.title = ex.title;
                s.subtitle = ex.technique;
                s.counter = $"{i + 1:00} / {exhibits.Length:00}";
                s.accent = Color.HSVToRGB(Mathf.Repeat(0.52f + i * 0.071f, 1f), 0.55f, 1f);
                s.fadeIn = i == 0 ? 0.35f : 0.12f;
                s.fadeOut = 0.12f;
            }

            // Outro: pull up and away.
            {
                var s = Shot("Outro", OutroSeconds);
                s.pivot = centre;
                s.yawFrom = 20f; s.yawTo = 75f;
                s.pitchFrom = 18f; s.pitchTo = 48f;
                s.distFrom = 38f; s.distTo = 95f;
                s.titleStyle = 1;
                s.title = "THANKS FOR WATCHING";
                s.subtitle = "github.com/gaurav51/shader-showcase";
                s.fadeIn = 0.3f; s.fadeOut = 2.0f;
            }

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();

            // ---------- Director ----------
            var dirGo = new GameObject("Cinematic Director (Timeline)");
            var director = dirGo.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.extrapolationMode = DirectorWrapMode.Loop;
            director.playOnAwake = true;
            director.SetGenericBinding(track, rig);
            director.time = 0;
            director.Evaluate();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, CinematicPath);

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(sc => sc.path == CinematicPath))
            {
                scenes.Add(new EditorBuildSettingsScene(CinematicPath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            Debug.Log($"[ShaderShowcase] Built {CinematicPath} ({t:0}s timeline) - open it and press Play, or scrub it in Window > Sequencing > Timeline.");
        }
    }
}
