using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Renders README screenshots of the Afterlife scene: one still per realm plus an overview grid
    /// of all of them (6 x 4). The capture loop is shared with the Psychedelics scene.
    /// Each realm is posed at a chosen dream time, trip and head angle so the stills are repeatable.
    /// Menu: Tools > Afterlife > Capture Screenshots
    /// </summary>
    public static class AfterlifeCapture
    {
        const string OutDir = "Screenshots";

        public struct Pose
        {
            public float time, trip, yaw, pitch, roll, age;
            public Pose(float time, float trip, float yaw = 0f, float pitch = 0f, float roll = 0f, float age = 12f)
            { this.time = time; this.trip = trip; this.yaw = yaw; this.pitch = pitch; this.roll = roll; this.age = age; }
        }

        static readonly Pose[] Poses =
        {
            new Pose(14f, 0.4f),
            new Pose(9f, 0.4f, 0f, 0f, 0f),
            new Pose(12f, 0.35f, 0f, -6f),
            new Pose(20f, 0.4f, 10f, 12f),
            new Pose(11f, 0.45f, 0f, 0f),
            new Pose(9f, 0.4f, 0f, 0f, 8f),
            new Pose(10f, 0.35f, 0f, 3f),
            new Pose(14f, 0.4f),
            new Pose(9f, 0.4f),
            new Pose(9f, 0.35f),
            new Pose(12f, 0.4f, 0f, -4f),
            new Pose(6f, 0.35f, 0f, 6f),
            new Pose(13f, 0.4f),
            new Pose(10f, 0.3f, 0f, -6f, 0f, 33f),
            new Pose(12f, 0.4f),
            new Pose(10f, 0.4f, 0f, -3f),
            new Pose(14f, 0.35f, 0f, -4f),
            new Pose(10f, 0.4f, 0f, -38f),
            new Pose(10f, 0.4f, 0f, 0f, 0f, 30f),
            new Pose(10f, 0.4f, 0f, 0f, 0f, 20f),
            new Pose(10f, 0.4f, 0f, 0f, 0f, 4f),
            new Pose(10f, 0.4f, 0f, 0f, 0f, 16f),
        };

        [MenuItem("Tools/Afterlife/Capture Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture();
        }

        public static void Capture() => Capture(null);

        /// <summary>Capture all realms, or only the given index (for quick iteration).</summary>
        public static void Capture(int? only) => CaptureScene(AfterlifeBuilder.ScenePath, "afterlife", Poses, only, 6, 4);

        /// <summary>Capture every realm of a journey scene (or just one) to Screenshots/prefix-*.png.</summary>
        public static void CaptureScene(string scenePath, string prefix, Pose[] poses, int? only, int cols, int rows)
        {
            EditorSceneManager.OpenScene(scenePath);
            Directory.CreateDirectory(OutDir);
            var rig = Object.FindFirstObjectByType<AfterlifeRig>();
            if (rig == null) { Debug.LogError("[Afterlife] No AfterlifeRig in the scene."); return; }
            var cam = rig.GetComponent<Camera>();
            var souls = rig.souls;

            const int w = 1920, h = 1080, tw = 480, th = 270;
            var overview = new Texture2D(tw * cols, th * rows, TextureFormat.RGB24, false);
            overview.SetPixels32(new Color32[tw * cols * th * rows]);   // empty tiles stay black

            for (int i = 0; i < rig.realms.Length; i++)
            {
                if (only.HasValue && only.Value != i) continue;
                for (int j = 0; j < rig.realms.Length; j++)
                    rig.realms[j].renderer.enabled = j == i;
                var mat = rig.realms[i].renderer.sharedMaterial;
                mat.SetFloat("_Fade", 1f);
                mat.SetFloat("_RealmAge", i < poses.Length ? poses[i].age : 12f);

                var pose = i < poses.Length ? poses[i] : new Pose(10f, 0.4f);
                Shader.SetGlobalVector("_AfterlifeParams", new Vector4(pose.time, pose.trip, 1000f, 0f));
                cam.transform.rotation = Quaternion.Euler(pose.pitch, pose.yaw, pose.roll);

                if (souls != null)
                {
                    var main = souls.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(rig.realms[i].soulColor, Color.Lerp(rig.realms[i].soulColor, Color.white, 0.5f));
                    souls.Simulate(14f, true, true);
                }

                string slug = prefix + "-" + Slug(rig.realms[i].title);
                var big = Render(cam, w, h);
                File.WriteAllBytes(Path.Combine(OutDir, slug + ".png"), big.EncodeToPNG());
                Object.DestroyImmediate(big);

                if (i < cols * rows)
                {
                    var small = Render(cam, tw, th);
                    int col = i % cols, row = i / cols;
                    overview.SetPixels(col * tw, (rows - 1 - row) * th, tw, th, small.GetPixels());
                    Object.DestroyImmediate(small);
                }
            }

            if (!only.HasValue)
            {
                overview.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, prefix + "-overview.png"), overview.EncodeToPNG());
            }
            Object.DestroyImmediate(overview);

            // Reopen to drop the posed state.
            EditorSceneManager.OpenScene(scenePath);
            Debug.Log($"[Afterlife] Captured screenshots to {Path.GetFullPath(OutDir)}");
        }

        public static Texture2D Render(Camera cam, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 1 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            cam.targetTexture = prev;
            rt.Release();
            Object.DestroyImmediate(rt);
            return tex;
        }

        public static string Slug(string s)
        {
            var chars = s.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
            var slug = new string(chars);
            while (slug.Contains("--")) slug = slug.Replace("--", "-");
            slug = slug.Trim('-');
            if (slug.StartsWith("the-")) slug = slug.Substring(4);
            return slug;
        }
    }
}
