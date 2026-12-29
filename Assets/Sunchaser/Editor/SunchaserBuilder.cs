using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Sunchaser.EditorTools
{
    /// <summary>Generates every asset the game uses and its scene. Nothing is imported.</summary>
    public static class SunchaserBuilder
    {
        const string Root = "Assets/Sunchaser/", Gen = Root + "Generated/", ScenePath = "Assets/Scenes/Sunchaser.unity";

        [MenuItem("Tools/Sunchaser/Build Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Mesh core = Save(Grid(false), "DuneCore"), ring = Save(Grid(true), "DuneRing");
            Mesh ray = Save(RayBody(), "Ray"), gate = Save(GateRing(), "Gate"), rib = Save(Rib(), "Rib");
            var monoliths = new Mesh[4];
            for (int i = 0; i < monoliths.Length; i++) monoliths[i] = Save(Monolith(i), "Monolith" + i);
            Texture2D detail = Save(Detail(), "Detail");

            var camGo = new GameObject("Camera", typeof(Camera), typeof(AudioListener), typeof(SunchaserAudio)) { tag = "MainCamera" };
            var cam = camGo.GetComponent<Camera>();
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 7000f; cam.clearFlags = CameraClearFlags.Skybox;
            var extra = camGo.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = true;
            extra.requiresColorOption = CameraOverrideOption.Off;
            extra.requiresDepthOption = CameraOverrideOption.Off;
            extra.renderShadows = false;
            extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // The shaders light themselves from the game's sun; this one is only here for anything added later.
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(12f, 191f, 0f);
            sun.color = new Color(1f, 0.8f, 0.6f);

            RenderSettings.skybox = Mat("Sky", "Sunchaser/Sky");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.25f, 0.3f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.fog = false;

            var volume = new GameObject("Post", typeof(Volume)).GetComponent<Volume>();
            volume.sharedProfile = Profile();

            var terrain = new GameObject("Dunes").AddComponent<SunchaserTerrain>();
            terrain.coreMesh = core; terrain.ringMesh = ring;
            terrain.duneMaterial = Mat("Dunes", "Sunchaser/Dunes");
            terrain.trailMaterial = Mat("TrailMap", "Hidden/Sunchaser/TrailMap");

            var game = new GameObject("Game").AddComponent<SunchaserGame>();
            game.cam = cam;
            game.terrain = terrain;
            game.sound = camGo.GetComponent<SunchaserAudio>();
            game.hud = new GameObject("HUD").AddComponent<SunchaserHUD>();
            game.rayMesh = ray; game.gateMesh = gate; game.ribMesh = rib; game.monolithMeshes = monoliths;
            game.rayMaterial = Mat("Ray", "Sunchaser/Ray");
            game.stoneMaterial = Mat("Stone", "Sunchaser/Stone");
            game.dustMaterial = Mat("Dust", "Sunchaser/Dust");
            game.ribbonMaterial = Mat("Ribbon", "Sunchaser/Ribbon");
            game.detail = detail;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Sunchaser: built " + ScenePath);
        }

        /// <summary>Simulates runs without a scene: the rider must stay above the sand, finite, and skill must beat idling.</summary>
        [MenuItem("Tools/Sunchaser/Self Check")]
        public static void SelfCheck()
        {
            float Run(bool skilled)
            {
                var m = new RayMotion { pos = Dunes.OnGround(0f, 0f) };
                float sum = 0f;
                const int steps = 120 * 180;
                for (int i = 0; i < steps; i++)
                {
                    m.Step(1f / 120f, skilled ? Mathf.Sin(i * 0.004f) * 0.5f : 0f, skilled && m.WantsDive());
                    if (float.IsNaN(m.pos.y) || m.Altitude < -0.01f || m.Speed > RayMotion.MaxSpeed + 0.1f || m.vel.z < 0f)
                        throw new System.Exception($"Sunchaser self-check failed at step {i}: pos {m.pos}, altitude {m.Altitude}, speed {m.Speed}");
                    sum += m.Speed;
                }
                return sum / steps;
            }
            float idle = Run(false), skill = Run(true);
            if (skill < idle * 1.3f) throw new System.Exception($"Sunchaser self-check failed: skilled {skill:0.0} m/s is not clearly faster than idle {idle:0.0} m/s");
            Debug.Log($"Sunchaser self-check passed: idle {idle:0.0} m/s, skilled {skill:0.0} m/s");
        }

        static T Save<T>(T asset, string name) where T : Object
        {
            string path = Gen + name + ".asset";
            asset.name = name;
            var old = AssetDatabase.LoadAssetAtPath<T>(path);
            if (old == null) { AssetDatabase.CreateAsset(asset, path); return asset; }
            EditorUtility.CopySerialized(asset, old);   // keep the GUID so rebuilding never breaks references
            old.name = name;
            return old;
        }

        static Material Mat(string name, string shader)
        {
            string path = Gen + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        static VolumeProfile Profile()
        {
            string path = Gen + "Post.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.value = 1.0f; bloom.intensity.value = 0.55f; bloom.scatter.value = 0.72f;
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.Neutral;
            var grade = p.Add<ColorAdjustments>(true);
            grade.postExposure.value = 0.18f; grade.contrast.value = 20f; grade.saturation.value = 14f; grade.colorFilter.value = Color.white; grade.hueShift.value = 0f;
            var vig = p.Add<Vignette>(true); vig.intensity.value = 0.24f; vig.smoothness.value = 0.55f; vig.color.value = new Color(0.10f, 0.03f, 0.08f);
            foreach (VolumeComponent c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            return p;
        }

        // ---- meshes ----

        static Mesh Grid(bool hollow)
        {
            const int n = 128;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int z = -n; z <= n; z++) for (int x = -n; x <= n; x++) v.Add(new Vector3(x, 0, z));
            int w = 2 * n + 1;
            for (int z = -n; z < n; z++)
                for (int x = -n; x < n; x++)
                {
                    if (hollow && x >= -56 && x < 56 && z >= -56 && z < 56) continue;
                    int a = (z + n) * w + x + n;
                    t.Add(a); t.Add(a + w); t.Add(a + 1); t.Add(a + 1); t.Add(a + w); t.Add(a + w + 1);
                }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetTriangles(t, 0);
            return m;
        }

        /// <summary>Unit half-span ray facing +z. Colour: r = wing span weight, g = along tail, b = head fins.</summary>
        static Mesh RayBody()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var tri = new List<int>();

            const int S = 56, C = 14;
            for (int side = 1; side >= -1; side -= 2)
            {
                int start = v.Count;
                for (int i = 0; i <= S; i++)
                    for (int j = 0; j <= C; j++)
                    {
                        float s = i * 2f / S - 1f, a = Mathf.Abs(s), c = j / (float)C;
                        float le = 0.55f * (1f - Mathf.Pow(a, 1.8f)) - 0.35f * Mathf.Pow(a, 1.5f);
                        float te = -0.55f + 0.175f * Mathf.Sin(Mathf.PI * a) + 0.2f * a;
                        float thick = 0.115f * Mathf.Pow(1f - a, 1.5f) + 0.045f * Mathf.Exp(-a * a * 60f);
                        float foil = Mathf.Sqrt(c) * (1f - c) * 2.6f;
                        v.Add(new Vector3(s, side * (side > 0 ? 1f : 0.55f) * thick * foil, Mathf.Lerp(le, te, c)));
                        uv.Add(new Vector2(s, c)); col.Add(new Color(a, 0, 0, 1));
                        if (i == S || j == C) continue;
                        int q = start + i * (C + 1) + j;
                        if (side > 0) tri.AddRange(new[] { q, q + C + 1, q + 1, q + 1, q + C + 1, q + C + 2 });
                        else tri.AddRange(new[] { q, q + 1, q + C + 1, q + 1, q + C + 2, q + C + 1 });
                    }
            }

            void Tube(System.Func<float, Vector3> path, System.Func<float, Vector2> radius, int rings, System.Func<float, Color> tint)
            {
                const int sides = 8;
                int start = v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float f = i / (float)rings;
                    Vector3 p = path(f), d = (path(Mathf.Min(f + 0.01f, 1f)) - path(Mathf.Max(f - 0.01f, 0f))).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, d).normalized, up = Vector3.Cross(d, right);
                    Vector2 r = radius(f);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k * Mathf.PI * 2f / sides;
                        v.Add(p + right * (Mathf.Cos(a) * r.x) + up * (Mathf.Sin(a) * r.y));
                        uv.Add(new Vector2(0.3f, 0.5f)); col.Add(tint(f));
                        if (i == rings || k == sides) continue;
                        int q = start + i * (sides + 1) + k;
                        tri.AddRange(new[] { q, q + 1, q + sides + 1, q + 1, q + sides + 2, q + sides + 1 });
                    }
                }
            }
            Tube(f => new Vector3(0, 0.012f, Mathf.Lerp(-0.42f, -2.0f, f)), f => Vector2.one * Mathf.Lerp(0.030f, 0.004f, f), 28, f => new Color(0, f, 0, 1));
            for (int s = -1; s <= 1; s += 2)
            {
                int side = s;
                Tube(f => new Vector3(side * (0.15f - 0.05f * f * f), -0.02f * f, Mathf.Lerp(0.44f, 0.80f, f)),
                    f => new Vector2(0.018f, 0.055f) * (1f - f * 0.85f), 10, f => new Color(0, 0, f, 1));
            }

            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 5f);
            return m;
        }

        /// <summary>Six-point hull with flat faces and v running up its height for the glyph band.</summary>
        static void Block(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3[] c)
        {
            int[][] faces = { new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 }, new[] { 4, 7, 6, 5 }, new[] { 0, 1, 2, 3 } };
            for (int f = 0; f < 6; f++)
            {
                int b = v.Count;
                for (int k = 0; k < 4; k++) v.Add(c[faces[f][k]]);
                uv.AddRange(f < 4 ? new[] { new Vector2(f, 0), new Vector2(f, 1), new Vector2(f + 1, 1), new Vector2(f + 1, 0) }
                                  : new[] { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero });
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
        }

        static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<int> t)
        {
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh Monolith(int seed)
        {
            var rng = new System.Random(seed * 31 + 5);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int layers = 5;
            Vector3[] Ring(float y, float taper, float twist)
            {
                var r = new Vector3[4];
                for (int k = 0; k < 4; k++)
                {
                    float a = Mathf.PI * (0.25f + 0.5f * k) + twist;
                    r[k] = new Vector3(Mathf.Cos(a) * taper, y, Mathf.Sin(a) * taper * 0.62f);
                }
                return r;
            }
            Vector3[] low = Ring(0f, 1f, 0f);
            for (int i = 1; i <= layers; i++)
            {
                float f = i / (float)layers;
                Vector3[] high = Ring(f, Mathf.Lerp(1f, 0.58f, f) + R(-0.03f, 0.03f), f * R(0f, 0.12f));
                if (i == layers) for (int k = 0; k < 4; k++) high[k].y += R(-0.13f, 0.06f);   // broken crown
                int b = v.Count;
                Block(v, uv, t, new[] { low[0], low[1], low[2], low[3], high[0], high[1], high[2], high[3] });
                for (int k = b; k < v.Count; k++) if (uv[k] != Vector2.zero || k - b < 16) uv[k] = new Vector2(uv[k].x, v[k].y);
                low = high;
            }
            return Finish(v, uv, t);
        }

        static Mesh GateRing()
        {
            var rng = new System.Random(77);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int n = 34;
            for (int i = 0; i < n; i++)
            {
                if (i == 11 || i == 12) continue;   // a bite out of the crown
                float a0 = (i + 0.035f) * Mathf.PI * 2f / n, a1 = (i + 0.965f) * Mathf.PI * 2f / n;
                float inner = 0.90f + R(-0.008f, 0.008f), outer = 1.09f + R(-0.018f, 0.03f), depth = 0.085f + R(-0.008f, 0.008f), shift = R(-0.008f, 0.008f);
                Vector3 P(float a, float r, float z) => new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z + shift);
                int b = v.Count;
                Block(v, uv, t, new[]
                {
                    P(a0, inner, -depth), P(a0, inner, depth), P(a1, inner, depth), P(a1, inner, -depth),
                    P(a0, outer, -depth), P(a0, outer, depth), P(a1, outer, depth), P(a1, outer, -depth),
                });
                // Glyph band runs round the ring on both faces: u along the arc, v from inner to outer edge.
                for (int k = b; k < v.Count; k++)
                {
                    int face = (k - b) / 4;
                    float ang = Mathf.Atan2(v[k].y, v[k].x); if (ang < a0 - 0.1f) ang += Mathf.PI * 2f;
                    float rad = new Vector2(v[k].x, v[k].y).magnitude;
                    uv[k] = face == 1 || face == 3 ? new Vector2(ang * n * 1.5f / Mathf.PI, Mathf.InverseLerp(0.90f, 1.09f, rad)) : Vector2.zero;
                }
            }
            return Finish(v, uv, t);
        }

        /// <summary>One rib: base at the origin, curving up and over toward +x. Unit size reaches the animal's midline.</summary>
        static Mesh Rib()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const int rings = 26, sides = 9;
            Vector3 P(float f) { float a = f * 2.0f; return new Vector3(0.98f - Mathf.Cos(a) * 0.98f - 0.16f * Mathf.Sin(a * 1.3f), Mathf.Sin(a * 0.92f) * 1.15f, f * f * 0.22f); }
            for (int i = 0; i <= rings; i++)
            {
                float f = i / (float)rings;
                Vector3 d = (P(f + 0.01f) - P(f - 0.01f)).normalized, right = Vector3.Cross(Vector3.forward, d).normalized, up = Vector3.Cross(d, right);
                float r = 0.046f * Mathf.Pow(1f - f, 0.6f) + 0.03f * Mathf.Exp(-f * 14f);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    v.Add(P(f) + right * (Mathf.Cos(a) * r) + up * (Mathf.Sin(a) * r * 1.7f));
                    uv.Add(new Vector2(k / (float)sides, 0f));
                    if (i == rings || k == sides) continue;
                    int q = i * (sides + 1) + k;
                    t.AddRange(new[] { q, q + sides + 1, q + 1, q + 1, q + sides + 1, q + sides + 2 });
                }
            }
            return Finish(v, uv, t);
        }

        // ---- texture ----

        static float Lattice(int x, int y, int period, int seed)
        {
            x = (x % period + period) % period; y = (y % period + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695040);
            h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16;
            return (h & 0xffffff) / (float)0xffffff;
        }

        static float TileNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10); fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            return Mathf.Lerp(Mathf.Lerp(Lattice(ix, iy, period, seed), Lattice(ix + 1, iy, period, seed), fx),
                              Mathf.Lerp(Lattice(ix, iy + 1, period, seed), Lattice(ix + 1, iy + 1, period, seed), fx), fy);
        }

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < octaves; o++) { sum += TileNoise(u, v, period << o, seed + o) * amp; norm += amp; amp *= 0.5f; }
            return sum / norm;
        }

        static Texture2D Detail()
        {
            const int n = 512;
            var h = new float[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float warp = Fbm(u, v, 4, 3, 7) * 9f + Fbm(u, v, 13, 2, 19) * 1.6f;
                    float s = Mathf.Sin((v * 15f + u * 3f) * Mathf.PI * 2f + warp);
                    h[y * n + x] = (1f - Mathf.Pow(Mathf.Abs(Mathf.Sin((v * 15f + u * 3f) * Mathf.PI + warp * 0.5f)), 0.8f)) * (0.55f + 0.45f * Fbm(u, v, 6, 2, 41)) + s * 0.1f;
                }
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n], dy = h[(y + 1) % n * n + x] - h[(y + n - 1) % n * n + x];
                    float u = x / (float)n, v = y / (float)n;
                    px[y * n + x] = new Color(0.5f + dx * 2.6f, 0.5f + dy * 2.6f, Mathf.Clamp01((Fbm(u, v, 5, 6, 101) - 0.5f) * 1.7f + 0.5f), Lattice(x, y, n, 9));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
