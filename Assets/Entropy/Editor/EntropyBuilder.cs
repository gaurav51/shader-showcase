using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Entropy.EditorTools
{
    /// <summary>
    /// Builds the "Entropy" scene and records it. Recording runs the real show in Play mode at a fixed frame
    /// rate, checks that every shape closes, and writes JPG frames to Recordings/Entropy.
    /// Menu: Tools > Entropy
    /// </summary>
    public static class EntropyBuilder
    {
        const string Root = "Assets/Entropy", Gen = Root + "/Generated";
        public const string ScenePath = "Assets/Scenes/Entropy.unity";

        [MenuItem("Tools/Entropy/Build Scene")]
        static void BuildFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        [MenuItem("Tools/Entropy/Record Reel")]
        static void RecordFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Record(); }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Root, "Generated");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = Mat("Entropy/Sky", "EntropySky");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;      // the shaders carry their own ambient

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.84f);
            sun.intensity = 2.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -40f, 0f);
            RenderSettings.sun = sun;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.localScale = Vector3.one * 400f;
            floor.GetComponent<MeshRenderer>().sharedMaterial = Mat("Entropy/Floor", "EntropyFloor");

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 2000f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rig = camGo.AddComponent<EntropyCamera>();
            rig.keyLight = sun.transform;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 12f, -38f), Quaternion.Euler(8f, 0f, 0f));

            var showGo = new GameObject("Entropy Show");
            var show = showGo.AddComponent<EntropyShow>();
            show.blockMesh = MeshAsset(2, "Block");
            show.propMesh = MeshAsset(12, "Prop");
            show.blockMaterial = Mat("Entropy/Block", "EntropyBlock");
            show.mirrorMaterial = Mat("Entropy/Block", "EntropyMirror");
            show.mirrorMaterial.SetFloat("_Mirror", 1f);
            show.mirrorMaterial.SetFloat("_Cull", (float)CullMode.Front);   // flipping reverses the winding
            show.cam = rig;
            show.sound = new GameObject("Audio").AddComponent<EntropyAudio>();
            show.sparks = Sparks();
            Hud(cam, show);

            var volume = new GameObject("Post FX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Entropy] Built " + ScenePath);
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

        static Mesh MeshAsset(int segments, string name)
        {
            string path = $"{Gen}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = RoundedBox(segments);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Position holds the corner sign, not a position; the shader adds size and bevel per block.
        // With the bevel equal to the half size this is a sphere, so the ball and chain use it too.
        static Mesh RoundedBox(int k)
        {
            var corner = new List<Vector3>(); var normal = new List<Vector3>(); var tri = new List<int>();
            int side = 2 * k + 2;
            for (int f = 0; f < 6; f++)
            {
                Vector3 up = Vector3.zero, right = Vector3.zero;
                up[f / 2] = f % 2 == 0 ? 1f : -1f;
                right[(f / 2 + 1) % 3] = 1f;
                Vector3 fwd = Vector3.Cross(up, right);
                int start = corner.Count;
                for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    // tan() spaces the bevel evenly round the arc
                    float A(int i) => Mathf.Tan((i <= k ? i - k : i - k - 1) / (float)k * Mathf.PI * 0.25f);
                    normal.Add((up + right * A(x) + fwd * A(y)).normalized);
                    corner.Add(up + right * (x <= k ? -1f : 1f) + fwd * (y <= k ? -1f : 1f));
                }
                for (int y = 0; y < side - 1; y++)
                for (int x = 0; x < side - 1; x++)
                {
                    int i = start + y * side + x;
                    tri.AddRange(new[] { i, i + side + 1, i + side, i, i + 1, i + side + 1 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(corner);
            mesh.SetNormals(normal);
            mesh.SetTriangles(tri, 0);
            return mesh;
        }

        static ParticleSystem Sparks()
        {
            var go = new GameObject("Sparks");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 26f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f), new Color(1f, 0.85f, 0.6f));
            main.gravityModifier = 0.6f;
            main.maxParticles = 4000;
            var emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            var drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 1.4f;
            drag.limit = 100f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.5f;
            string path = Gen + "/EntropySpark.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { renderQueue = (int)RenderQueue.Transparent };
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.One);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetColor("_BaseColor", new Color(5f, 5f, 5f, 1f));
                AssetDatabase.CreateAsset(mat, path);
            }
            r.sharedMaterial = mat;
            return ps;
        }

        static void Hud(Camera cam, EntropyShow show)
        {
            var root = new GameObject("HUD");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.3f;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var white = new Color(0.72f, 0.74f, 0.8f);
            Text T(string name, string text, int size, TextAnchor anchor, Vector2 corner, Vector2 at, FontStyle style)
            {
                var t = new GameObject(name).AddComponent<Text>();
                t.transform.SetParent(root.transform, false);
                t.font = font; t.fontSize = size; t.fontStyle = style; t.text = text; t.color = white; t.alignment = anchor;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                var rt = t.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = corner;
                rt.anchoredPosition = at;
                rt.sizeDelta = new Vector2(600f, size * 1.3f);
                return t;
            }
            RectTransform Bar(string name, Transform parent, Color c)
            {
                var img = new GameObject(name).AddComponent<Image>();
                img.transform.SetParent(parent, false);
                img.color = c;
                img.raycastTarget = false;
                return img.rectTransform;
            }

            var hud = root.AddComponent<EntropyHUD>();
            hud.show = show;
            hud.canvas = canvas;
            hud.title = T("Title", "", 76, TextAnchor.LowerLeft, Vector2.zero, new Vector2(72f, 104f), FontStyle.Bold);
            hud.line = T("Line", "", 26, TextAnchor.LowerLeft, Vector2.zero, new Vector2(76f, 66f), FontStyle.Normal);
            var hint = T("Controls", "click  blast      space  next      1-5  act      right-drag  orbit      H  hide", 18, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-72f, 66f), FontStyle.Normal);
            hint.color = new Color(white.r, white.g, white.b, 0.55f);

            var track = Bar("Physics share", root.transform, new Color(0.85f, 0.32f, 0.1f));
            track.anchorMin = track.anchorMax = track.pivot = new Vector2(0.5f, 1f);
            track.anchoredPosition = new Vector2(0f, -72f);
            track.sizeDelta = new Vector2(640f, 5f);
            hud.bar = Bar("Tween share", track, new Color(0.25f, 0.65f, 0.8f));
            hud.bar.anchorMin = hud.bar.offsetMin = hud.bar.offsetMax = Vector2.zero;
            hud.tween = T("Tween count", "", 20, TextAnchor.LowerLeft, new Vector2(0.5f, 1f), new Vector2(-20f, -40f), FontStyle.Bold);
            hud.physics = T("Physics count", "", 20, TextAnchor.LowerRight, new Vector2(0.5f, 1f), new Vector2(20f, -40f), FontStyle.Bold);
        }

        static VolumeProfile Profile()
        {
            string path = Gen + "/EntropyPostFX.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(true);
            p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var color = p.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.35f);
            color.contrast.Override(10f);
            color.saturation.Override(8f);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.5f);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            return p;
        }

        // ------------------------------------------------------------------ recording

        const string OutDir = "Recordings/Entropy", Key = "Entropy.Record";

        /// <summary>Rebuild, then the same check with few, small frames. Physics steps are identical, so it is the quick way to test.</summary>
        public static void RecordPreview() { Build(); Record(8, 640); }

        public static void Record() => Record(30, 1280);

        /// <summary>One full loop. Under -batchmode it quits when done, with exit code 1 if a shape failed to close.</summary>
        static void Record(int fps, int width)
        {
            EditorSceneManager.OpenScene(ScenePath);
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            SessionState.SetInt(Key, fps);
            SessionState.SetInt(Key + ".Width", width);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BeginRecording()
        {
            int fps = SessionState.GetInt(Key, 0), width = SessionState.GetInt(Key + ".Width", 1280);
            if (fps == 0) return;
            SessionState.EraseInt(Key);
            Time.captureFramerate = fps;
            var show = Object.FindFirstObjectByType<EntropyShow>();
            var cam = Camera.main;
            int frame = 0, built = 0, failed = 0;
            bool was = false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double simMs = 0, worstMs = 0;

            void Frame()
            {
                double ms = clock.Elapsed.TotalMilliseconds;    // everything but the capture itself
                simMs += ms;
                worstMs = System.Math.Max(worstMs, ms);
                if (show.Built && !was)
                {
                    float error = show.WorstError();
                    bool ok = error < 0.5f;
                    if (!ok) failed++;
                    Debug.Log($"[Entropy] {show.Title} built at frame {frame}, worst error {error:F3} m {(ok ? "ok" : "FAILED")}");
                    built++;
                }
                was = show.Built;
                var tex = Capture(cam, width, width * 9 / 16);
                File.WriteAllBytes($"{OutDir}/frame_{frame++:D5}.jpg", tex.EncodeToJPG(92));
                Object.Destroy(tex);

                bool looped = built >= 5 && show.ActIndex == 0;
                if (looped || frame > fps * 150)
                {
                    show.Drawn -= Frame;
                    Time.captureFramerate = 0;
                    if (!looped) { failed++; Debug.LogError("[Entropy] The show did not finish its loop."); }
                    Debug.Log($"[Entropy] Recorded {frame} frames, {simMs / frame:F1} ms average, {worstMs:F1} ms worst, {failed} failed");
                    if (Application.isBatchMode) EditorApplication.Exit(failed == 0 ? 0 : 1);
                    else EditorApplication.ExitPlaymode();
                }
                clock.Restart();
            }
            show.Drawn += Frame;
        }

        // URP renders in the target's own format, so the target must be HDR for the glow to bloom.
        static Texture2D Capture(Camera cam, int w, int h)
        {
            var hdr = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = hdr;
            cam.Render();
            cam.targetTexture = null;
            Graphics.Blit(hdr, ldr);
            var active = RenderTexture.active;
            RenderTexture.active = ldr;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(hdr);
            RenderTexture.ReleaseTemporary(ldr);
            return tex;
        }
    }
}
