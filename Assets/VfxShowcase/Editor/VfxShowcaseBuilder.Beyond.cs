using System.Collections.Generic;
using System.IO;
using AfterlifeShowcase.EditorTools;
using ShaderShowcase;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VfxShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Beyond" scene: six cosmic effects floating in open space, each one object with one
    /// material that can be copied into any other scene. Reuses the VFX showcase camera, HUD and post FX.
    /// Menu: Tools > VFX Showcase > Build Beyond Scene
    /// </summary>
    public static partial class VfxShowcaseBuilder
    {
        public const string BeyondScenePath = "Assets/Scenes/VfxBeyond.unity";
        const float BeyondRadius = 40f;

        [MenuItem("Tools/VFX Showcase/Build Beyond Scene")]
        public static void BuildBeyondFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildBeyond();
        }

        public static void BuildBeyond()
        {
            EnsureFolder(MeshDir);
            EnsureFolder(MatDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sphere = SaveAsset(ShaderShowcase.EditorTools.MeshGen.UVSphere(64, 32, 0.5f), MeshDir + "/Sphere.asset");

            RenderSettings.skybox = M("VfxShowcase/NebulaSky", "BeyondSky", m =>
            {
                m.SetFloat("_Ground", 0f);
                m.SetFloat("_NebulaStrength", 0.45f);
                m.SetColor("_HorizonColor", new Color(0.025f, 0.012f, 0.05f));
                m.SetColor("_TopColor", new Color(0.006f, 0.007f, 0.022f));
            });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            var exhibits = new GameObject("Exhibits").transform;
            int order = 0;

            // Under half a circle, so no exhibit ever stands behind the one in focus.
            Transform Stage(string title, string tech, string desc, float dist, float pitch) =>
                StationAt(exhibits, order * 30f, BeyondRadius, title, ref order, tech, desc, dist, pitch, Vector3.zero);
            GameObject Orb(Transform st, string shader, float diameter)
            {
                var go = Spawn(shader, sphere, M("VfxShowcase/" + shader, shader), st, Vector3.zero, Vector3.one * diameter);
                NoShadows(go);
                return go;
            }
            GameObject Cloud(Transform st, string shader, int count, float scale, float bounds)
            {
                var go = Spawn(shader, null, M("VfxShowcase/" + shader, shader), st, Vector3.zero, Vector3.one * scale);
                NoShadows(go);
                go.SetActive(false);
                var cloud = go.AddComponent<VfxQuadCloud>();
                cloud.count = count;
                cloud.boundsRadius = bounds;
                return go;
            }

            Orb(Stage("Supernova", "Ray-marched volume • self-similar expansion • blast rings",
                "A blue giant swells, collapses and detonates. The remnant blows out into filaments that cool from white to gold, teal and crimson, then falls back and relights.",
                13f, 8f), "BeyondSupernova", 14f);

            var shatter = Stage("Shattered Reality", "Voronoi-fractured mesh • rigid shards in the vertex shader • window parallax",
                "Cracks run through empty space. It bursts like glass, another universe shows through the hole, and then time runs backwards and the wound closes.",
                9.5f, 4f);
            var (shards, window) = ShatterMeshes(130);
            var holeGo = Spawn("Window", SaveAsset(window, MeshDir + "/BeyondWindow.asset"),
                M("VfxShowcase/BeyondShatter", "BeyondWindow", m => { m.SetFloat("_Hole", 1f); m.SetFloat("_ZWrite", 0f); m.renderQueue = (int)RenderQueue.Transparent - 1; }),
                shatter, Vector3.zero, Vector3.one * 3.4f);
            var shardGo = Spawn("Shards", SaveAsset(shards, MeshDir + "/BeyondShards.asset"), M("VfxShowcase/BeyondShatter", "BeyondShards"), shatter, Vector3.zero, Vector3.one * 3.4f);
            NoShadows(holeGo);
            NoShadows(shardGo);

            Orb(Stage("Tesseract", "4D rotation • analytic ray/segment glow • thin-film faces",
                "A four-dimensional cube turning through our space. The inner cube passes out through the outer one without a single edge changing length in 4D.",
                6.8f, 10f), "BeyondTesseract", 8f);

            Orb(Stage("Wormhole", "Curved light paths through an Ellis wormhole • screen-space lensing",
                "Every pixel is a light ray bent by the throat. Some fall through and see a whole other sky inside the sphere; the rest swing round and stretch our own.",
                9f, 6f), "BeyondWormhole", 10f);

            Cloud(Stage("Star Dragon", "180,000 GPU particles • body built from a hash • no skeleton",
                "A dragon made of stars chases a pearl. Each particle works out from its index alone which scale, spine, whisker or tooth it belongs to.",
                11f, 10f), "BeyondDragon", 180000, 1f, 9f).SetActive(true);

            var chaos = Cloud(Stage("Strange Attractors", "120,000 streaks on true trajectories • four chaotic systems",
                "Light riding the Aizawa, Halvorsen, Lorenz and Thomas attractors. The swarm lets go of one shape and re-forms as the next.",
                9f, 12f), "BeyondAttractor", 120000, 8f, 1f);
            chaos.AddComponent<VfxAttractorField>();
            AddSpinner(chaos, new Vector3(0, 9f, 0), 0f);
            chaos.SetActive(true);

            // ---------- Camera, HUD, post FX ----------
            var camGo = new GameObject("Showcase Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.farClipPlane = 600f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.requiresDepthTexture = true;
            camData.requiresColorTexture = true;
            camData.stopNaN = true;
            var showcaseCam = camGo.AddComponent<ShowcaseCamera>();
            showcaseCam.overviewPivot = new Vector3(0f, 0f, 20f);
            showcaseCam.overviewDistance = 58f;
            showcaseCam.overviewPitch = 14f;
            showcaseCam.autoTourSecondsPerExhibit = 18f;    // long enough for the slowest loop

            var hud = new GameObject("Showcase HUD").AddComponent<ShowcaseHUD>();
            hud.showcaseCamera = showcaseCam;
            hud.heading = "BEYOND";

            var vol = new GameObject("Global Volume (Post FX)").AddComponent<Volume>();
            vol.isGlobal = true;
            // Shared with the arena scene; loaded, not rebuilt, so that scene keeps its reference.
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GenDir + "/VfxPostFX.asset");

            EditorSceneManager.SaveScene(scene, BeyondScenePath);
            AddToBuildSettings(BeyondScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[VfxShowcase] Built " + BeyondScenePath);
        }

        // Voronoi cells of a disc of radius 1, small near the impact point and larger outward. Returns the
        // extruded shards and the flat outline. uv0 = shard centre xy, random, distance to the shard's rim.
        static (Mesh shards, Mesh window) ShatterMeshes(int cells)
        {
            var rnd = new System.Random(5);
            float R() => (float)rnd.NextDouble();
            var sites = new List<Vector2>();
            for (int i = 0; i < cells; i++)
            {
                float r = Mathf.Pow((i + R()) / cells, 0.72f), a = R() * Mathf.PI * 2f;
                sites.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }

            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector4>(); var tri = new List<int>();
            var wv = new List<Vector3>(); var wtri = new List<int>();
            const float half = 0.012f;

            // a jagged rim, so the hole does not look like a disc
            var rim = new List<Vector2>();
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f, r = 0.86f + 0.14f * R();
                rim.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }

            foreach (var site in sites)
            {
                var poly = new List<Vector2>(rim);
                foreach (var other in sites)
                    if (other != site) poly = Clip(poly, (site + other) * 0.5f, other - site);
                if (poly.Count < 3) continue;

                var c = Vector2.zero;
                foreach (var p in poly) c += p;
                c /= poly.Count;
                float id = R();
                void Vert(Vector2 p, float z, Vector3 normal, float edge)
                {
                    v.Add(new Vector3(p.x, p.y, z));
                    n.Add(normal);
                    uv.Add(new Vector4(c.x, c.y, id, edge));
                }
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count], e = (b - a).normalized;
                    float inner = Mathf.Abs(e.x * (c.y - a.y) - e.y * (c.x - a.x));
                    foreach (float z in new[] { half, -half })
                    {
                        int s = v.Count;
                        var fn = new Vector3(0, 0, Mathf.Sign(z));
                        Vert(c, z, fn, inner); Vert(a, z, fn, 0f); Vert(b, z, fn, 0f);
                        tri.AddRange(new[] { s, s + 1, s + 2 });
                    }
                    int q = v.Count;
                    var side = new Vector3(b.y - a.y, a.x - b.x, 0f).normalized;
                    Vert(a, half, side, 0f); Vert(b, half, side, 0f); Vert(b, -half, side, 0f); Vert(a, -half, side, 0f);
                    tri.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 });

                    int w = wv.Count;
                    wv.Add(c); wv.Add(a); wv.Add(b);
                    wtri.AddRange(new[] { w, w + 1, w + 2 });
                }
            }

            var shards = new Mesh { indexFormat = IndexFormat.UInt32 };
            shards.SetVertices(v); shards.SetNormals(n); shards.SetUVs(0, uv); shards.SetTriangles(tri, 0);
            shards.bounds = new Bounds(Vector3.zero, Vector3.one * 7f);     // shards fly well outside the rest pose
            var window = new Mesh();
            window.SetVertices(wv); window.SetTriangles(wtri, 0); window.RecalculateNormals(); window.RecalculateBounds();
            return (shards, window);
        }

        // Keeps the part of a convex polygon on the near side of a line (Sutherland-Hodgman).
        static List<Vector2> Clip(List<Vector2> poly, Vector2 point, Vector2 normal)
        {
            var res = new List<Vector2>();
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float da = Vector2.Dot(a - point, normal), db = Vector2.Dot(b - point, normal);
                if (da <= 0f) res.Add(a);
                if (da * db < 0f) res.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return res;
        }

        // ------------------------------------------------------------------ screenshots

        // Seconds into each effect's loop that make the best still, in exhibit order.
        static readonly float[] BeyondStills = { 10f, 8f, 13f, 12f, 6.3f, 3f };

        [MenuItem("Tools/VFX Showcase/Capture Beyond Screenshots")]
        public static void CaptureBeyond()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(BeyondScenePath);
            var cam = Camera.main;
            var list = Object.FindObjectsByType<ShowcaseExhibit>(FindObjectsSortMode.None);
            System.Array.Sort(list, (a, b) => a.order.CompareTo(b.order));
            foreach (var ex in list)
            {
                cam.transform.rotation = Quaternion.LookRotation(-ex.transform.position) * Quaternion.Euler(ex.focusPitch, 0f, 0f);
                cam.transform.position = ex.FocusPoint - cam.transform.forward * ex.focusDistance;
                var renderers = ex.GetComponentsInChildren<MeshRenderer>();
                // Outside play mode URP feeds shaders the time since startup; cancel it to pose the loop.
                foreach (var r in renderers) r.sharedMaterial.SetFloat("_TimeOffset", BeyondStills[ex.order] - Time.realtimeSinceStartup);
                var tex = AfterlifeCapture.Render(cam, 1920, 1080);
                File.WriteAllBytes("Screenshots/beyond-" + AfterlifeCapture.Slug(ex.title) + ".png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                foreach (var r in renderers) r.sharedMaterial.SetFloat("_TimeOffset", 0f);
            }
            Debug.Log("[VfxShowcase] Captured Screenshots/beyond-*.png");
        }
    }
}
