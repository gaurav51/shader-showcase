using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Shader2DShowcase.EditorTools
{
    /// <summary>
    /// Renders README screenshots of the 2D shader scene: the overview plus every exhibit.
    /// Menu: Tools > 2D Shader Showcase > Capture Screenshots. Batch mode:
    ///   Unity -batchmode -projectPath . -executeMethod Shader2DShowcase.EditorTools.Shader2DShowcaseCapture.BuildAndCaptureBatch
    /// </summary>
    public static class Shader2DShowcaseCapture
    {
        const string OutDir = "Screenshots";

        [MenuItem("Tools/2D Shader Showcase/Capture Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Shader2DShowcaseBuilder.ScenePath);
            Capture();
        }

        public static void BuildAndCaptureBatch()
        {
            int code = 0;
            try
            {
                Shader2DShowcaseBuilder.Build();
                EditorSceneManager.OpenScene(Shader2DShowcaseBuilder.ScenePath);
                Capture();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var cam = Object.FindFirstObjectByType<Shader2DGalleryCamera>()?.GetComponent<Camera>();
            if (cam == null) { Debug.LogError("[Shader2DShowcase] No gallery camera in the open scene."); return; }
            var panels = Object.FindObjectsByType<Shader2DPanel>(FindObjectsSortMode.None).OrderBy(p => p.order).ToArray();

            // Pose each exhibit's pointer state so the stills show the interactions.
            foreach (var p in panels) Pose(p);

            const int w = 1920, h = 1080;
            float aspect = (float)w / h;
            var bounds = Shader2DShowcaseBuilder.OverviewBounds();
            float overview = Mathf.Max(bounds.height * 0.5f + 0.6f, (bounds.width * 0.5f + 0.6f) / aspect);
            Shot(cam, bounds.center, overview, w, h, "2d-overview");

            foreach (var p in panels)
            {
                string slug = "2d-" + Slug(p.title);
                Vector2 c = p.transform.position;
                Shot(cam, c, 2.25f, 1200, 1200, slug);
            }
            // Drop the posed copies so nothing in the open scene references them.
            EditorSceneManager.OpenScene(Shader2DShowcaseBuilder.ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[Shader2DShowcase] Captured {panels.Length + 1} screenshots to {Path.GetFullPath(OutDir)}");
        }

        static void Shot(Camera cam, Vector2 center, float size, int w, int h, string name)
        {
            var rt = new RenderTexture(w, h, 24, GraphicsFormat.R8G8B8A8_SRGB);
            rt.antiAliasing = 1;
            var prevTarget = cam.targetTexture;
            var prevPos = cam.transform.position;
            float prevSize = cam.orthographicSize;
            cam.transform.position = new Vector3(center.x, center.y, -10f);
            cam.orthographicSize = size;
            cam.targetTexture = rt;
            // Render twice so temporal bits (bloom history, first-frame setup) settle.
            cam.Render();
            cam.Render();
            var prevActive = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevActive;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = prevTarget;
            cam.transform.position = prevPos;
            cam.orthographicSize = prevSize;
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        static void Pose(Shader2DPanel p)
        {
            // (pointer uv, hover, held) and (click uv, seconds since click, click count)
            Vector4 pointer = new Vector4(0.5f, 0.5f, 0f, 0f);
            Vector4 click = new Vector4(0.5f, 0.5f, 1000f, 0f);
            switch (p.title)
            {
                case "Sprite Outline Glow": pointer = new Vector4(0.5f, 0.5f, 1f, 0f); break;
                case "Dissolve & Burn": click = new Vector4(0.62f, 0.2f, 1.15f, 1f); break;
                case "Hologram Glitch": click = new Vector4(0.5f, 0.5f, 0.1f, 1f); break;
                case "Embossed Gold & Shine": pointer = new Vector4(0.25f, 0.8f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.6f, 1f); break;
                case "Wind Sway Foliage": pointer = new Vector4(0.6f, 0.62f, 1f, 0f); break;
                case "Holographic Foil Card": pointer = new Vector4(0.72f, 0.66f, 1f, 0f); break;
                case "Toon Campfire": pointer = new Vector4(0.68f, 0.6f, 0.45f, 0f); break;
                case "Vortex Portal": pointer = new Vector4(0.5f, 0.5f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.45f, 1f); break;
                case "Lightning Strike": click = new Vector4(0.64f, 0.13f, 0.03f, 1f); break;
                case "Shockwave Distortion": click = new Vector4(0.3f, 0.68f, 0.5f, 1f); break;
                case "Metaball Lava Lamp": pointer = new Vector4(0.45f, 0.42f, 1f, 0f); break;
                case "Moonlit Lake Reflection": click = new Vector4(0.36f, 0.2f, 0.9f, 1f); break;
                case "Top-Down Ocean": pointer = new Vector4(0.56f, 0.3f, 1f, 0f); break;
                case "Fog of War": pointer = new Vector4(0.32f, 0.36f, 1f, 0f); break;
                case "Retro Palette Dither": pointer = new Vector4(0.42f, 0.5f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 1000f, 1f); break;
                case "Impact Flash": pointer = new Vector4(0.62f, 0.7f, 1f, 0f); click = new Vector4(0.5f, 0.62f, 0.22f, 1f); break;
                case "Creeping Frost": click = new Vector4(0.5f, 0.22f, 1.6f, 1f); break;
                case "Rain on Glass": pointer = new Vector4(0.32f, 0.58f, 1f, 0f); click = new Vector4(0.68f, 0.4f, 0.35f, 1f); break;
                case "Arcane Sigil": pointer = new Vector4(0.68f, 0.62f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.2f, 1f); break;
                case "Plasma Globe": pointer = new Vector4(0.7f, 0.58f, 1f, 0f); break;
                case "Synthwave Horizon": pointer = new Vector4(0.38f, 0.7f, 1f, 0f); click = new Vector4(0.5f, 0.2f, 0.45f, 1f); break;
                case "Gradient Map": pointer = new Vector4(0.55f, 0.6f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.35f, 1f); break;
                case "Dash Ghosts": pointer = new Vector4(0.78f, 0.55f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.12f, 1f); break;
                case "Crescent Slash": pointer = new Vector4(0.72f, 0.62f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.28f, 1f); break;
                case "Bullet Curtain": pointer = new Vector4(0.62f, 0.28f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.35f, 1f); break;
                case "Iris Wipe": pointer = new Vector4(0.42f, 0.55f, 1f, 0f); click = new Vector4(0.5f, 0.5f, 0.15f, 1f); break;
                case "Spirit Glade": pointer = new Vector4(0.66f, 0.78f, 1f, 0f); click = new Vector4(0.4f, 0.55f, 0.4f, 1f); break;
            }
            // Temporary material copies (the scene is not saved after capturing).
            foreach (var r in p.contentRenderers)
            {
                if (r == null) continue;
                var m = new Material(r.sharedMaterial) { hideFlags = HideFlags.DontSave };
                m.SetVector("_Pointer", pointer);
                m.SetVector("_Click", click);
                r.sharedMaterial = m;
            }
        }

        static string Slug(string s)
        {
            var chars = s.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray();
            var slug = new string(chars);
            while (slug.Contains("--")) slug = slug.Replace("--", "-");
            return slug.Trim('-');
        }
    }
}
