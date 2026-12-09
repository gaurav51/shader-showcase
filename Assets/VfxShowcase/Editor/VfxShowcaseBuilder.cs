using System.Collections.Generic;
using System.IO;
using ShaderShowcase;
using ShaderShowcase.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using PSS = UnityEngine.ParticleSystemVertexStream;

namespace VfxShowcase.EditorTools
{
    /// <summary>
    /// Builds the "VfxShowcase" scene: a night arena with twenty-four effect stations on three
    /// rings around a script-driven galaxy, all particle systems, materials and meshes generated in code.
    /// Menu: Tools > VFX Showcase > Build VFX Scene
    /// </summary>
    public static partial class VfxShowcaseBuilder
    {
        const string Root = "Assets/VfxShowcase";
        const string GenDir = Root + "/Generated";
        const string MeshDir = GenDir + "/Meshes";
        const string MatDir = GenDir + "/Materials";
        public const string ScenePath = "Assets/Scenes/VfxShowcase.unity";

        const float RingRadius = 12.5f;
        const float ArenaRadius = 42f;
        const float OuterRadius = 21.5f;

        static readonly List<PSS> BillboardStreams = new List<PSS> { PSS.Position, PSS.Color, PSS.UV, PSS.AgePercent, PSS.StableRandomX };
        static readonly List<PSS> MeshStreams = new List<PSS> { PSS.Position, PSS.Normal, PSS.Color, PSS.UV, PSS.AgePercent, PSS.StableRandomX };

        static Mesh s_Quad, s_Cube, s_Sphere, s_Gem, s_Cylinder;
        static Light s_LightTemplate;

        [MenuItem("Tools/VFX Showcase/Build VFX Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/VFX Showcase/Open VFX Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Build()
        {
            EnsureFolder(GenDir);
            EnsureFolder(MeshDir);
            EnsureFolder(MatDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- Meshes ----------
            s_Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            s_Cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            s_Sphere = SaveAsset(MeshGen.UVSphere(64, 32, 0.5f), MeshDir + "/Sphere.asset");
            s_Cylinder = SaveAsset(MeshGen.Cylinder(64, 0.5f, 1f), MeshDir + "/Cylinder.asset");
            s_Gem = SaveAsset(MeshGen.Gem(6, 0.32f, 0.15f, 1.0f, 0.25f), MeshDir + "/Shard.asset");
            var arenaDisc = SaveAsset(MeshGen.Cylinder(160, 0.5f, 1f), MeshDir + "/ArenaDisc.asset");
            var edgeRing = SaveAsset(MeshGen.Torus(1f, 0.008f, 240, 8, flat: true), MeshDir + "/EdgeRing.asset");
            var thinRing = SaveAsset(MeshGen.Torus(1f, 0.025f, 160, 10, flat: true), MeshDir + "/ThinRing.asset");
            var coreRing = SaveAsset(MeshGen.Torus(1f, 0.06f, 96, 16), MeshDir + "/CoreRing.asset");
            var tube = SaveAsset(MeshGen.Lathe(t => 1f, 1f, 24, 64), MeshDir + "/OpenTube.asset");
            var funnel = SaveAsset(MeshGen.Lathe(t => 0.22f + 1.75f * Mathf.Pow(t, 1.7f), 1f, 48, 64), MeshDir + "/TornadoFunnel.asset");
            var funnelInner = SaveAsset(MeshGen.Lathe(t => 0.12f + 1.05f * Mathf.Pow(t, 1.9f), 1f, 48, 48), MeshDir + "/TornadoFunnelInner.asset");
            var obelisk = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(0.55f, 0.32f, t) * (t > 0.93f ? Mathf.Lerp(1f, 0.6f, (t - 0.93f) / 0.07f) : 1f), 1f, 24, 6), MeshDir + "/Obelisk.asset");

            // ---------- Shared materials ----------
            var mSky = M("VfxShowcase/NebulaSky", "NebulaSky");
            var mFloor = M("VfxShowcase/ArenaFloor", "ArenaFloor", m => m.SetFloat("_Radius", 0.5f));
            var mStone = SaveAsset(LitMat(new Color(0.07f, 0.065f, 0.085f), 0.2f, 0.55f), MatDir + "/DarkStone.mat");
            var mMetal = SaveAsset(LitMat(new Color(0.25f, 0.24f, 0.28f), 1f, 0.7f), MatDir + "/DarkMetal.mat");
            var mRock = SaveAsset(LitMat(new Color(0.12f, 0.1f, 0.09f), 0f, 0.2f), MatDir + "/Rock.mat");
            var mWood = SaveAsset(LitMat(new Color(0.12f, 0.07f, 0.04f), 0f, 0.2f, new Color(0.12f, 0.025f, 0.005f)), MatDir + "/CharredLog.mat");

            // ---------- Environment ----------
            RenderSettings.skybox = mSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.15f, 0.3f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.08f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.03f, 0.03f, 0.05f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 128;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0065f;
            RenderSettings.fogColor = new Color(0.07f, 0.04f, 0.1f);

            var moon = new GameObject("Moon (Directional Light)").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.6f, 0.68f, 1f);
            moon.intensity = 0.55f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.7f;
            moon.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            RenderSettings.sun = moon;

            s_LightTemplate = BuildLightTemplate();

            // ---------- Arena ----------
            var arena = new GameObject("Arena").transform;
            var floor = Spawn("Arena Floor", arenaDisc, mFloor, arena, new Vector3(0, -0.5f, 0), new Vector3(ArenaRadius * 2f, 1f, ArenaRadius * 2f));
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var col = new GameObject("Floor Collider").AddComponent<BoxCollider>();
            col.transform.SetParent(arena, false);
            col.center = new Vector3(0, -0.5f, 0);
            col.size = new Vector3(ArenaRadius * 2.2f, 1f, ArenaRadius * 2.2f);
            Spawn("Arena Plinth", arenaDisc, mStone, arena, new Vector3(0, -2.05f, 0), new Vector3(ArenaRadius * 2.08f, 3f, ArenaRadius * 2.08f));
            Spawn("Edge Trim", edgeRing, Emissive(new Color(0.3f, 0.6f, 2.2f), "EdgeTrim"), arena, new Vector3(0, 0.02f, 0), Vector3.one * (ArenaRadius - 0.15f));
            Spawn("Inner Trim", thinRing, Emissive(new Color(1.2f, 0.4f, 2.0f), "InnerTrim"), arena, new Vector3(0, 0.02f, 0), Vector3.one * 3.1f);

            var mSoulFire = M("VfxShowcase/ParticleFlame", "SoulFire", m => { m.SetFloat("_Intensity", 1.8f); m.SetFloat("_Additive", 0.9f); m.SetFloat("_TintStrength", 1f); m.SetColor("_TintColor", new Color(0.25f, 0.7f, 2.6f)); });
            var mSoulGlow = M("VfxShowcase/ParticleGlow", "SoulSpark", m => { m.SetColor("_Color", new Color(0.6f, 1.2f, 3f)); m.SetFloat("_Twinkle", 0.5f); });
            for (int i = 0; i < 8; i++)
            {
                // Obelisks stand on the rim between the third-ring stations, clear of every sight line.
                float ang = (22.5f + i * 45f) * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (ArenaRadius - 3f);
                var ob = Spawn("Obelisk", obelisk, mStone, arena, pos, new Vector3(1f, 4.2f, 1f));
                ob.transform.rotation = Quaternion.Euler(0, i * 17f, 0);
                var top = new GameObject("Brazier").transform;
                top.SetParent(arena, false);
                top.localPosition = pos + new Vector3(0, 4.25f, 0);
                BuildBrazierFire(top, mSoulFire, mSoulGlow);
                AddPointLight(top, new Vector3(0, 0.4f, 0), new Color(0.35f, 0.6f, 1f), 9f, 3.5f, flicker: true);
            }
            BuildAmbientMotes(arena);

            // ---------- Stations ----------
            var exhibits = new GameObject("Exhibits").transform;
            int order = 0;
            BuildGalaxy(exhibits, ref order, tube);
            BuildCampfire(Station(exhibits, 0, "Campfire", ref order,
                "Layered flames • lit smoke • embers with trails • spark bursts",
                "Two flame layers use a procedural teardrop sprite eroded by scrolling, domain-warped fbm, coloured by a black-body ramp as they age. Smoke puffs are lit by the moon with a fake sphere normal and glow orange from below. Embers swirl on curl-like noise and leave short trails; occasional sparks bounce off the stones.",
                4.6f, 12f, new Vector3(0, 0.9f, 0)), mRock, mWood);
            BuildExplosion(Station(exhibits, 1, "Explosion", ref order,
                "Flash • fireball • shockwave distortion • debris • scorch decal",
                "A timed sequence of systems synced to one loop: an HDR flash, an eroding fireball, a screen-space shockwave that refracts the scene with a chromatic fringe, bouncing sparks and burning debris, a lit smoke column glowing from within, and a scorch decal whose cracks cool from yellow to red. A light pulse lights the arena on every blast.",
                9f, 14f, new Vector3(0, 1.6f, 0)));
            BuildPlasmaCore(Station(exhibits, 2, "Plasma Core", ref order,
                "Plasma orb shader • re-striking lightning • inward particle suction • orbiting trails",
                "The orb layers domain-warped 3D noise, ridged filaments and a fresnel corona with a heartbeat pulse. Electric arcs re-aim many times a second between the core, four conductor pylons and the air. Sparks are pulled into the core from a shell while trailed motes orbit inside counter-rotating containment rings.",
                6.5f, 10f, new Vector3(0, 2.4f, 0)), mMetal, coreRing);
            BuildLightPillar(Station(exhibits, 3, "Holy Light Pillar", ref order,
                "Energy column • procedural magic circle • spiralling ribbons • rising motes",
                "Two open cylinders use 3D noise sampled on a circle (no seam) scrolling upward, fading where faces turn from the camera so the beam reads as volume. The rune circle is pure polar SDF maths with counter-rotating bands. Ribbons spiral up on orbital velocity with long trails; star-flared motes twinkle as they rise; ground ripples distort the floor.",
                8f, 6f, new Vector3(0, 2.6f, 0)), tube);
            BuildFireTornado(Station(exhibits, 4, "Fire Tornado", ref order,
                "Twisted fire funnel • orbital flame particles • whirling embers • dust skirt",
                "The funnel is a lathe mesh with the energy-column shader in fire-ramp mode, twisted with height and spun over time. Flame sprites ride orbital plus radial velocity so they spiral up and outward along the funnel; embers whirl faster with trails and a lit dust skirt churns at the base over a glowing scorch.",
                13f, 8f, new Vector3(0, 3.8f, 0)), funnel, funnelInner);
            BuildIceNova(Station(exhibits, 5, "Ice Nova", ref order,
                "Mesh-particle ice shards • refraction • noise shatter • frost mist",
                "Every few seconds three rings of crystal shards erupt from the ground. They are mesh particles whose shader refracts the scene, adds fresnel rim, sun glints and flecks, and finally shatters them by clipping 3D noise against an age threshold with a bright frost edge. Mist rolls outward, snow sparkles hang in the air and the rune circle flares.",
                8f, 18f, new Vector3(0, 1.2f, 0)));
            BuildMeteorShower(Station(exhibits, 6, "Meteor Shower", ref order,
                "Trails • birth sub-emitters • world collision • impact sub-emitters • particle lights",
                "Meteors are particles with ribbon trails that spawn smoke and fire along their path through birth sub-emitters. World collision against the floor kills them and fires impact sub-emitters: a flash that spawns real point lights, bouncing sparks, a dust burst, a shockwave ring and a glowing scorch mark.",
                12f, 16f, new Vector3(0, 2f, 0)));
            BuildFireworks(Station(exhibits, 7, "Fireworks", ref order,
                "Rockets • nested sub-emitters • inherited colour • crackle • particle lights",
                "Each rocket picks a colour, trails glitter on the way up and on death bursts into a shell of stars that inherit its colour, slow down with drag, fall under gravity and leave short trails. Dying stars crackle into white glints. The burst's lights module spawns coloured point lights that wash over the glossy floor.",
                12f, -28f, new Vector3(0, 9f, 0)));
            BuildOuterStations(exhibits, ref order, mStone, mMetal, mRock, mWood);
            BuildThirdStations(exhibits, ref order, mStone, mMetal, mRock, mWood);

            // ---------- Camera, post FX, HUD ----------
            var camGo = new GameObject("Showcase Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.requiresDepthTexture = true;
            camData.requiresColorTexture = true;
            camData.stopNaN = true;
            var showcaseCam = camGo.AddComponent<ShowcaseCamera>();
            showcaseCam.overviewPivot = new Vector3(0f, 3.5f, 0f);
            showcaseCam.overviewDistance = 70f;
            showcaseCam.overviewPitch = 30f;
            showcaseCam.autoTourSecondsPerExhibit = 9f;
            camGo.transform.position = new Vector3(-26f, 36f, -60f);
            camGo.transform.LookAt(new Vector3(0, 3f, 0));

            var hud = new GameObject("Showcase HUD").AddComponent<ShowcaseHUD>();
            hud.showcaseCamera = showcaseCam;
            hud.heading = "VFX & PARTICLES";

            var volGo = new GameObject("Global Volume (Post FX)");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile();

            // Real-time reflection probe so the glossy floor mirrors the effects (one face per frame).
            var probeGo = new GameObject("Realtime Reflection Probe");
            probeGo.transform.position = new Vector3(0, 4f, 0);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 256;
            probe.hdr = true;
            probe.boxProjection = true;
            probe.size = new Vector3(ArenaRadius * 2f, 24f, ArenaRadius * 2f);
            probe.center = new Vector3(0, 6f, 0);
            probe.intensity = 1f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;

            // ---------- Save + lighting ----------
            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            BakeEnvironment();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[VfxShowcase] Built " + ScenePath + " - press Play to see the effects.");
        }

        // ------------------------------------------------------------------ stations

        static Transform Station(Transform parent, int index, string title, ref int order, string tech, string desc, float focusDist, float focusPitch, Vector3 focusOffset)
        {
            return StationAt(parent, 90f + index * 45f, RingRadius, title, ref order, tech, desc, focusDist, focusPitch, focusOffset);
        }

        static Transform StationAt(Transform parent, float angleDeg, float radius, string title, ref int order, string tech, string desc, float focusDist, float focusPitch, Vector3 focusOffset)
        {
            float ang = angleDeg * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            var go = new GameObject("Exhibit - " + title);
            go.transform.SetParent(parent, false);
            go.transform.position = outward * radius;
            go.transform.rotation = Quaternion.LookRotation(outward); // local +Z faces the viewer
            var ex = go.AddComponent<ShowcaseExhibit>();
            ex.order = order++;
            ex.title = title;
            ex.technique = tech;
            ex.description = desc;
            ex.focusDistance = focusDist;
            ex.focusPitch = focusPitch;
            ex.focusOffset = focusOffset;
            return go.transform;
        }

        // ---- Galaxy (centre) ----
        static void BuildGalaxy(Transform parent, ref int order, Mesh tube)
        {
            var go = new GameObject("Exhibit - Particle Galaxy");
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            var ex = go.AddComponent<ShowcaseExhibit>();
            ex.order = order++;
            ex.title = "Particle Galaxy";
            ex.technique = "Script-driven particles • density-wave spiral • 14k stars";
            ex.description = "Stars are placed by script every frame with SetParticles. Each one orbits on an ellipse, and each ellipse is rotated slightly more than the one inside it, so the orbits crowd into two stable spiral arms while inner stars still race ahead of outer ones. Colour runs from a warm bulge to blue arms with pink star-forming knots; faint nebula glows follow the arms.";
            ex.focusDistance = 13f;
            ex.focusPitch = 30f;
            ex.focusOffset = new Vector3(0, 7.5f, 0);

            var mDais = SaveAsset(LitMat(new Color(0.08f, 0.07f, 0.1f), 0.6f, 0.8f), MatDir + "/Dais.mat");
            Spawn("Dais", s_Cylinder, mDais, go.transform, new Vector3(0, 0.15f, 0), new Vector3(5.2f, 0.3f, 5.2f));
            var circle = Spawn("Projector Circle", s_Quad, M("VfxShowcase/MagicCircle", "GalaxyCircle", m =>
            {
                m.SetColor("_Color", new Color(0.9f, 0.45f, 2.4f));
                m.SetColor("_AccentColor", new Color(0.4f, 0.9f, 2.5f));
                m.SetFloat("_StarPoints", 8f);
                m.SetFloat("_RuneCount", 32f);
            }), go.transform, new Vector3(0, 0.31f, 0), Vector3.one * 4.8f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var beam = Spawn("Projector Beam", tube, M("VfxShowcase/EnergyColumn", "ProjectorBeam", m =>
            {
                m.SetColor("_ColorA", new Color(0.25f, 0.15f, 0.7f));
                m.SetColor("_ColorB", new Color(0.6f, 0.5f, 2f));
                m.SetFloat("_Intensity", 0.35f);
                m.SetVector("_StreakScale", new Vector4(4f, 0.5f, 0, 0));
                m.SetFloat("_TopFade", 0.8f);
            }), go.transform, new Vector3(0, 0.3f, 0), new Vector3(1.1f, 6.5f, 1.1f));
            NoShadows(beam);
            AddPointLight(go.transform, new Vector3(0, 1.2f, 0), new Color(0.6f, 0.4f, 1f), 9f, 5f);

            var g = new GameObject("Galaxy").transform;
            g.SetParent(go.transform, false);
            g.localPosition = new Vector3(0, 7.5f, 0);
            g.localRotation = Quaternion.Euler(22f, 0f, 10f);
            AddSpinner(g.gameObject, Vector3.zero, 0.15f);

            var mStar = M("VfxShowcase/ParticleGlow", "GalaxyStar", m =>
            {
                m.SetColor("_Color", new Color(2f, 2f, 2f));
                m.SetFloat("_CoreSharpness", 9f);
                m.SetFloat("_CoreBoost", 2.2f);
                m.SetFloat("_Halo", 0.35f);
                m.SetFloat("_WhiteCore", 0.5f);
                m.SetFloat("_Twinkle", 0.35f);
            });
            var mNeb = M("VfxShowcase/ParticleGlow", "GalaxyNebula", m =>
            {
                m.SetColor("_Color", new Color(2f, 2f, 2f));
                m.SetFloat("_CoreSharpness", 2.2f);
                m.SetFloat("_CoreBoost", 0.45f);
                m.SetFloat("_Halo", 0.25f);
                m.SetFloat("_HaloFalloff", 2.5f);
                m.SetFloat("_WhiteCore", 0f);
                m.SetFloat("_SoftDistance", 1f);
            });
            var stars = PS("Stars", g, Vector3.zero, mStar);
            var nebula = PS("Nebula Glow", g, Vector3.zero, mNeb);
            foreach (var p in new[] { stars, nebula })
            {
                var main = p.main;
                main.startLifetime = 1e6f;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = p.emission; em.enabled = false;
                var sh = p.shape; sh.enabled = false;
                p.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            nebula.GetComponent<ParticleSystemRenderer>().sortingFudge = 20f;
            var gal = g.gameObject.AddComponent<VfxGalaxy>();
            gal.stars = stars;
            gal.nebula = nebula;
        }

        // ---- 1. Campfire ----
        static void BuildCampfire(Transform st, Material mRock, Material mWood)
        {
            // Stone ring and logs.
            var rnd = new System.Random(3);
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2f;
                float s = 0.32f + (float)rnd.NextDouble() * 0.14f;
                var r = Spawn("Stone", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * 1.05f, s * 0.25f, Mathf.Sin(a) * 1.05f), new Vector3(s * 1.4f, s, s * 1.1f));
                r.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg + (float)rnd.NextDouble() * 30f, 0);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * 360f + 15f;
                var log = Spawn("Log", s_Cylinder, mWood, st, Vector3.zero, new Vector3(0.18f, 1.05f, 0.18f));
                log.transform.localRotation = Quaternion.Euler(0, a, 58f);
                log.transform.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(-0.32f, 0.33f, 0);
            }
            var bed = Spawn("Ember Bed", s_Quad, M("VfxShowcase/ScorchMark", "EmberBed", m => { m.SetFloat("_Darkness", 0.85f); }),
                st, new Vector3(0, 0.012f, 0), Vector3.one * 2.1f);
            bed.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(bed);

            var mFlame = M("VfxShowcase/ParticleFlame", "CampFlame", m => { m.SetFloat("_Intensity", 1.5f); m.SetFloat("_Additive", 0.6f); m.SetFloat("_ErodeEnd", 0.85f); });
            var mFlameBase = M("VfxShowcase/ParticleFlame", "CampFlameBase", m =>
            {
                m.SetFloat("_Intensity", 1.25f); m.SetFloat("_Additive", 0.35f); m.SetFloat("_ErodeEnd", 0.7f); m.SetFloat("_NoiseScale", 2f);
            });
            var mSmoke = M("VfxShowcase/ParticleSmoke", "CampSmoke", m =>
            {
                m.SetColor("_Color", new Color(0.5f, 0.48f, 0.52f, 0.85f));
                m.SetColor("_GlowColor", new Color(3f, 1f, 0.25f));
                m.SetFloat("_GlowAgeFade", 0.45f);
            });
            var mEmber = M("VfxShowcase/ParticleGlow", "Ember", m => { m.SetColor("_Color", new Color(3f, 1.1f, 0.25f)); m.SetFloat("_Twinkle", 0.6f); m.SetFloat("_TwinkleSpeed", 14f); });
            var mEmberTrail = M("VfxShowcase/EnergyTrail", "EmberTrail", m => { m.SetColor("_Color", new Color(2.5f, 0.8f, 0.15f)); m.SetFloat("_NoiseAmount", 0.2f); });

            // Main flames.
            var f = PS("Flames", st, new Vector3(0, 0.1f, 0), mFlame);
            {
                var main = f.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                main.startSizeY = new ParticleSystem.MinMaxCurve(0.8f, 1.25f);
                main.startSizeZ = 1f;
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                main.maxParticles = 200;
                var em = f.emission; em.rateOverTime = 48f;
                Cone(f, 6f, 0.3f);
                var sol = f.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.7f, 0.25f, 1f, 1f, 0.45f));
                FadeInOut(f, Color.white, Color.white, 0.08f, 0.6f);
                var noise = f.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 1.4f; noise.scrollSpeed = 1f;
            }
            var fb = PS("Flame Base", st, new Vector3(0, 0.05f, 0), mFlameBase);
            {
                var main = fb.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.0f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                var em = fb.emission; em.rateOverTime = 22f;
                Cone(fb, 4f, 0.25f);
                FadeInOut(fb, new Color(1f, 0.85f, 0.7f), Color.white, 0.15f, 0.5f);
            }
            // Smoke.
            var sm = PS("Smoke", st, new Vector3(0, 1.3f, 0), mSmoke);
            {
                var main = sm.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 60;
                var em = sm.emission; em.rateOverTime = 6f;
                Cone(sm, 10f, 0.2f);
                var sol = sm.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 3.2f));
                var rol = sm.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                Velocity(sm, new Vector3(0.35f, 0.15f, -0.1f));
                FadeInOut(sm, Color.white, new Color(0.7f, 0.7f, 0.75f), 0.15f, 0.55f, 0.55f);
                var noise = sm.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.4f;
                sm.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;
            }
            // Embers with trails.
            var e = PS("Embers", st, new Vector3(0, 0.4f, 0), mEmber);
            {
                var main = e.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
                main.gravityModifier = -0.05f;
                var em = e.emission; em.rateOverTime = 16f;
                Cone(e, 20f, 0.35f);
                var noise = e.noise; noise.enabled = true; noise.strength = 1.1f; noise.frequency = 0.7f; noise.scrollSpeed = 0.4f; noise.octaveCount = 2;
                Gradient(e, new[] { (0f, new Color(1f, 0.9f, 0.6f)), (0.5f, new Color(1f, 0.5f, 0.2f)), (1f, new Color(0.8f, 0.15f, 0.05f)) }, new[] { (0f, 0f), (0.05f, 1f), (0.7f, 1f), (1f, 0f) });
                Trails(e, mEmberTrail, 0.8f, 0.07f, 0.6f);
                var r = e.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = -10f;
            }
            // Popping sparks that bounce on the stones.
            var sp = PS("Spark Pops", st, new Vector3(0, 0.3f, 0), mEmber);
            {
                var main = sp.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
                main.gravityModifier = 1f;
                main.duration = 2.3f;
                var em = sp.emission; em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.4f, 6, 14) { probability = 0.7f } });
                Cone(sp, 35f, 0.2f);
                Stretch(sp, 0.06f);
                Collide(sp, 0.45f, 0.2f);
                FadeInOut(sp, new Color(1f, 0.8f, 0.45f), new Color(1f, 0.3f, 0.1f), 0f, 0.7f);
            }
            AddPointLight(st, new Vector3(0, 0.9f, 0), new Color(1f, 0.55f, 0.22f), 9f, 7f, flicker: true);
        }

        // ---- 2. Explosion ----
        static void BuildExplosion(Transform st)
        {
            const float loop = 4.5f;
            const float t0 = 0.35f;
            var centre = new Vector3(0, 0.7f, 0);

            var mFlash = M("VfxShowcase/ParticleGlow", "ExplosionFlash", m => { m.SetColor("_Color", new Color(4f, 3f, 2f)); m.SetFloat("_CoreSharpness", 3f); m.SetFloat("_Halo", 1f); });
            var mFire = M("VfxShowcase/ParticleFlame", "ExplosionFire", m =>
            {
                m.SetFloat("_Intensity", 1.9f); m.SetFloat("_Additive", 0.3f); m.SetFloat("_NoiseScale", 1.8f);
                m.SetFloat("_ScrollSpeed", 0.6f); m.SetFloat("_ErodeEnd", 0.9f); m.SetFloat("_SoftDistance", 0.8f);
            });
            var mSmoke = M("VfxShowcase/ParticleSmoke", "ExplosionSmoke", m =>
            {
                m.SetColor("_Color", new Color(0.16f, 0.15f, 0.16f, 1f));
                m.SetColor("_GlowColor", new Color(5f, 1.6f, 0.3f));
                m.SetFloat("_GlowAgeFade", 0.3f);
                m.SetFloat("_Density", 1.8f);
            });
            var mSpark = M("VfxShowcase/ParticleGlow", "ExplosionSpark", m => { m.SetColor("_Color", new Color(3f, 1.4f, 0.4f)); m.SetFloat("_CoreSharpness", 6f); });
            var mWave = M("VfxShowcase/Shockwave", "ExplosionShockwave", m => { m.SetColor("_RimColor", new Color(2.5f, 1.2f, 0.4f)); m.SetFloat("_Strength", 0.07f); });
            var mAirWave = M("VfxShowcase/Shockwave", "ExplosionAirWave", m => { m.SetColor("_RimColor", new Color(0.6f, 0.4f, 0.2f)); m.SetFloat("_Strength", 0.05f); m.SetFloat("_RingRadius", 0.6f); });
            var mScorch = M("VfxShowcase/ScorchMark", "ExplosionScorch");
            var mDebrisTrail = M("VfxShowcase/EnergyTrail", "DebrisTrail", m => { m.SetColor("_Color", new Color(2.5f, 0.9f, 0.2f)); });
            var mDebris = SaveAsset(LitMat(new Color(0.1f, 0.08f, 0.07f), 0f, 0.3f, new Color(0.35f, 0.08f, 0.01f)), MatDir + "/DebrisChunk.mat");
            var mBlastRock = SaveAsset(LitMat(new Color(0.1f, 0.09f, 0.09f), 0f, 0.25f), MatDir + "/BlastRock.mat");

            // Crater: a permanent burnt patch ringed by broken rock.
            var crater = Spawn("Crater", s_Quad, M("VfxShowcase/ScorchMark", "ExplosionCrater", m =>
            {
                m.SetColor("_GlowColor", new Color(0.7f, 0.18f, 0.03f)); m.SetFloat("_Darkness", 0.92f);
            }), st, new Vector3(0, 0.012f, 0), Vector3.one * 3.6f);
            crater.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(crater);
            var rnd = new System.Random(5);
            for (int i = 0; i < 12; i++)
            {
                float a = (i + (float)rnd.NextDouble() * 0.5f) / 12f * Mathf.PI * 2f;
                float d = 1.9f + (float)rnd.NextDouble() * 0.5f;
                float s = 0.22f + (float)rnd.NextDouble() * 0.3f;
                var rock = Spawn("Blast Rock", s_Sphere, mBlastRock, st, new Vector3(Mathf.Cos(a) * d, s * 0.15f, Mathf.Sin(a) * d), new Vector3(s * 1.6f, s, s * 1.1f));
                rock.transform.localRotation = Quaternion.Euler((float)rnd.NextDouble() * 25f, a * Mathf.Rad2Deg, 0);
            }

            // Root keeps the loop time for the light.
            var root = PS("Explosion", st, centre, null);
            {
                var main = root.main; main.duration = loop;
                var em = root.emission; em.enabled = false;
                var sh = root.shape; sh.enabled = false;
                root.GetComponent<ParticleSystemRenderer>().enabled = false;
            }
            var rt = root.transform;

            var flash = PS("Flash", rt, Vector3.zero, mFlash);
            {
                var main = flash.main; main.duration = loop; main.startLifetime = 0.18f; main.startSpeed = 0f; main.startSize = 5f;
                Burst(flash, t0, 1);
                var sh = flash.shape; sh.enabled = false;
                var sol = flash.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 1.3f));
                FadeInOut(flash, Color.white, new Color(1f, 0.6f, 0.3f), 0f, 0.2f);
                flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }
            var fire = PS("Fireball", rt, Vector3.zero, mFire);
            {
                var main = fire.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.3f, 2.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(fire, t0, 22);
                var sh = fire.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.5f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(fire, 3.5f);
                var sol = fire.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.5f, 0.3f, 1.1f, 1f, 1.5f));
                Velocity(fire, new Vector3(0, 1.2f, 0));
                FadeInOut(fire, Color.white, new Color(1f, 0.55f, 0.35f), 0f, 0.6f);
                fire.GetComponent<ParticleSystemRenderer>().maxParticleSize = 2f;
            }
            var smoke = PS("Smoke Column", rt, Vector3.zero, mSmoke);
            {
                var main = smoke.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 3.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(smoke, t0 + 0.08f, 16);
                var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.6f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(smoke, 2.2f);
                Velocity(smoke, new Vector3(0, 1.4f, 0));
                var sol = smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2.2f));
                var rol = smoke.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
                FadeInOut(smoke, Color.white, new Color(0.6f, 0.6f, 0.6f), 0.05f, 0.5f, 0.9f);
                var r = smoke.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = 10f; r.maxParticleSize = 2f;
            }
            var sparks = PS("Sparks", rt, Vector3.zero, mSpark);
            {
                var main = sparks.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 13f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.gravityModifier = 1.2f;
                main.maxParticles = 300;
                Burst(sparks, t0, 110);
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.3f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(sparks, 0.8f);
                Stretch(sparks, 0.035f);
                Collide(sparks, 0.35f, 0.25f);
                FadeInOut(sparks, new Color(1f, 0.85f, 0.5f), new Color(1f, 0.25f, 0.05f), 0f, 0.6f);
                sparks.GetComponent<ParticleSystemRenderer>().sortingFudge = -10f;
            }
            var debris = PS("Burning Debris", rt, Vector3.zero, mDebris);
            {
                var main = debris.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 1.4f;
                Burst(debris, t0, 18);
                var sh = debris.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 50f; sh.radius = 0.3f; sh.rotation = new Vector3(-90f, 0, 0);
                var rol = debris.rotationOverLifetime; rol.enabled = true; rol.separateAxes = true;
                rol.x = new ParticleSystem.MinMaxCurve(-6f, 6f); rol.y = new ParticleSystem.MinMaxCurve(-6f, 6f); rol.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
                Collide(debris, 0.3f, 0.4f);
                var r = debris.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = s_Cube;
                r.SetActiveVertexStreams(new List<PSS> { PSS.Position, PSS.Normal, PSS.Color, PSS.UV });
                r.shadowCastingMode = ShadowCastingMode.On;
                Trails(debris, mDebrisTrail, 1f, 0.35f, 0.5f);
                var tr = debris.trails; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(0.12f, Curve(0f, 1f, 1f, 0f)); tr.sizeAffectsWidth = false;
            }
            var wave = PS("Ground Shockwave", rt, new Vector3(0, -0.62f, 0), mWave);
            {
                var main = wave.main; main.duration = loop; main.startLifetime = 0.7f; main.startSpeed = 0f; main.startSize = 9f;
                Burst(wave, t0, 1);
                var sh = wave.shape; sh.enabled = false;
                var sol = wave.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.08f, 1f));
                var r = wave.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            var air = PS("Air Shockwave", rt, Vector3.zero, mAirWave);
            {
                var main = air.main; main.duration = loop; main.startLifetime = 0.45f; main.startSpeed = 0f; main.startSize = 7f;
                Burst(air, t0, 1);
                var sh = air.shape; sh.enabled = false;
                var sol = air.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.1f, 1f));
                air.GetComponent<ParticleSystemRenderer>().maxParticleSize = 4f;
            }
            var scorch = PS("Scorch", rt, new Vector3(0, -0.68f, 0), mScorch);
            {
                var main = scorch.main; main.duration = loop; main.startLifetime = loop - 0.1f; main.startSpeed = 0f; main.startSize = 4.2f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(scorch, t0, 1);
                var sh = scorch.shape; sh.enabled = false;
                var r = scorch.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.sortingFudge = 50f; r.maxParticleSize = 4f;
            }

            var light = AddPointLight(st, centre + new Vector3(0, 0.6f, 0), new Color(1f, 0.6f, 0.3f), 16f, 0f);
            var pulse = light.gameObject.AddComponent<VfxPulse>();
            pulse.sync = root;
            pulse.targetLight = light;
            pulse.lightIntensity = 40f;
            pulse.curve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(t0 - 0.01f, 0f), new Keyframe(t0 + 0.03f, 1f), new Keyframe(t0 + 0.35f, 0.3f), new Keyframe(t0 + 1.5f, 0.06f), new Keyframe(loop - 0.4f, 0f), new Keyframe(loop, 0f));
            AddPointLight(st, new Vector3(0, 0.3f, 0), new Color(1f, 0.35f, 0.1f), 3f, 1.2f); // residual glow
        }

        // ---- 3. Plasma core ----
        static void BuildPlasmaCore(Transform st, Material mMetal, Mesh coreRing)
        {
            var centre = new Vector3(0, 2.4f, 0);
            var mOrb = M("VfxShowcase/PlasmaOrb", "PlasmaOrb", m =>
            {
                m.SetColor("_CoreColor", new Color(1.1f, 0.85f, 1.7f)); m.SetColor("_PlasmaColor", new Color(0.45f, 0.18f, 1.6f));
                m.SetColor("_FilamentColor", new Color(0.7f, 1.0f, 2.8f)); m.SetColor("_RimColor", new Color(0.25f, 0.45f, 2f));
            });
            var mShell = M("VfxShowcase/PlasmaOrb", "PlasmaShell", m => { m.SetFloat("_ShellOnly", 1f); m.SetColor("_RimColor", new Color(0.35f, 0.5f, 2.4f)); });
            var mArc = M("ShaderShowcase/ElectricArc", "PlasmaArc", m => { m.SetColor("_GlowColor", new Color(0.6f, 0.5f, 3.2f)); m.SetFloat("_Bolts", 2f); });
            var mRingGlow = SaveAsset(LitMat(new Color(0.22f, 0.2f, 0.26f), 1f, 0.78f, new Color(0.06f, 0.035f, 0.25f)), MatDir + "/ContainmentRing.mat");
            var mSuck = M("VfxShowcase/ParticleGlow", "PlasmaSuck", m => { m.SetColor("_Color", new Color(0.8f, 0.9f, 3f)); m.SetFloat("_CoreSharpness", 8f); });
            var mMote = M("VfxShowcase/ParticleGlow", "PlasmaMote", m => { m.SetColor("_Color", new Color(1.5f, 0.6f, 3f)); m.SetFloat("_Flare", 0.6f); });
            var mMoteTrail = M("VfxShowcase/EnergyTrail", "PlasmaTrail", m => { m.SetColor("_Color", new Color(0.9f, 0.5f, 3f)); m.SetFloat("_NoiseAmount", 0.7f); });

            // Pedestal + circle.
            Spawn("Pedestal", s_Cylinder, mMetal, st, new Vector3(0, 0.2f, 0), new Vector3(2.4f, 0.4f, 2.4f));
            Spawn("Pedestal Trim", s_Cylinder, Emissive(new Color(0.25f, 0.15f, 1.4f), "PlasmaTrim"), st, new Vector3(0, 0.41f, 0), new Vector3(0.7f, 0.02f, 0.7f));
            var circle = Spawn("Circle", s_Quad, M("VfxShowcase/MagicCircle", "PlasmaCircle", m =>
            {
                m.SetColor("_Color", new Color(0.5f, 0.4f, 2.2f)); m.SetColor("_AccentColor", new Color(0.4f, 1.2f, 2.5f)); m.SetFloat("_RotateSpeed", 0.4f); m.SetFloat("_StarPoints", 4f);
            }), st, new Vector3(0, 0.02f, 0), Vector3.one * 5.4f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);

            var orb = Spawn("Plasma Orb", s_Sphere, mOrb, st, centre, Vector3.one * 1.1f);
            var shell = Spawn("Plasma Shell", s_Sphere, mShell, st, centre, Vector3.one * 1.55f);
            NoShadows(orb); NoShadows(shell);
            AddSpinner(orb, new Vector3(0, 25f, 0), 0.08f);

            var r1 = Spawn("Containment Ring", coreRing, mRingGlow, st, centre, Vector3.one * 1.15f);
            AddSpinner(r1, new Vector3(40f, 0, 0), 0f);
            var r2 = Spawn("Containment Ring", coreRing, mRingGlow, st, centre, Vector3.one * 1.32f);
            r2.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            AddSpinner(r2, new Vector3(0, -55f, 0), 0f, Space.World);
            var r3 = Spawn("Containment Ring", coreRing, mRingGlow, st, centre, Vector3.one * 1.48f);
            r3.transform.localRotation = Quaternion.Euler(60f, 0, 0);
            AddSpinner(r3, new Vector3(0, 0, 30f), 0f);

            // Conductor pylons.
            var conductors = new List<Transform>();
            var mTip = M("VfxShowcase/IceShard", "PylonTip", m => { m.SetFloat("_Static", 1f); m.SetColor("_Tint", new Color(0.8f, 0.7f, 1.2f)); m.SetColor("_RimColor", new Color(1.2f, 0.6f, 3f)); });
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.35f;
                Spawn("Pylon", s_Cylinder, mMetal, st, p + new Vector3(0, 1.1f, 0), new Vector3(0.22f, 2.2f, 0.22f));
                Spawn("Pylon Coil", coreRing, mRingGlow, st, p + new Vector3(0, 1.6f, 0), Vector3.one * 0.2f);
                Spawn("Pylon Coil", coreRing, mRingGlow, st, p + new Vector3(0, 1.9f, 0), Vector3.one * 0.17f);
                var tip = Spawn("Pylon Tip", s_Gem, mTip, st, p + new Vector3(0, 2.25f, 0), Vector3.one * 0.6f);
                conductors.Add(tip.transform);
            }

            // Arcs.
            var arcRoot = new GameObject("Arcs").transform;
            arcRoot.SetParent(st, false);
            var arcs = new List<Transform>();
            for (int i = 0; i < 5; i++)
            {
                var q = Spawn("Arc", s_Quad, mArc, arcRoot, centre, Vector3.one);
                NoShadows(q);
                arcs.Add(q.transform);
            }
            var orbCentre = new GameObject("Orb Centre").transform;
            orbCentre.SetParent(st, false);
            orbCentre.localPosition = centre;
            var zap = arcRoot.gameObject.AddComponent<VfxArcZapper>();
            zap.source = orbCentre;
            zap.conductors = conductors.ToArray();
            zap.arcs = arcs.ToArray();
            zap.strayRadius = 1.5f;
            zap.flashLight = AddPointLight(st, centre, new Color(0.55f, 0.5f, 1f), 11f, 6f);
            zap.flashIntensity = 9f;

            // Sparks pulled into the core.
            var suck = PS("Inflow", st, centre, mSuck);
            {
                var main = suck.main;
                main.startLifetime = 0.9f;
                main.startSpeed = -2.4f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = suck.emission; em.rateOverTime = 70f;
                var sh = suck.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 2.3f; sh.radiusThickness = 0f;
                Stretch(suck, 0.06f);
                FadeInOut(suck, new Color(0.6f, 0.7f, 1f), Color.white, 0.25f, 0.9f);
            }
            // Orbiting motes with trails.
            var motes = PS("Orbiting Motes", st, centre, mMote);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = motes.emission; em.rateOverTime = 6f;
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.95f; sh.radiusThickness = 0f;
                var vol = motes.velocityOverLifetime;
                vol.orbitalX = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
                vol.orbitalY = new ParticleSystem.MinMaxCurve(2.4f, 3.2f);
                vol.orbitalZ = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
                vol.enabled = true; // after the curves, so the modes never mismatch mid-setup
                FadeInOut(motes, Color.white, new Color(0.6f, 0.8f, 1f), 0.1f, 0.8f);
                Trails(motes, mMoteTrail, 1f, 0.3f, 0.7f);
            }
        }

        // ---- 4. Holy light pillar ----
        static void BuildLightPillar(Transform st, Mesh tube)
        {
            var mCircle = M("VfxShowcase/MagicCircle", "HolyCircle", m =>
            {
                m.SetColor("_Color", new Color(2.2f, 1.6f, 0.6f)); m.SetColor("_AccentColor", new Color(2.6f, 2.4f, 1.6f)); m.SetFloat("_RotateSpeed", 0.1f);
            });
            var mInner = M("VfxShowcase/EnergyColumn", "HolyBeamInner", m =>
            {
                m.SetColor("_ColorA", new Color(1.2f, 0.75f, 0.25f)); m.SetColor("_ColorB", new Color(2.2f, 1.6f, 0.8f));
                m.SetFloat("_Intensity", 0.32f); m.SetFloat("_ScrollSpeed", 2.2f); m.SetFloat("_FacingPower", 1.8f);
                m.SetVector("_StreakScale", new Vector4(2.5f, 0.35f, 0, 0)); m.SetFloat("_Contrast", 2.2f);
            });
            var mOuter = M("VfxShowcase/EnergyColumn", "HolyBeamOuter", m =>
            {
                m.SetColor("_ColorA", new Color(0.45f, 0.3f, 0.08f)); m.SetColor("_ColorB", new Color(1.2f, 0.8f, 0.3f));
                m.SetFloat("_Intensity", 0.3f); m.SetFloat("_ScrollSpeed", 1.2f); m.SetFloat("_FacingPower", 2.5f); m.SetFloat("_Twist", 1.5f);
                m.SetVector("_StreakScale", new Vector4(3.5f, 0.25f, 0, 0)); m.SetFloat("_Contrast", 3f);
            });
            var mMote = M("VfxShowcase/ParticleGlow", "HolyMote", m => { m.SetColor("_Color", new Color(3f, 2.4f, 1.2f)); m.SetFloat("_Flare", 1.2f); m.SetFloat("_Twinkle", 0.8f); });
            var mRibbon = M("VfxShowcase/EnergyTrail", "HolyRibbon", m => { m.SetColor("_Color", new Color(2.6f, 1.9f, 0.8f)); m.SetFloat("_NoiseAmount", 0.4f); m.SetFloat("_CorePower", 3f); });
            var mRipple = M("VfxShowcase/Shockwave", "HolyRipple", m => { m.SetColor("_RimColor", new Color(1.6f, 1.2f, 0.5f)); m.SetFloat("_Strength", 0.03f); m.SetFloat("_WidthStart", 0.2f); m.SetFloat("_WidthEnd", 0.08f); });

            var circle = Spawn("Holy Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0), Vector3.one * 5.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var inner = Spawn("Beam Inner", tube, mInner, st, Vector3.zero, new Vector3(0.55f, 16f, 0.55f));
            var outer = Spawn("Beam Outer", tube, mOuter, st, Vector3.zero, new Vector3(1.35f, 13f, 1.35f));
            NoShadows(inner); NoShadows(outer);

            var motes = PS("Rising Motes", st, Vector3.zero, mMote);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                main.maxParticles = 300;
                var em = motes.emission; em.rateOverTime = 40f;
                var sh = motes.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.2f; sh.radiusThickness = 0.8f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = motes.velocityOverLifetime;
                vol.x = new ParticleSystem.MinMaxCurve(0f, 0f); vol.y = new ParticleSystem.MinMaxCurve(0.8f, 2.4f); vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vol.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f); vol.orbitalY = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); vol.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                vol.enabled = true; // after the curves, so the modes never mismatch mid-setup
                vol.radial = new ParticleSystem.MinMaxCurve(-0.25f, -0.1f);
                FadeInOut(motes, Color.white, new Color(1f, 0.85f, 0.6f), 0.15f, 0.7f);
            }
            var ribbons = PS("Spiral Ribbons", st, new Vector3(0, 0.1f, 0), mMote);
            {
                var main = ribbons.main;
                main.startLifetime = 4.5f;
                main.startSpeed = 0f;
                main.startSize = 0.12f;
                var em = ribbons.emission; em.rateOverTime = 2.2f;
                var sh = ribbons.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.35f; sh.radiusThickness = 0f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = ribbons.velocityOverLifetime; vol.enabled = true;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(2.6f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
                vol.radial = new ParticleSystem.MinMaxCurve(-0.15f);
                FadeInOut(ribbons, Color.white, Color.white, 0.05f, 0.75f);
                Trails(ribbons, mRibbon, 1f, 0.32f, 0.9f);
                var tr = ribbons.trails; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(0.09f, Curve(0f, 1f, 1f, 0f)); tr.sizeAffectsWidth = false;
            }
            var ripple = PS("Ground Ripples", st, new Vector3(0, 0.05f, 0), mRipple);
            {
                var main = ripple.main; main.startLifetime = 1.8f; main.startSpeed = 0f; main.startSize = 7f;
                var em = ripple.emission; em.rateOverTime = 0.8f;
                var sh = ripple.shape; sh.enabled = false;
                var sol = ripple.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.15f, 1f));
                var r = ripple.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            var l = AddPointLight(st, new Vector3(0, 2f, 0), new Color(1f, 0.85f, 0.55f), 11f, 8f);
            var pulse = l.gameObject.AddComponent<VfxPulse>();
            pulse.period = 3f; pulse.targetLight = l; pulse.lightIntensity = 8f;
            pulse.curve = new AnimationCurve(new Keyframe(0f, 0.85f), new Keyframe(1.5f, 1.15f), new Keyframe(3f, 0.85f));
        }

        // ---- 5. Fire tornado ----
        static void BuildFireTornado(Transform st, Mesh funnel, Mesh funnelInner)
        {
            var mOuter = M("VfxShowcase/EnergyColumn", "TornadoOuter", m =>
            {
                m.SetColor("_ColorA", new Color(1f, 0.6f, 0.3f)); m.SetColor("_ColorB", new Color(1.1f, 0.75f, 0.5f));
                m.SetFloat("_UseFireRamp", 1f); m.SetFloat("_Intensity", 0.55f); m.SetFloat("_ScrollSpeed", 2.4f);
                m.SetFloat("_Twist", 7f); m.SetFloat("_Spin", 4f); m.SetFloat("_FacingPower", 1.4f); m.SetFloat("_Contrast", 2.2f);
                m.SetVector("_StreakScale", new Vector4(2.2f, 0.5f, 0, 0)); m.SetFloat("_TopFade", 0.4f); m.SetFloat("_BottomFade", 0.08f);
            });
            var mInner = M("VfxShowcase/EnergyColumn", "TornadoInner", m =>
            {
                m.SetColor("_ColorA", new Color(1f, 0.7f, 0.4f)); m.SetColor("_ColorB", new Color(1.2f, 0.95f, 0.75f));
                m.SetFloat("_UseFireRamp", 1f); m.SetFloat("_Intensity", 0.7f); m.SetFloat("_ScrollSpeed", 3.2f);
                m.SetFloat("_Twist", 9f); m.SetFloat("_Spin", 6f); m.SetFloat("_FacingPower", 1f); m.SetFloat("_Contrast", 1.6f);
                m.SetVector("_StreakScale", new Vector4(1.8f, 0.7f, 0, 0)); m.SetFloat("_TopFade", 0.5f);
            });
            var mFlame = M("VfxShowcase/ParticleFlame", "TornadoFlame", m => { m.SetFloat("_Intensity", 1.4f); m.SetFloat("_Additive", 0.7f); m.SetFloat("_ScrollSpeed", 2.2f); });
            var mEmber = M("VfxShowcase/ParticleGlow", "TornadoEmber", m => { m.SetColor("_Color", new Color(3f, 1.2f, 0.3f)); m.SetFloat("_Twinkle", 0.5f); });
            var mEmberTrail = M("VfxShowcase/EnergyTrail", "TornadoTrail", m => { m.SetColor("_Color", new Color(2.4f, 0.8f, 0.2f)); });
            var mDust = M("VfxShowcase/ParticleSmoke", "TornadoDust", m =>
            {
                m.SetColor("_Color", new Color(0.3f, 0.24f, 0.2f, 0.8f)); m.SetColor("_GlowColor", new Color(2.5f, 0.8f, 0.2f)); m.SetFloat("_GlowAgeFade", 1f);
            });
            var mScorch = M("VfxShowcase/ScorchMark", "TornadoScorch", m => { m.SetFloat("_Darkness", 0.9f); });

            var scorch = Spawn("Scorched Ground", s_Quad, mScorch, st, new Vector3(0, 0.015f, 0), Vector3.one * 6f);
            scorch.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(scorch);
            var outer = Spawn("Funnel Outer", funnel, mOuter, st, Vector3.zero, new Vector3(1f, 8f, 1f));
            var inner = Spawn("Funnel Inner", funnelInner, mInner, st, Vector3.zero, new Vector3(1f, 7f, 1f));
            NoShadows(outer); NoShadows(inner);
            var sway = outer.AddComponent<ShowcaseSpinner>(); sway.swingAngle = 4f; sway.swingSpeed = 0.7f;
            var sway2 = inner.AddComponent<ShowcaseSpinner>(); sway2.swingAngle = 5f; sway2.swingSpeed = 0.9f;

            var flames = PS("Spiral Flames", st, new Vector3(0, 0.1f, 0), mFlame);
            {
                var main = flames.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                main.maxParticles = 400;
                var em = flames.emission; em.rateOverTime = 90f;
                var sh = flames.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.35f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = flames.velocityOverLifetime; vol.enabled = true;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(3.4f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalY = new ParticleSystem.MinMaxCurve(4.5f);
                vol.radial = new ParticleSystem.MinMaxCurve(0.9f);
                var sol = flames.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 0.4f, 1.3f, 1f, 1.8f));
                FadeInOut(flames, Color.white, new Color(1f, 0.6f, 0.4f), 0.1f, 0.6f);
            }
            var embers = PS("Whirling Embers", st, new Vector3(0, 0.2f, 0), mEmber);
            {
                var main = embers.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                var em = embers.emission; em.rateOverTime = 45f;
                var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.8f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = embers.velocityOverLifetime; vol.enabled = true;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(3.8f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalY = new ParticleSystem.MinMaxCurve(5.5f);
                vol.radial = new ParticleSystem.MinMaxCurve(0.7f);
                var noise = embers.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f;
                FadeInOut(embers, new Color(1f, 0.85f, 0.5f), new Color(1f, 0.3f, 0.1f), 0.05f, 0.7f);
                Trails(embers, mEmberTrail, 0.7f, 0.08f, 0.7f);
                embers.GetComponent<ParticleSystemRenderer>().sortingFudge = -10f;
            }
            var dust = PS("Dust Skirt", st, new Vector3(0, 0.3f, 0), mDust);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                var em = dust.emission; em.rateOverTime = 12f;
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.6f; sh.radiusThickness = 0.3f; sh.rotation = new Vector3(-90f, 0, 0);
                var vol = dust.velocityOverLifetime; vol.enabled = true;
                vol.x = new ParticleSystem.MinMaxCurve(0f); vol.y = new ParticleSystem.MinMaxCurve(0.5f); vol.z = new ParticleSystem.MinMaxCurve(0f);
                vol.orbitalY = new ParticleSystem.MinMaxCurve(1.6f);
                vol.radial = new ParticleSystem.MinMaxCurve(0.4f);
                var sol = dust.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.7f, 1f, 1.6f));
                FadeInOut(dust, Color.white, Color.white, 0.2f, 0.5f, 0.6f);
                var r = dust.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = 10f; r.maxParticleSize = 2f;
            }
            AddPointLight(st, new Vector3(0, 1.5f, 0), new Color(1f, 0.5f, 0.18f), 12f, 9f, flicker: true);
            AddPointLight(st, new Vector3(0, 5f, 0), new Color(1f, 0.6f, 0.25f), 9f, 4f, flicker: true);
        }

        // ---- 6. Ice nova ----
        static void BuildIceNova(Transform st)
        {
            const float loop = 5f;
            const float t0 = 0.6f;
            var mShard = M("VfxShowcase/IceShard", "IceShard");
            var mCrystal = M("VfxShowcase/IceShard", "IceCrystal", m => { m.SetFloat("_Static", 1f); });
            var mMist = M("VfxShowcase/ParticleSmoke", "FrostMist", m =>
            {
                m.SetColor("_Color", new Color(0.55f, 0.75f, 1f, 0.6f)); m.SetFloat("_Emission", 0.25f); m.SetColor("_GlowColor", new Color(0.2f, 0.6f, 1.6f)); m.SetFloat("_GlowAgeFade", 0.5f);
            });
            var mSnow = M("VfxShowcase/ParticleGlow", "SnowSparkle", m => { m.SetColor("_Color", new Color(1.2f, 1.8f, 3f)); m.SetFloat("_Flare", 1.4f); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 6f); });
            var mWave = M("VfxShowcase/Shockwave", "FrostWave", m => { m.SetColor("_RimColor", new Color(0.8f, 1.6f, 3f)); m.SetFloat("_Strength", 0.05f); });
            var mCircle = M("VfxShowcase/MagicCircle", "FrostCircle", m =>
            {
                m.SetColor("_Color", new Color(0.4f, 1.1f, 2.4f)); m.SetColor("_AccentColor", new Color(1.4f, 2f, 3f)); m.SetFloat("_StarPoints", 6f); m.SetFloat("_RotateSpeed", -0.12f);
            });

            var circle = Spawn("Frost Circle", s_Quad, mCircle, st, new Vector3(0, 0.02f, 0), Vector3.one * 6.5f);
            circle.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            NoShadows(circle);
            var crystal = Spawn("Ice Crystal", s_Gem, mCrystal, st, new Vector3(0, 1.4f, 0), new Vector3(0.9f, 1.3f, 0.9f));
            AddSpinner(crystal, new Vector3(0, 30f, 0), 0.15f);

            var root = PS("Nova", st, Vector3.zero, null);
            {
                var main = root.main; main.duration = loop;
                var em = root.emission; em.enabled = false;
                var sh = root.shape; sh.enabled = false;
                root.GetComponent<ParticleSystemRenderer>().enabled = false;
            }
            var rt = root.transform;

            float[] radii = { 1.1f, 2.0f, 2.9f };
            int[] counts = { 9, 14, 20 };
            for (int k = 0; k < 3; k++)
            {
                var shards = PS("Shards Ring " + (k + 1), rt, new Vector3(0, -0.15f, 0), mShard);
                var main = shards.main; main.duration = loop;
                main.startLifetime = 2.4f - k * 0.12f;
                main.startSpeed = 0f;
                main.startSize3D = true;
                float s = 1f - k * 0.18f;
                main.startSizeX = new ParticleSystem.MinMaxCurve(0.55f * s, 0.85f * s);
                main.startSizeY = new ParticleSystem.MinMaxCurve(0.9f * s, 1.6f * s);
                main.startSizeZ = new ParticleSystem.MinMaxCurve(0.55f * s, 0.85f * s);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);
                main.startColor = new Color(1f, 1f, 1f, 1f);
                Burst(shards, t0 + k * 0.12f, counts[k]);
                var sh = shards.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radii[k]; sh.radiusThickness = 0.15f; sh.rotation = new Vector3(-90f, 0, 0);
                var sol = shards.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f, 0f, 12f), new Keyframe(0.08f, 1.08f), new Keyframe(0.14f, 1f), new Keyframe(1f, 1f)));
                var r = shards.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = s_Gem;
                r.alignment = ParticleSystemRenderSpace.World;
                r.SetActiveVertexStreams(MeshStreams);
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            var mist = PS("Frost Mist", rt, new Vector3(0, 0.25f, 0), mMist);
            {
                var main = mist.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);
                main.startSize = new ParticleSystem.MinMaxCurve(1f, 1.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(mist, t0, 26);
                var sh = mist.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.6f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(mist, 2.2f);
                var sol = mist.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2f));
                FadeInOut(mist, Color.white, Color.white, 0.08f, 0.4f, 0.7f);
                var r = mist.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = 10f; r.maxParticleSize = 2f;
            }
            var snow = PS("Snow Sparkles", rt, new Vector3(0, 0.6f, 0), mSnow);
            {
                var main = snow.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                main.gravityModifier = 0.05f;
                Burst(snow, t0, 90);
                var sh = snow.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 1f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(snow, 2f);
                var noise = snow.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.6f;
                FadeInOut(snow, Color.white, new Color(0.6f, 0.8f, 1f), 0.02f, 0.6f);
            }
            var shatter = PS("Shatter Glints", rt, new Vector3(0, 0.5f, 0), mSnow);
            {
                var main = shatter.main; main.duration = loop;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.gravityModifier = 1f;
                Burst(shatter, t0 + 2.0f, 70);
                var sh = shatter.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 2.6f; sh.radiusThickness = 0.7f; sh.rotation = new Vector3(-90f, 0, 0);
                Stretch(shatter, 0.05f);
                Collide(shatter, 0.3f, 0.3f);
                FadeInOut(shatter, Color.white, new Color(0.5f, 0.8f, 1f), 0f, 0.6f);
            }
            var wave = PS("Frost Wave", rt, new Vector3(0, 0.05f, 0), mWave);
            {
                var main = wave.main; main.duration = loop; main.startLifetime = 0.8f; main.startSpeed = 0f; main.startSize = 9f;
                Burst(wave, t0, 1);
                var sh = wave.shape; sh.enabled = false;
                var sol = wave.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.1f, 1f));
                var r = wave.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            // Ambient snowfall around the crystal.
            var fall = PS("Snowfall", st, new Vector3(0, 4.5f, 0), mSnow);
            {
                var main = fall.main;
                main.startLifetime = 5f; main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.gravityModifier = 0.03f;
                var em = fall.emission; em.rateOverTime = 25f;
                var sh = fall.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 3.5f; sh.rotation = new Vector3(-90f, 0, 0);
                var noise = fall.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.4f;
                FadeInOut(fall, Color.white, Color.white, 0.2f, 0.8f);
            }

            var light = AddPointLight(st, new Vector3(0, 1.6f, 0), new Color(0.5f, 0.8f, 1f), 12f, 0f);
            var pulse = light.gameObject.AddComponent<VfxPulse>();
            pulse.sync = root; pulse.targetLight = light; pulse.lightIntensity = 14f;
            pulse.curve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(t0 - 0.05f, 0.25f), new Keyframe(t0 + 0.05f, 1f), new Keyframe(t0 + 1.2f, 0.4f), new Keyframe(loop, 0.25f));
            var circlePulse = circle.AddComponent<VfxPulse>();
            circlePulse.sync = root; circlePulse.targetRenderer = circle.GetComponent<MeshRenderer>(); circlePulse.propertyBase = 0.5f; circlePulse.propertyScale = 2.5f;
            circlePulse.curve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(t0 - 0.3f, 0.5f), new Keyframe(t0, 1f), new Keyframe(t0 + 1.5f, 0.15f), new Keyframe(loop, 0.1f));
        }

        // ---- 7. Meteor shower ----
        static void BuildMeteorShower(Transform st)
        {
            var mHead = M("VfxShowcase/ParticleGlow", "MeteorHead", m => { m.SetColor("_Color", new Color(3f, 1.8f, 0.8f)); m.SetFloat("_CoreSharpness", 6f); m.SetFloat("_WhiteCore", 2f); });
            var mTrail = M("VfxShowcase/EnergyTrail", "MeteorTrail", m => { m.SetColor("_Color", new Color(2.5f, 1.1f, 0.35f)); m.SetFloat("_NoiseAmount", 0.6f); m.SetFloat("_NoiseScroll", 8f); m.SetFloat("_HeadFade", 0.01f); });
            var mFire = M("VfxShowcase/ParticleFlame", "MeteorFire", m => { m.SetFloat("_Intensity", 1.5f); m.SetFloat("_Additive", 0.75f); });
            var mSmoke = M("VfxShowcase/ParticleSmoke", "MeteorSmoke", m =>
            {
                m.SetColor("_Color", new Color(0.22f, 0.2f, 0.22f, 0.7f)); m.SetColor("_GlowColor", new Color(2f, 0.6f, 0.15f)); m.SetFloat("_GlowAgeFade", 0.2f);
            });
            var mSpark = M("VfxShowcase/ParticleGlow", "MeteorSpark", m => { m.SetColor("_Color", new Color(3f, 1.3f, 0.35f)); });
            var mFlash = M("VfxShowcase/ParticleGlow", "MeteorFlash", m => { m.SetColor("_Color", new Color(3f, 2f, 1.2f)); m.SetFloat("_CoreSharpness", 3f); m.SetFloat("_Halo", 1f); });
            var mWave = M("VfxShowcase/Shockwave", "MeteorWave", m => { m.SetColor("_RimColor", new Color(2f, 0.9f, 0.3f)); m.SetFloat("_Strength", 0.04f); });
            var mScorch = M("VfxShowcase/ScorchMark", "MeteorScorch");
            var mRock = SaveAsset(LitMat(new Color(0.09f, 0.08f, 0.08f), 0f, 0.15f), MatDir + "/CraterRock.mat");

            // Crater rocks.
            var rnd = new System.Random(9);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = 2.6f + (float)rnd.NextDouble() * 1.4f;
                float s = 0.3f + (float)rnd.NextDouble() * 0.6f;
                Spawn("Crater Rock", s_Sphere, mRock, st, new Vector3(Mathf.Cos(a) * d, s * 0.2f, Mathf.Sin(a) * d), new Vector3(s * 1.5f, s, s * 1.2f));
            }

            // Emitter high up and off to the side, aimed at the impact zone.
            var src = new Vector3(-9f, 17f, -5f);
            var meteors = PS("Meteors", st, src, mHead);
            meteors.transform.rotation = Quaternion.LookRotation(st.TransformPoint(Vector3.zero) - st.TransformPoint(src));
            {
                var main = meteors.main;
                main.startLifetime = 4f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 19f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.gravityModifier = 0.4f;
                main.maxParticles = 30;
                var em = meteors.emission; em.rateOverTime = 1.1f;
                var sh = meteors.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5f; sh.radius = 2f; sh.rotation = Vector3.zero;
                Collide(meteors, 0f, 1f);
                var colm = meteors.collision; colm.lifetimeLoss = 1f; colm.radiusScale = 0.3f;
                Trails(meteors, mTrail, 1f, 0.13f, 0.7f);
                var tr = meteors.trails; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 1f, 1f, 0.1f));
                tr.colorOverTrail = Grad(new[] { (0f, Color.white), (0.3f, new Color(1f, 0.6f, 0.3f)), (1f, new Color(0.6f, 0.15f, 0.05f)) }, new[] { (0f, 1f), (1f, 0f) });
                meteors.GetComponent<ParticleSystemRenderer>().sortingFudge = -20f;
            }
            var mt = meteors.transform;

            // Birth sub-emitters: fire and smoke along the path.
            var fireTrail = SubPS("Fire Trail", mt, mFire);
            {
                var main = fireTrail.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 600;
                var em = fireTrail.emission; em.rateOverDistance = 7f; em.rateOverTime = 0f;
                var sh = fireTrail.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.1f;
                FadeInOut(fireTrail, Color.white, new Color(1f, 0.5f, 0.3f), 0f, 0.5f);
            }
            var smokeTrail = SubPS("Smoke Trail", mt, mSmoke);
            {
                var main = smokeTrail.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 600;
                var em = smokeTrail.emission; em.rateOverDistance = 2.5f; em.rateOverTime = 0f;
                var sh = smokeTrail.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.15f;
                var sol = smokeTrail.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2.4f));
                FadeInOut(smokeTrail, Color.white, Color.white, 0.1f, 0.4f, 0.7f);
                smokeTrail.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;
            }

            // Collision sub-emitters: the impact.
            var flash = SubPS("Impact Flash", mt, mFlash);
            {
                var main = flash.main; main.startLifetime = 0.25f; main.startSpeed = 0f; main.startSize = 3.5f;
                Burst(flash, 0f, 1);
                var sh = flash.shape; sh.enabled = false;
                FadeInOut(flash, Color.white, new Color(1f, 0.5f, 0.2f), 0f, 0.1f);
                var lights = flash.lights; lights.enabled = true; lights.light = s_LightTemplate; lights.ratio = 1f; lights.maxLights = 6;
                lights.useParticleColor = false; lights.sizeAffectsRange = false; lights.alphaAffectsIntensity = true;
                lights.intensityMultiplier = 25f; lights.rangeMultiplier = 9f;
                flash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }
            var sparks = SubPS("Impact Sparks", mt, mSpark);
            {
                var main = sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.gravityModifier = 1.3f;
                main.maxParticles = 1000;
                Burst(sparks, 0f, 40);
                var sh = sparks.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
                sh.alignToDirection = false;
                Stretch(sparks, 0.04f);
                Collide(sparks, 0.35f, 0.3f);
                FadeInOut(sparks, new Color(1f, 0.85f, 0.5f), new Color(1f, 0.25f, 0.05f), 0f, 0.6f);
            }
            var dust = SubPS("Impact Dust", mt, mSmoke);
            {
                var main = dust.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 300;
                Burst(dust, 0f, 9);
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.4f; sh.rotation = new Vector3(-90f, 0, 0);
                Drag(dust, 2.5f);
                var sol = dust.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 2.2f));
                FadeInOut(dust, Color.white, Color.white, 0.05f, 0.4f, 0.8f);
                var r = dust.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = 10f; r.maxParticleSize = 2f;
            }
            var wave = SubPS("Impact Wave", mt, mWave);
            {
                var main = wave.main; main.startLifetime = 0.5f; main.startSpeed = 0f; main.startSize = 4.5f;
                Burst(wave, 0f, 1);
                var sh = wave.shape; sh.enabled = false;
                var sol = wave.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, EaseOut(0.1f, 1f));
                var r = wave.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.maxParticleSize = 4f;
            }
            var scorch = SubPS("Impact Scorch", mt, mScorch);
            {
                var main = scorch.main; main.startLifetime = 5f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 30;
                Burst(scorch, 0f, 1);
                var sh = scorch.shape; sh.enabled = false;
                var r = scorch.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.sortingFudge = 50f; r.maxParticleSize = 4f;
            }

            var subs = meteors.subEmitters;
            subs.enabled = true;
            subs.AddSubEmitter(fireTrail, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);
            subs.AddSubEmitter(smokeTrail, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);
            foreach (var s in new[] { flash, sparks, dust, wave, scorch })
                subs.AddSubEmitter(s, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);

            // Sub-emitters force the whole hierarchy's playOnAwake off; switch the emitter back on.
            var mmain = meteors.main; mmain.playOnAwake = true;
            AddPointLight(st, new Vector3(0, 2.5f, 0), new Color(1f, 0.55f, 0.25f), 8f, 1.5f);
        }

        // ---- 8. Fireworks ----
        static void BuildFireworks(Transform st)
        {
            var mRocket = M("VfxShowcase/ParticleGlow", "Rocket", m => { m.SetColor("_Color", new Color(2.5f, 2f, 1.4f)); m.SetFloat("_WhiteCore", 2f); });
            var mRocketTrail = M("VfxShowcase/EnergyTrail", "RocketTrail", m => { m.SetColor("_Color", new Color(2f, 1.3f, 0.6f)); m.SetFloat("_NoiseAmount", 0.8f); });
            var mGlitter = M("VfxShowcase/ParticleGlow", "Glitter", m => { m.SetColor("_Color", new Color(3f, 2.2f, 1.2f)); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 20f); });
            var mStar = M("VfxShowcase/ParticleGlow", "FireworkStar", m => { m.SetColor("_Color", new Color(3f, 3f, 3f)); m.SetFloat("_WhiteCore", 1.5f); m.SetFloat("_Twinkle", 0.25f); m.SetFloat("_TwinkleSpeed", 16f); });
            var mStarTrail = M("VfxShowcase/EnergyTrail", "FireworkTrail", m => { m.SetColor("_Color", new Color(2.2f, 2.2f, 2.2f)); m.SetFloat("_NoiseAmount", 0.3f); m.SetFloat("_CoreBoost", 1.5f); });
            var mCrackle = M("VfxShowcase/ParticleGlow", "Crackle", m => { m.SetColor("_Color", new Color(4f, 4f, 3.6f)); m.SetFloat("_Flare", 1.5f); });
            var mFlash = M("VfxShowcase/ParticleGlow", "BurstFlash", m => { m.SetColor("_Color", new Color(2f, 2f, 2f)); m.SetFloat("_CoreSharpness", 2.5f); m.SetFloat("_Halo", 0.8f); });
            var mSmoke = M("VfxShowcase/ParticleSmoke", "FireworkSmoke", m => { m.SetColor("_Color", new Color(0.3f, 0.3f, 0.36f, 0.35f)); m.SetFloat("_Density", 0.9f); });
            var mTube = SaveAsset(LitMat(new Color(0.35f, 0.08f, 0.08f), 0.3f, 0.5f), MatDir + "/MortarTube.mat");
            var mCrate = SaveAsset(LitMat(new Color(0.18f, 0.13f, 0.09f), 0f, 0.35f), MatDir + "/Crate.mat");

            Spawn("Launch Crate", s_Cube, mCrate, st, new Vector3(0, 0.2f, 0), new Vector3(2.2f, 0.4f, 1.4f));
            for (int i = 0; i < 5; i++)
            {
                var p = new Vector3(-0.8f + i * 0.4f, 0.65f, (i % 2 == 0 ? -0.2f : 0.25f));
                var t = Spawn("Mortar Tube", s_Cylinder, mTube, st, p, new Vector3(0.22f, 0.5f, 0.22f));
                t.transform.localRotation = Quaternion.Euler((i - 2) * 4f, 0, (i - 2) * -5f);
            }

            var rockets = PS("Rockets", st, new Vector3(0, 0.9f, 0), mRocket);
            {
                var main = rockets.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 1.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(15f, 19f);
                main.startSize = 0.18f;
                main.gravityModifier = 0.9f;
                main.maxParticles = 20;
                var palette = new Gradient();
                palette.SetKeys(new[]
                {
                    new GradientColorKey(new Color(1f, 0.25f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.2f), 0.2f),
                    new GradientColorKey(new Color(0.3f, 1f, 0.45f), 0.4f), new GradientColorKey(new Color(0.25f, 0.6f, 1f), 0.6f),
                    new GradientColorKey(new Color(0.8f, 0.35f, 1f), 0.8f), new GradientColorKey(new Color(1f, 0.4f, 0.8f), 1f),
                }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                palette.mode = GradientMode.Fixed;
                main.startColor = new ParticleSystem.MinMaxGradient(palette) { mode = ParticleSystemGradientMode.RandomColor };
                var em = rockets.emission; em.rateOverTime = 1.3f;
                var sh = rockets.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.6f; sh.rotation = new Vector3(-90f, 0, 0);
                var noise = rockets.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 2f;
                Trails(rockets, mRocketTrail, 1f, 0.35f, 0.4f);
                var tr = rockets.trails; tr.inheritParticleColor = false;
            }
            var rt = rockets.transform;

            var glitter = SubPS("Rocket Glitter", rt, mGlitter);
            {
                var main = glitter.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.gravityModifier = 0.3f;
                main.maxParticles = 1500;
                var em = glitter.emission; em.rateOverDistance = 10f; em.rateOverTime = 0f;
                var sh = glitter.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
                FadeInOut(glitter, Color.white, new Color(1f, 0.5f, 0.2f), 0f, 0.4f);
            }
            var burst = SubPS("Star Burst", rt, mStar);
            {
                var main = burst.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 11f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.13f, 0.2f);
                main.gravityModifier = 0.35f;
                main.maxParticles = 3000;
                Burst(burst, 0f, 220);
                var sh = burst.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f; sh.radiusThickness = 1f;
                Drag(burst, 1.4f);
                Gradient(burst, new[] { (0f, Color.white), (0.08f, Color.white), (0.2f, new Color(0.9f, 0.9f, 0.9f)), (1f, new Color(0.6f, 0.4f, 0.4f)) },
                    new[] { (0f, 1f), (0.6f, 1f), (0.75f, 0.6f), (0.82f, 1f), (1f, 0f) });
                Trails(burst, mStarTrail, 1f, 0.3f, 0.5f);
                var tr = burst.trails; tr.inheritParticleColor = true; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(0.07f, Curve(0f, 1f, 1f, 0f)); tr.sizeAffectsWidth = false;
                var lights = burst.lights; lights.enabled = true; lights.light = s_LightTemplate; lights.ratio = 0.012f; lights.maxLights = 8;
                lights.useParticleColor = true; lights.sizeAffectsRange = false; lights.alphaAffectsIntensity = true; lights.useRandomDistribution = false;
                lights.intensityMultiplier = 14f; lights.rangeMultiplier = 22f;
            }
            var crackle = SubPS("Crackle", burst.transform, mCrackle);
            {
                var main = crackle.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
                main.maxParticles = 3000;
                var em = crackle.emission; em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1, 2) { probability = 0.5f } });
                var sh = crackle.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
            }
            var bflash = SubPS("Burst Flash", rt, mFlash);
            {
                var main = bflash.main; main.startLifetime = 0.3f; main.startSpeed = 0f; main.startSize = 6f;
                Burst(bflash, 0f, 1);
                var sh = bflash.shape; sh.enabled = false;
                FadeInOut(bflash, Color.white, Color.white, 0f, 0.1f);
                bflash.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3f;
            }
            var smoke = SubPS("Burst Smoke", rt, mSmoke);
            {
                var main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(2f, 3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.02f;
                main.maxParticles = 200;
                Burst(smoke, 0f, 6);
                var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1f;
                Drag(smoke, 1.5f);
                var sol = smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, Curve(0f, 0.6f, 1f, 1.8f));
                FadeInOut(smoke, Color.white, Color.white, 0.15f, 0.4f, 0.5f);
                var r = smoke.GetComponent<ParticleSystemRenderer>(); r.sortingFudge = 20f; r.maxParticleSize = 2f;
            }

            var rs = rockets.subEmitters;
            rs.enabled = true;
            rs.AddSubEmitter(glitter, ParticleSystemSubEmitterType.Birth, ParticleSystemSubEmitterProperties.InheritNothing);
            rs.AddSubEmitter(burst, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
            rs.AddSubEmitter(bflash, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
            rs.AddSubEmitter(smoke, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);
            var bs = burst.subEmitters;
            bs.enabled = true;
            bs.AddSubEmitter(crackle, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritNothing);

            var rmain = rockets.main; rmain.playOnAwake = true;
            AddPointLight(st, new Vector3(0, 1.4f, 0), new Color(1f, 0.7f, 0.4f), 5f, 1.5f);
        }

        // ---- Arena dressing ----
        static void BuildBrazierFire(Transform t, Material mFire, Material mSpark)
        {
            var f = PS("Soul Fire", t, Vector3.zero, mFire);
            var main = f.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var em = f.emission; em.rateOverTime = 26f;
            Cone(f, 6f, 0.15f);
            var noise = f.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 1.5f;
            FadeInOut(f, Color.white, Color.white, 0.1f, 0.6f);

            var s = PS("Soul Sparks", t, new Vector3(0, 0.2f, 0), mSpark);
            var sm = s.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            var sem = s.emission; sem.rateOverTime = 5f;
            Cone(s, 20f, 0.15f);
            var sn = s.noise; sn.enabled = true; sn.strength = 0.6f; sn.frequency = 1f;
            FadeInOut(s, Color.white, Color.white, 0.1f, 0.7f);
        }

        static void BuildAmbientMotes(Transform arena)
        {
            var mMote = M("VfxShowcase/ParticleGlow", "AmbientMote", m => { m.SetColor("_Color", new Color(0.5f, 0.6f, 1.4f)); m.SetFloat("_Twinkle", 1f); m.SetFloat("_TwinkleSpeed", 3f); m.SetFloat("_WhiteCore", 0.3f); });
            var p = PS("Ambient Motes", arena, new Vector3(0, 3.5f, 0), mMote);
            var main = p.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.maxParticles = 2600;
            main.prewarm = true;
            var em = p.emission; em.rateOverTime = 190f;
            var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(ArenaRadius * 2f, 7f, ArenaRadius * 2f);
            var noise = p.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.15f; noise.scrollSpeed = 0.05f;
            FadeInOut(p, Color.white, Color.white, 0.2f, 0.8f);
        }

        // ------------------------------------------------------------------ particle helpers

        static ParticleSystem PS(string name, Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startColor = Color.white;
            main.maxParticles = 1000;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 1f;
            r.SetActiveVertexStreams(BillboardStreams);
            return ps;
        }

        /// <summary>A child system that only emits when triggered as a sub-emitter.</summary>
        static ParticleSystem SubPS(string name, Transform parent, Material mat)
        {
            var ps = PS(name, parent, Vector3.zero, mat);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            var em = ps.emission; em.rateOverTime = 0f;
            return ps;
        }

        static void Cone(ParticleSystem ps, float angle, float radius)
        {
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = angle;
            sh.radius = radius;
            sh.rotation = new Vector3(-90f, 0, 0);
        }

        static void Burst(ParticleSystem ps, float time, int count)
        {
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(time, (short)count) });
        }

        static void Drag(ParticleSystem ps, float drag)
        {
            var lv = ps.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = 1000f;
            lv.drag = drag;
            lv.multiplyDragByParticleSize = false;
            lv.multiplyDragByParticleVelocity = true;
        }

        static void Velocity(ParticleSystem ps, Vector3 v)
        {
            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(v.x);
            vol.y = new ParticleSystem.MinMaxCurve(v.y);
            vol.z = new ParticleSystem.MinMaxCurve(v.z);
        }

        static void Stretch(ParticleSystem ps, float velocityScale)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = 1.5f;
        }

        static void Collide(ParticleSystem ps, float bounce, float dampen)
        {
            var c = ps.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.mode = ParticleSystemCollisionMode.Collision3D;
            c.quality = ParticleSystemCollisionQuality.High;
            c.bounce = bounce;
            c.dampen = dampen;
            c.lifetimeLoss = 0.15f;
            c.enableDynamicColliders = false;
            c.radiusScale = 0.5f;
        }

        static void Trails(ParticleSystem ps, Material mat, float ratio, float lifetime, float width)
        {
            var t = ps.trails;
            t.enabled = true;
            t.mode = ParticleSystemTrailMode.PerParticle;
            t.ratio = ratio;
            t.lifetime = lifetime;
            t.minVertexDistance = 0.05f;
            t.dieWithParticles = false;
            t.inheritParticleColor = true;
            t.sizeAffectsWidth = true;
            t.widthOverTrail = new ParticleSystem.MinMaxCurve(width, Curve(0f, 1f, 1f, 0f));
            t.colorOverTrail = Grad(new[] { (0f, Color.white), (1f, Color.white) }, new[] { (0f, 1f), (1f, 0f) });
            ps.GetComponent<ParticleSystemRenderer>().trailMaterial = mat;
        }

        static void FadeInOut(ParticleSystem ps, Color start, Color end, float fadeIn, float fadeOutStart, float peakAlpha = 1f)
        {
            Gradient(ps, new[] { (0f, start), (1f, end) }, new[] { (0f, 0f), (Mathf.Max(fadeIn, 0.001f), peakAlpha), (Mathf.Max(fadeOutStart, fadeIn + 0.01f), peakAlpha), (1f, 0f) });
        }

        static void Gradient(ParticleSystem ps, (float, Color)[] colors, (float, float)[] alphas)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Grad(colors, alphas);
        }

        static Gradient Grad((float, Color)[] colors, (float, float)[] alphas)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) ck[i] = new GradientColorKey(colors[i].Item2, colors[i].Item1);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].Item2, alphas[i].Item1);
            g.SetKeys(ck, ak);
            return g;
        }

        /// <summary>Curve from (time, value) pairs with smooth tangents.</summary>
        static AnimationCurve Curve(params float[] tv)
        {
            var keys = new Keyframe[tv.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
            var c = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        static AnimationCurve EaseOut(float from, float to)
        {
            return new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 3f), new Keyframe(1f, to, 0f, 0f));
        }

        static Light BuildLightTemplate()
        {
            string path = GenDir + "/ParticleLightTemplate.prefab";
            var go = new GameObject("Particle Light Template");
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.range = 1f;
            l.intensity = 1f;
            l.shadows = LightShadows.None;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<Light>();
        }

        // ------------------------------------------------------------------ scene helpers

        static GameObject Spawn(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static void NoShadows(GameObject go)
        {
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void AddSpinner(GameObject go, Vector3 dps, float bob, Space space = Space.Self)
        {
            var s = go.AddComponent<ShowcaseSpinner>();
            s.degreesPerSecond = dps;
            s.bobHeight = bob;
            s.space = space;
        }

        static Light AddPointLight(Transform parent, Vector3 pos, Color color, float range, float intensity, bool flicker = false)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            if (flicker)
            {
                var f = l.gameObject.AddComponent<ShowcaseLightFlicker>();
                f.speed = 7f;
                f.amount = 0.3f;
            }
            return l;
        }

        static Material M(string shaderName, string name, System.Action<Material> setup = null)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception($"[VfxShowcase] Shader '{shaderName}' not found - check the Console for shader compile errors.");
            var m = new Material(shader);
            setup?.Invoke(m);
            return SaveAsset(m, $"{MatDir}/{name}.mat");
        }

        static Material LitMat(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return m;
        }

        static Material Emissive(Color hdr, string name)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", hdr);
            return SaveAsset(m, $"{MatDir}/Glow_{name}.mat");
        }

        static VolumeProfile BuildVolumeProfile()
        {
            string path = GenDir + "/VfxPostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.35f);
            bloom.scatter.Override(0.75f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.45f);
            color.contrast.Override(14f);
            color.saturation.Override(10f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);

            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.08f);

            foreach (var c in profile.components)
                AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static void BakeEnvironment()
        {
            string lsPath = GenDir + "/VfxLighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = "VfxLighting" };
                AssetDatabase.CreateAsset(ls, lsPath);
            }
            ls.bakedGI = false;
            ls.realtimeGI = false;
            Lightmapping.lightingSettings = ls;
            try
            {
                if (!Lightmapping.Bake())
                    Debug.LogWarning("[VfxShowcase] Environment bake did not complete; use Window > Rendering > Lighting > Generate Lighting.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[VfxShowcase] Environment bake failed: " + e.Message);
            }
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static T SaveAsset<T>(T obj, string path) where T : Object
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(obj, existing);
                existing.name = Path.GetFileNameWithoutExtension(path);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            obj.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
