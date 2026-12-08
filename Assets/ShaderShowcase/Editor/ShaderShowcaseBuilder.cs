using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShaderShowcase.EditorTools
{
    /// <summary>
    /// Builds the "ShaderShowcase" scene from scratch: generated meshes, materials,
    /// lighting, post-processing, camera and exhibits.
    /// Menu: Tools > Shader Showcase > Build Showcase Scene
    /// </summary>
    public static class ShaderShowcaseBuilder
    {
        const string Root = "Assets/ShaderShowcase";
        const string GenDir = Root + "/Generated";
        const string MeshDir = GenDir + "/Meshes";
        const string MatDir = GenDir + "/Materials";
        public const string ScenePath = "Assets/Scenes/ShaderShowcase.unity";

        [MenuItem("Tools/Shader Showcase/Build Showcase Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Shader Showcase/Open Showcase Scene")]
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
            Mesh knot = SaveAsset(MeshGen.TorusKnot(2, 3, 300, 32, 1f, 0.32f), MeshDir + "/TorusKnot_2_3.asset");
            Mesh knot35 = SaveAsset(MeshGen.TorusKnot(3, 5, 400, 24, 1f, 0.18f), MeshDir + "/TorusKnot_3_5.asset");
            Mesh sphere = SaveAsset(MeshGen.UVSphere(160, 80, 0.5f), MeshDir + "/SphereHi.asset");
            Mesh cylinder = SaveAsset(MeshGen.Cylinder(128, 0.5f, 1f), MeshDir + "/CylinderHi.asset");
            Mesh ringXY = SaveAsset(MeshGen.Torus(1.15f, 0.09f, 128, 24), MeshDir + "/PortalRing.asset");
            Mesh ringXZ = SaveAsset(MeshGen.Torus(1f, 0.03f, 128, 12, flat: true), MeshDir + "/ThinRing.asset");
            Mesh gem = SaveAsset(MeshGen.Gem(10, 0.85f, 0.45f, 1.25f, 1.45f), MeshDir + "/Gem.asset");
            Mesh water = SaveAsset(MeshGen.Grid(200f, 330), MeshDir + "/WaterGrid.asset");
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            // ---------- Materials ----------
            var mToon = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/Toon.mat");
            var mHolo = SaveAsset(NewMat("ShaderShowcase/Hologram"), MatDir + "/Hologram.mat");
            var mDissolve = SaveAsset(NewMat("ShaderShowcase/Dissolve"), MatDir + "/Dissolve.mat");
            var mShield = SaveAsset(NewMat("ShaderShowcase/ForceField"), MatDir + "/ForceField.mat");
            var mLava = SaveAsset(NewMat("ShaderShowcase/Lava"), MatDir + "/Lava.mat");
            var mPortal = SaveAsset(NewMat("ShaderShowcase/Portal"), MatDir + "/Portal.mat");
            var mWater = SaveAsset(NewMat("ShaderShowcase/StylizedWater"), MatDir + "/StylizedWater.mat");
            var mCrystal = SaveAsset(NewMat("ShaderShowcase/IridescentCrystal"), MatDir + "/IridescentCrystal.mat");
            var mSky = SaveAsset(NewMat("ShaderShowcase/AuroraSky"), MatDir + "/AuroraSky.mat");

            var mToonTeal = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/ToonTeal.mat");
            mToonTeal.SetColor("_BaseColor", new Color(0.25f, 0.85f, 0.75f));
            mToonTeal.SetColor("_ShadowColor", new Color(0.1f, 0.25f, 0.4f));

            var mStone = SaveAsset(LitMat(new Color(0.24f, 0.22f, 0.3f), 0.1f, 0.5f), MatDir + "/Stone.mat");
            var mPlatform = SaveAsset(LitMat(new Color(0.16f, 0.15f, 0.2f), 0.1f, 0.7f), MatDir + "/Platform.mat");
            var mRock = SaveAsset(LitMat(new Color(0.18f, 0.16f, 0.15f), 0f, 0.25f), MatDir + "/Rock.mat");
            var mSeabed = SaveAsset(LitMat(new Color(0.12f, 0.22f, 0.2f), 0f, 0.1f), MatDir + "/Seabed.mat");
            var mMetal = SaveAsset(LitMat(new Color(0.2f, 0.18f, 0.25f), 0.9f, 0.75f, new Color(0.6f, 0.15f, 1.2f)), MatDir + "/PortalFrame.mat");

            // ---------- Environment ----------
            RenderSettings.skybox = mSky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.3f, 0.55f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.2f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.1f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 128;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.22f, 0.15f, 0.3f);

            var sun = new GameObject("Sun (Directional Light)").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.78f, 0.62f);
            sun.intensity = 1.7f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(24f, 150f, 0f);
            RenderSettings.sun = sun;

            // ---------- Stage ----------
            var stage = new GameObject("Stage").transform;
            Spawn("Platform", cylinder, mPlatform, stage, new Vector3(0, -2.2f, 0), new Vector3(23f, 6f, 23f));
            Spawn("Platform Trim", ringXZ, Emissive(new Color(0.2f, 0.6f, 1.6f), "PlatformTrim"), stage, new Vector3(0, 0.8f, 0), new Vector3(11.52f, 1f, 11.52f));
            Spawn("Inner Trim", ringXZ, Emissive(new Color(1.4f, 0.4f, 1.6f), "InnerTrim"), stage, new Vector3(0, 0.81f, 0), new Vector3(3.2f, 1f, 3.2f));

            var waterGo = Spawn("Stylized Ocean", water, mWater, null, Vector3.zero, Vector3.one);
            waterGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Spawn("Seabed", Resources.GetBuiltinResource<Mesh>("Plane.fbx"), mSeabed, stage, new Vector3(0, -4.5f, 0), Vector3.one * 12f);

            var rand = new System.Random(7);
            var rocks = new GameObject("Rocks").transform;
            for (int i = 0; i < 28; i++)
            {
                float ang = (float)(rand.NextDouble() * Mathf.PI * 2);
                float rad = 19.5f + (float)rand.NextDouble() * 14f;
                float s = 0.8f + (float)rand.NextDouble() * 2.6f;
                var pos = new Vector3(Mathf.Cos(ang) * rad, -0.6f + (float)rand.NextDouble() * 0.9f - s * 0.25f, Mathf.Sin(ang) * rad);
                if (NearOuterRing(pos, s) || NearRing5(pos, s) || NearRing6(pos, s)) continue; // keep the outer islands and their camera spots clear
                var rock = Spawn("Rock", sphere, mRock, rocks, pos, new Vector3(s * 1.4f, s * (0.6f + (float)rand.NextDouble() * 0.6f), s));
                rock.transform.rotation = Quaternion.Euler(0, (float)rand.NextDouble() * 360f, (float)rand.NextDouble() * 20f);
            }
            // A cluster right in front of the ocean viewpoint so shoreline foam is easy to see.
            Quaternion oceanRot = Quaternion.Euler(0f, 150f, 0f); // rotate +z cluster to the 300 deg viewpoint
            Spawn("Rock", sphere, mRock, rocks, oceanRot * new Vector3(-2.2f, -0.3f, 15.5f), new Vector3(2.6f, 1.6f, 2f));
            Spawn("Rock", sphere, mRock, rocks, oceanRot * new Vector3(1.8f, -0.5f, 16.6f), new Vector3(1.8f, 1.4f, 2.2f));
            Spawn("Rock", sphere, mRock, rocks, oceanRot * new Vector3(0.2f, -0.4f, 14.2f), new Vector3(1.1f, 1f, 1.2f));

            // ---------- Exhibits ----------
            var exhibitsRoot = new GameObject("Exhibits").transform;
            int order = 0;

            // Centre hero: iridescent crystal.
            {
                Spawn("Hero Pedestal", cylinder, mStone, exhibitsRoot, new Vector3(0, 1.4f, 0), new Vector3(2.4f, 1.2f, 2.4f));
                Spawn("Hero Pedestal Trim", ringXZ, Emissive(new Color(1.2f, 0.5f, 2.2f), "HeroTrim"), exhibitsRoot, new Vector3(0, 2.0f, 0), new Vector3(1.22f, 1f, 1.22f));
                var ex = MakeExhibit(exhibitsRoot, "Iridescent Crystal", new Vector3(0, 4.1f, 0), order++,
                    "Thin-film interference • env reflections • glints",
                    "Hue shifts with viewing angle like a soap bubble or beetle shell, using a cosine colour palette driven by fresnel and noise. Faceted reflections and view-dependent sparkle cells sell the gem. Used for collectibles, magic crystals and power cores.",
                    7f, 6f);
                var g = Spawn("Crystal", gem, mCrystal, ex.transform, Vector3.zero, Vector3.one * 1.1f);
                AddSpinner(g, new Vector3(0, 35f, 0), 0.2f);
                AddPointLight(ex.transform, new Vector3(0, -0.6f, 0), new Color(0.7f, 0.5f, 1f), 6f, 6f);
            }

            var ring = new (string title, string tech, string desc, Color tint)[]
            {
                ("Toon / Cel Shading", "Banded light ramp • hard specular • rim light • inverted-hull outline",
                    "Lighting is quantised into crisp bands, the specular is a hard-edged blob and the rim light only shows on the lit side. A second pass extrudes back faces in clip space for a constant-width ink outline. The look behind anime-styled RPGs and stylised open-world adventures.",
                    new Color(1f, 0.6f, 0.35f)),
                ("Hologram", "Fresnel • world-space scanlines • flicker • vertex glitch",
                    "Additive transparency with a fresnel edge glow, scrolling world-space scanlines and a sweeping scan band. Random horizontal slices are displaced in the vertex shader for a digital glitch. A sci-fi staple for comms, mission briefings and holo-maps.",
                    new Color(0.3f, 0.9f, 1.4f)),
                ("Dissolve / Burn", "3D noise clip • ember edge • upward sweep • dissolving shadows",
                    "A 3D fbm noise field is compared against a threshold and clipped; a narrow band above the cut glows from white-hot to deep red with charring. Shadow and depth passes clip too, so the shadow burns away with the mesh. Classic for enemy deaths, teleports and spells in action RPGs.",
                    new Color(1.4f, 0.5f, 0.15f)),
                ("Energy Shield", "Hex lattice • depth intersection glow • impact ripples",
                    "Reads the camera depth texture to light up wherever the dome cuts through geometry. A hex grid with twinkling cells, rising energy pulses and periodic impact ripples (random hit point + expanding ring on the sphere) make it feel alive. Seen on shields and base domes in sci-fi shooters.",
                    new Color(0.3f, 0.8f, 1.6f)),
                ("Molten Lava", "Voronoi crust • domain-warped flow • vertex displacement",
                    "Voronoi F2−F1 splits the surface into crust plates; the cracks show domain-warped flowing magma in HDR so bloom makes it glow. Plates are pushed out in the vertex shader and heat bleeds into their edges. Built for volcanic levels and fire-boss arenas.",
                    new Color(1.6f, 0.45f, 0.1f)),
                ("Dimensional Portal", "Polar vortex • seamless 3D noise • fake tunnel depth",
                    "Converts UVs to polar coordinates and twists the angle more toward the centre. Noise is sampled on a circle (cos/sin of the angle) so it never seams, while 1/r fakes a tunnel rushing away. A glowing event-horizon rim and orbiting sparks finish it. Used for gates, rifts and level exits.",
                    new Color(1.1f, 0.4f, 1.6f)),
            };

            for (int i = 0; i < ring.Length; i++)
            {
                float ang = Mathf.Deg2Rad * (90f + i * 60f);
                Vector3 outward = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                Vector3 basePos = outward * 6f;
                var tint = ring[i].tint;

                Spawn($"Pedestal {i + 1}", cylinder, mStone, exhibitsRoot, basePos + new Vector3(0, 1.4f, 0), new Vector3(1.8f, 1.2f, 1.8f));
                Spawn($"Pedestal Trim {i + 1}", ringXZ, Emissive(tint * 1.4f, $"Trim{i + 1}"), exhibitsRoot, basePos + new Vector3(0, 2.0f, 0), new Vector3(0.92f, 1f, 0.92f));

                var ex = MakeExhibit(exhibitsRoot, ring[i].title, basePos + new Vector3(0, 3.2f, 0), order++, ring[i].tech, ring[i].desc, 5f, 8f);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                AddPointLight(exhibitsRoot, basePos + outward * 1.6f + new Vector3(0, 3.6f, 0), tint, 4f, 2.5f);
                AddLabel(ex.transform, ring[i].title, new Vector3(0, 1.75f, 0), Color.white, 0.03f);

                switch (i)
                {
                    case 0:
                    {
                        var k = Spawn("Toon Knot", knot, mToon, ex.transform, Vector3.zero, Vector3.one * 0.55f);
                        AddSpinner(k, new Vector3(15f, 40f, 0), 0.12f);
                        var b = Spawn("Toon Ball", sphere, mToonTeal, ex.transform, new Vector3(0.95f, -0.75f, -0.4f), Vector3.one * 0.5f);
                        AddSpinner(b, new Vector3(0, 60f, 0), 0.08f);
                        break;
                    }
                    case 1:
                    {
                        var h = Spawn("Holo Knot", knot35, mHolo, ex.transform, Vector3.zero, Vector3.one * 0.6f);
                        AddSpinner(h, new Vector3(0, 45f, 0), 0.1f);
                        var r = Spawn("Holo Ring", ringXZ, mHolo, ex.transform, new Vector3(0, -0.9f, 0), Vector3.one * 0.85f);
                        AddSpinner(r, new Vector3(0, -90f, 0), 0f);
                        var r2 = Spawn("Holo Ring 2", ringXZ, mHolo, ex.transform, new Vector3(0, -0.75f, 0), Vector3.one * 0.6f);
                        AddSpinner(r2, new Vector3(0, 120f, 0), 0f);
                        break;
                    }
                    case 2:
                    {
                        var c = Spawn("Dissolve Cube", cube, mDissolve, ex.transform, Vector3.zero, Vector3.one * 1.25f);
                        c.transform.localRotation = Quaternion.Euler(35f, 45f, 0f);
                        AddSpinner(c, new Vector3(0, 25f, 0), 0.1f, Space.World);
                        break;
                    }
                    case 3:
                    {
                        // Dome centred on the pedestal top so it intersects the pedestal.
                        var dome = Spawn("Shield Dome", sphere, mShield, exhibitsRoot, basePos + new Vector3(0, 2.0f, 0), Vector3.one * 2.7f);
                        dome.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        var core = Spawn("Shielded Core", knot, mToonTeal, ex.transform, new Vector3(0, -0.45f, 0), Vector3.one * 0.28f);
                        AddSpinner(core, new Vector3(20f, 70f, 0), 0.1f);
                        ex.focusOffset = new Vector3(0, -0.6f, 0);
                        break;
                    }
                    case 4:
                    {
                        var l = Spawn("Lava Planet", sphere, mLava, ex.transform, Vector3.zero, Vector3.one * 1.7f);
                        AddSpinner(l, new Vector3(0, 12f, 4f), 0.12f);
                        break;
                    }
                    case 5:
                    {
                        var frame = Spawn("Portal Frame", ringXY, mMetal, ex.transform, new Vector3(0, 0.1f, 0), Vector3.one);
                        var disc = Spawn("Portal Vortex", quad, mPortal, ex.transform, new Vector3(0, 0.1f, 0), Vector3.one * 2.35f);
                        disc.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        frame.transform.localRotation = Quaternion.identity;
                        break;
                    }
                }
            }

            // ---------- Outer ring: advanced techniques ----------
            Mesh grass = SaveAsset(MeshGen.GrassPatch(1.5f, 9000, 11), MeshDir + "/GrassPatch.asset");
            Mesh furBall = SaveAsset(MeshGen.FurShells(MeshGen.UVSphere(96, 48, 0.5f), 28), MeshDir + "/FurBallShells.asset");
            Mesh terrain = SaveAsset(MeshGen.TerrainDisc(3.4f, 150, 1.6f, 5), MeshDir + "/ScannerTerrain.asset");
            Mesh annulus = SaveAsset(MeshGen.Annulus(0.3f, 1f, 160, 12), MeshDir + "/AccretionDisk.asset");
            Mesh bbQuad = SaveAsset(MeshGen.PaddedQuad(), MeshDir + "/BillboardQuad.asset");

            var mGrass = SaveAsset(NewMat("ShaderShowcase/WindGrass"), MatDir + "/WindGrass.mat");
            var mFur = SaveAsset(NewMat("ShaderShowcase/Fur"), MatDir + "/Fur.mat");
            var mIce = SaveAsset(NewMat("ShaderShowcase/Ice"), MatDir + "/Ice.mat");
            var mGlass = SaveAsset(NewMat("ShaderShowcase/Ice"), MatDir + "/FlaskGlass.mat");
            mGlass.SetFloat("_Refraction", 0.025f);
            mGlass.SetFloat("_FrostAmount", 0.05f);
            mGlass.SetColor("_CrackColor", Color.black);
            mGlass.SetColor("_Tint", new Color(0.9f, 0.95f, 1f));
            mGlass.SetColor("_DeepTint", new Color(0.85f, 0.9f, 1f));
            var mHole = SaveAsset(NewMat("ShaderShowcase/BlackHole"), MatDir + "/BlackHole.mat");
            var mDisk = SaveAsset(NewMat("ShaderShowcase/AccretionDisk"), MatDir + "/AccretionDisk.mat");
            var mMeta = SaveAsset(NewMat("ShaderShowcase/RaymarchMetaballs"), MatDir + "/LiquidMetal.mat");
            var mFire = SaveAsset(NewMat("ShaderShowcase/VolumetricFireball"), MatDir + "/Fireball.mat");
            var mScan = SaveAsset(NewMat("ShaderShowcase/TerrainScanner"), MatDir + "/TerrainScanner.mat");
            var mPotion = SaveAsset(NewMat("ShaderShowcase/WobblyLiquid"), MatDir + "/Potion.mat");
            var mEye = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/ToonEye.mat");
            mEye.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.08f));
            mEye.SetColor("_ShadowColor", new Color(0.02f, 0.02f, 0.04f));
            mEye.SetFloat("_SpecSize", 0.5f);
            mEye.SetFloat("_OutlineWidth", 0f);
            var mCork = SaveAsset(LitMat(new Color(0.45f, 0.3f, 0.18f), 0f, 0.2f), MatDir + "/Cork.mat");
            var mSoil = SaveAsset(LitMat(new Color(0.12f, 0.08f, 0.05f), 0f, 0.1f), MatDir + "/Soil.mat");

            var ring2 = new (string title, string tech, string desc, Color tint, bool wide)[]
            {
                ("Wind Grass", "Per-blade vertex wind • rolling gusts • interactive bending • back-lit blades",
                    "9,000 blades in one mesh. A scrolling world-space noise field drives gusts you can watch roll across the meadow; each blade bends with the square of its height. A glowing orb pushes blades aside through a global shader vector, and back light glows through the thin blades. The core trick behind open-world meadows.",
                    new Color(0.6f, 1.2f, 0.4f), true),
                ("Shell Fur", "28 stacked shells • tapered strands • gravity & inertia • drag it with the mouse",
                    "The mesh is duplicated into 28 shells pushed out along the normal. Each shell keeps only pixels inside randomly-tall, tapering strands, so together they read as hair. Gravity always pulls the strands down, and a spring driven by the object's motion makes them lag, flop and wobble when it hops, spins or is dragged around (left-drag it and let go). Roots are darkened and an anisotropic highlight runs along the strands. Used for creature fur, carpets and moss.",
                    new Color(1.4f, 0.6f, 0.8f), false),
                ("Refractive Ice", "Screen-space refraction • chromatic dispersion • parallax cracks • frost",
                    "Samples the scene behind the shard with an offset from the surface normal, splitting red, green and blue by different amounts for a prism fringe. Voronoi cracks are drawn at three fake depths so they appear to sit inside the ice, and fresnel-driven frost milks the edges. Typical of frozen biomes and ice spells.",
                    new Color(0.5f, 0.9f, 1.6f), false),
                ("Black Hole", "Gravitational lensing • photon ring • Doppler-beamed accretion disk",
                    "A camera-facing billboard re-samples the scene pulled toward its centre by 1/r, so the sky and stage bend around it and flip into an Einstein ring near the horizon. A depth-only pass hides the far side of the accretion disk, which spins faster on the inside and is brighter on the side moving toward you.",
                    new Color(1.6f, 0.7f, 0.3f), false),
                ("Liquid Metal", "Ray-marched SDF • smooth-min metaballs • reflections • depth output",
                    "No mesh for the blobs at all: each pixel marches a ray through a signed-distance field of orbiting spheres merged with a smooth minimum. Normals come from the field's gradient, it reflects the sky with an oily sheen, and it writes real depth so it sits correctly in the world. Think liquid-metal villains and slime bosses.",
                    new Color(0.7f, 0.8f, 1.4f), false),
                ("Volumetric Fireball", "Ray-marched density • emission/absorption • black-body colour",
                    "Marches 36 samples through a sphere of swirling, rising 3D noise and integrates emission and absorption front-to-back, coloured by temperature from deep red to white. Jittered sampling hides banding and it stops at opaque geometry using the depth buffer. Built for spell projectiles, explosions and suns.",
                    new Color(1.8f, 0.6f, 0.15f), false),
                ("Topographic Scanner", "Expanding scan pulse • AA contour lines • survey grid • POI pings",
                    "A pulse sweeps out from the centre; behind the wavefront the terrain lights up with screen-derivative anti-aliased contour lines, a survey grid and pinging points of interest, which fade until the next pulse. The detective-vision / scanner look of sci-fi exploration games.",
                    new Color(0.3f, 1.4f, 1.2f), true),
                ("Potion Flask", "World-space fill plane • slosh spring • back-face surface • bubbles",
                    "The liquid mesh is clipped by a level plane in world space, so it stays flat as the flask tilts; a damped spring fed by the flask's motion tilts the plane for slosh. Back faces seen through the cut become the liquid's top, with a foam line and rising bubbles, inside refractive glass. Health potions and mana flasks everywhere.",
                    new Color(0.4f, 1.6f, 0.6f), false),
            };

            for (int i = 0; i < ring2.Length; i++)
            {
                float ang = Mathf.Deg2Rad * (112.5f + i * 45f);
                Vector3 outward = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                Vector3 basePos = outward * 9.6f;
                var r2 = ring2[i];
                float pedR = r2.wide ? 3.4f : 1.8f;
                float pedH = r2.wide ? 0.8f : 1.2f;
                float top = 0.8f + pedH;

                Spawn($"Outer Pedestal {i + 1}", cylinder, mStone, exhibitsRoot, basePos + new Vector3(0, 0.8f + pedH * 0.5f, 0), new Vector3(pedR, pedH, pedR));
                Spawn($"Outer Trim {i + 1}", ringXZ, Emissive(r2.tint * 1.4f, $"OuterTrim{i + 1}"), exhibitsRoot, basePos + new Vector3(0, top, 0), new Vector3(pedR * 0.51f, 1f, pedR * 0.51f));

                float exY = r2.wide ? top + 0.45f : top + 1.2f;
                var ex = MakeExhibit(exhibitsRoot, r2.title, basePos + new Vector3(0, exY, 0), order++, r2.tech, r2.desc, r2.wide ? 5.5f : 5f, r2.wide ? 28f : 8f);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                AddPointLight(exhibitsRoot, basePos + outward * 1.8f + new Vector3(0, top + 1.6f, 0), r2.tint, 4.5f, 2.5f);
                AddLabel(ex.transform, r2.title, new Vector3(0, r2.wide ? 1.9f : 1.75f, 0), Color.white, 0.03f);
                Vector3 topLocal = new Vector3(0, top - exY, 0); // pedestal top relative to exhibit

                switch (i)
                {
                    case 0:
                    {
                        Spawn("Soil", cylinder, mSoil, ex.transform, topLocal + new Vector3(0, 0.02f, 0), new Vector3(3.1f, 0.04f, 3.1f));
                        var g = Spawn("Grass", grass, mGrass, ex.transform, topLocal + new Vector3(0, 0.03f, 0), Vector3.one);
                        g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
                        var orb = Spawn("Wind Orb", sphere, Emissive(new Color(2.5f, 2.2f, 0.8f), "Orb"), ex.transform, topLocal + new Vector3(0, 0.3f, 0), Vector3.one * 0.18f);
                        var gi = orb.AddComponent<ShowcaseGrassInteractor>();
                        gi.center = g.transform;
                        AddPointLight(orb.transform, Vector3.zero, new Color(1f, 0.9f, 0.5f), 1.5f, 1.5f);
                        break;
                    }
                    case 1:
                    {
                        var fur = Spawn("Fur Ball", furBall, mFur, ex.transform, Vector3.zero, Vector3.one * 1.3f);
                        // Hops about (and can be grabbed); the fur reacts to every move.
                        fur.AddComponent<ShowcaseFurDynamics>();
                        // Little eyes so it reads as a creature.
                        foreach (float side in new[] { -1f, 1f })
                        {
                            var eye = Spawn("Eye", sphere, mEye, fur.transform, new Vector3(0.16f * side, 0.12f, -0.6f), new Vector3(0.12f, 0.17f, 0.08f));
                            eye.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        }
                        break;
                    }
                    case 2:
                    {
                        var shards = new (Vector3 pos, Vector3 scale, Vector3 rot)[]
                        {
                            (new Vector3(0, -0.1f, 0), new Vector3(0.55f, 1.15f, 0.55f), new Vector3(0, 10, 4)),
                            (new Vector3(0.45f, -0.55f, 0.1f), new Vector3(0.32f, 0.7f, 0.32f), new Vector3(0, 40, -28)),
                            (new Vector3(-0.42f, -0.6f, -0.12f), new Vector3(0.36f, 0.62f, 0.36f), new Vector3(10, 70, 30)),
                            (new Vector3(0.1f, -0.75f, -0.4f), new Vector3(0.25f, 0.45f, 0.25f), new Vector3(-30, 0, 10)),
                            (new Vector3(-0.15f, -0.78f, 0.42f), new Vector3(0.22f, 0.4f, 0.22f), new Vector3(35, 20, -5)),
                        };
                        var cluster = new GameObject("Ice Cluster").transform;
                        cluster.SetParent(ex.transform, false);
                        foreach (var s in shards)
                        {
                            var shard = Spawn("Ice Shard", gem, mIce, cluster, s.pos, s.scale * 0.6f);
                            shard.transform.localRotation = Quaternion.Euler(s.rot);
                        }
                        AddSpinner(cluster.gameObject, new Vector3(0, 12f, 0), 0f);
                        break;
                    }
                    case 3:
                    {
                        ex.transform.position += Vector3.up * 0.4f;
                        var hole = Spawn("Black Hole (lens)", bbQuad, mHole, ex.transform, Vector3.zero, Vector3.one * 2.6f);
                        hole.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        var disk = Spawn("Accretion Disk", annulus, mDisk, ex.transform, Vector3.zero, Vector3.one * 2.2f);
                        disk.transform.localRotation = Quaternion.Euler(14f, 0f, 9f);
                        disk.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        ex.focusDistance = 6f;
                        break;
                    }
                    case 4:
                    {
                        var m = Spawn("Liquid Metal", cube, mMeta, ex.transform, Vector3.zero, Vector3.one * 1.9f);
                        m.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        break;
                    }
                    case 5:
                    {
                        var f = Spawn("Fireball", sphere, mFire, ex.transform, Vector3.zero, Vector3.one * 1.9f);
                        f.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        AddSpinner(f, Vector3.zero, 0.12f);
                        AddPointLight(ex.transform, Vector3.zero, new Color(1f, 0.5f, 0.15f), 6f, 5f);
                        break;
                    }
                    case 6:
                    {
                        Spawn("Scanner Terrain", terrain, mScan, ex.transform, topLocal + new Vector3(0, 0.01f, 0), Vector3.one);
                        ex.focusOffset = new Vector3(0, -0.2f, 0);
                        break;
                    }
                    case 7:
                    {
                        var flask = new GameObject("Flask").transform;
                        flask.SetParent(ex.transform, false);
                        flask.localPosition = new Vector3(0, -0.15f, 0);
                        var liquidGo = Spawn("Potion Liquid", sphere, mPotion, flask, Vector3.zero, Vector3.one * 1.12f);
                        Spawn("Flask Glass", sphere, mGlass, flask, Vector3.zero, Vector3.one * 1.22f);
                        Spawn("Flask Neck", cylinder, mGlass, flask, new Vector3(0, 0.75f, 0), new Vector3(0.36f, 0.45f, 0.36f));
                        Spawn("Cork", cylinder, mCork, flask, new Vector3(0, 1.02f, 0), new Vector3(0.3f, 0.2f, 0.3f));
                        var wob = flask.gameObject.AddComponent<ShowcaseLiquidWobble>();
                        wob.liquid = liquidGo.GetComponent<MeshRenderer>();
                        AddPointLight(ex.transform, new Vector3(0, -0.2f, 0), new Color(0.4f, 1f, 0.5f), 3f, 3f);
                        break;
                    }
                }
            }

            // ---------- Islands: surfaces & materials ----------
            Mesh snowField = SaveAsset(MeshGen.PolarTerrain(1.9f, 60, 160, (x, z) =>
                Mathf.Max(0f, Mathf.PerlinNoise(x * 0.9f + 31f, z * 0.9f + 7f) - 0.35f) * 0.35f + Mathf.PerlinNoise(x * 3f + 5f, z * 3f) * 0.04f), MeshDir + "/SnowField.asset");
            Mesh dunes = SaveAsset(MeshGen.PolarTerrain(1.9f, 70, 180, (x, z) =>
            {
                var dir = new Vector2(0.9f, 0.44f).normalized;
                float along = x * dir.x + z * dir.y;
                float across = -x * dir.y + z * dir.x;
                float s = along * 0.75f + Mathf.PerlinNoise(x * 0.6f + 3f, z * 0.6f + 9f) * 1.1f + Mathf.Sin(across * 1.4f) * 0.18f;
                float r = s - Mathf.Floor(s);
                float profile = r < 0.72f ? Mathf.SmoothStep(0f, 1f, r / 0.72f) : Mathf.SmoothStep(0f, 1f, (1f - r) / 0.28f);
                return profile * 0.6f + Mathf.PerlinNoise(x * 2f, z * 2f) * 0.06f;
            }), MeshDir + "/Dunes.asset");
            Mesh wireKnot = SaveAsset(MeshGen.Barycentric(MeshGen.TorusKnot(2, 3, 90, 9, 1f, 0.34f)), MeshDir + "/WireKnot.asset");
            Mesh flatDisc = SaveAsset(MeshGen.Grid(3.9f, 4), MeshDir + "/RainGround.asset");

            var mSnow = SaveAsset(NewMat("ShaderShowcase/Snow"), MatDir + "/Snow.mat");
            var mSnowRock = SaveAsset(NewMat("ShaderShowcase/Snow"), MatDir + "/SnowCappedRock.mat");
            mSnowRock.SetFloat("_Coverage", 0.38f);
            mSnowRock.SetFloat("_SnowHeight", 0.05f);
            mSnowRock.SetFloat("_UseTrail", 0f);
            var mSnowBall = SaveAsset(NewMat("ShaderShowcase/Snow"), MatDir + "/SnowBall.mat");
            mSnowBall.SetFloat("_Coverage", 1.5f);
            mSnowBall.SetFloat("_SnowHeight", 0f);
            mSnowBall.SetFloat("_UseTrail", 0f);
            var mSand = SaveAsset(NewMat("ShaderShowcase/SandDunes"), MatDir + "/SandDunes.mat");
            var mFoil = SaveAsset(NewMat("ShaderShowcase/HolographicFoil"), MatDir + "/HolographicFoil.mat");
            var mRain = SaveAsset(NewMat("ShaderShowcase/RainySurface"), MatDir + "/RainySurface.mat");
            var mBubble = SaveAsset(NewMat("ShaderShowcase/SoapBubble"), MatDir + "/SoapBubble.mat");
            var mWire = SaveAsset(NewMat("ShaderShowcase/WireframeBuild"), MatDir + "/WireframeBuild.mat");
            mWire.SetFloat("_MinY", -1.85f);
            mWire.SetFloat("_MaxY", 1.85f);
            var mStreak = SaveAsset(NewMat("ShaderShowcase/RainStreak"), MatDir + "/RainStreak.mat");
            var mIsland = SaveAsset(LitMat(new Color(0.2f, 0.18f, 0.22f), 0f, 0.3f), MatDir + "/IslandRock.mat");
            var mPole = SaveAsset(LitMat(new Color(0.08f, 0.08f, 0.1f), 0.8f, 0.6f), MatDir + "/LampPole.mat");

            var ring3 = new (string title, string tech, string desc, Color tint, bool wide)[]
            {
                ("Deformable Snow", "Normal-based coverage • vertex thickness • persistent trail texture • sparkle",
                    "Snow settles wherever the surface faces up, with noise breaking up the edge, and the vertex shader thickens it. A rolling snowball paints into a small texture the shader samples, carving a groove that slowly refills. Shaded with blue shadows, subsurface glow and ice-crystal glints. The deformable-snow look of winter adventure games.",
                    new Color(0.7f, 0.9f, 1.5f), true),
                ("Desert Sand", "Wind ripples • contrast diffuse • ocean specular • grain glitter",
                    "Ripples run across the wind and fade on steep slip faces. A broad, shimmering specular rolls across the dunes, every sand grain gets its own random micro-normal for glitter, and the silhouettes glow. The shimmering desert look made famous by atmospheric desert-journey games.",
                    new Color(1.6f, 0.9f, 0.4f), true),
                ("Holographic Foil", "Diffraction rainbow • star-field foil pattern • tilt glare • gold frame",
                    "Card art is drawn procedurally (frame, star emblem, text box). The foil maps viewing angle to a rainbow hue like a diffraction grating, adds an embossed sparkle pattern, and a glare band sweeps across as the card tilts. The gold frame reflects the environment. Ultra-rare cards in collectible card games.",
                    new Color(1.4f, 0.6f, 1.6f), false),
                ("Rain-Soaked Street", "Voronoi cobbles • wetness & puddles • raindrop ripples • reflections",
                    "Cobblestones come from 2D Voronoi with domed normals. Wetness darkens and saturates the stone and makes it glossy, puddles pool in the grout and low spots, and raindrop rings ripple the water. Reflections use the sky probe and sharpen as the surface gets wetter. Rainy streets in open-world and noir games.",
                    new Color(0.6f, 0.75f, 1.2f), true),
                ("Soap Bubbles", "Thin-film interference • gravity drain • fresnel transparency • wobble",
                    "Film thickness swirls with noise and drains toward the bottom; light reflecting off the film's two surfaces interferes, giving the shifting colour bands, which change with viewing angle. Mostly clear facing you and reflective at the edges, with a sharp highlight and wobbling surface. Whimsical worlds and magic shields.",
                    new Color(1.0f, 1.2f, 1.6f), false),
                ("Wireframe Build", "Barycentric AA wires • rising scan plane • energy pulses",
                    "Each triangle carries barycentric coordinates, so the shader can draw crisp, pixel-width glowing edges with screen-space derivatives. A scan plane rises through the model: above it only the energy wireframe exists, at it a hot construction line, below it the finished hull. The building-placement look of strategy and sci-fi games.",
                    new Color(0.3f, 1.2f, 2.0f), false),
            };

            for (int i = 0; i < ring3.Length; i++)
            {
                float ang = Mathf.Deg2Rad * (30f + i * 60f);
                Vector3 outward = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
                Vector3 basePos = outward * 15.5f;
                var r3 = ring3[i];
                const float top = 1.2f;

                Spawn($"Island {i + 1}", cylinder, mIsland, exhibitsRoot, basePos + new Vector3(0, top - 3.1f, 0), new Vector3(4.2f, 6.2f, 4.2f));
                Spawn($"Island Trim {i + 1}", ringXZ, Emissive(r3.tint * 1.3f, $"IslandTrim{i + 1}"), exhibitsRoot, basePos + new Vector3(0, top, 0), new Vector3(2.12f, 1f, 2.12f));

                float exY = r3.wide ? top + 0.45f : top + 1.4f;
                var ex = MakeExhibit(exhibitsRoot, r3.title, basePos + new Vector3(0, exY, 0), order++, r3.tech, r3.desc, r3.wide ? 6f : 5f, r3.wide ? 30f : 8f);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                AddPointLight(exhibitsRoot, basePos + outward * 2.2f + new Vector3(0, top + 1.8f, 0), r3.tint, 5f, 2.5f);
                AddLabel(ex.transform, r3.title, new Vector3(0, r3.wide ? 2.1f : 1.9f, 0), Color.white, 0.03f);
                Vector3 topLocal = new Vector3(0, top - exY, 0);

                switch (i)
                {
                    case 0:
                    {
                        var field = Spawn("Snow Field", snowField, mSnow, ex.transform, topLocal + new Vector3(0, 0.01f, 0), Vector3.one);
                        Spawn("Snowy Rock", sphere, mSnowRock, ex.transform, topLocal + new Vector3(-0.9f, 0.1f, 0.5f), new Vector3(0.9f, 0.6f, 0.75f));
                        Spawn("Snowy Rock", sphere, mSnowRock, ex.transform, topLocal + new Vector3(0.8f, 0.05f, 0.9f), new Vector3(0.6f, 0.45f, 0.55f));
                        var ball = Spawn("Snowball", sphere, mSnowBall, ex.transform, topLocal + new Vector3(0, 0.2f, 0), Vector3.one * 0.36f);
                        var trail = field.AddComponent<ShowcaseSnowTrail>();
                        trail.snowball = ball.transform;
                        trail.areaSize = 3.8f;
                        ex.focusOffset = new Vector3(0, -0.3f, 0);
                        break;
                    }
                    case 1:
                    {
                        Spawn("Dunes", dunes, mSand, ex.transform, topLocal + new Vector3(0, 0.01f, 0), Vector3.one);
                        ex.focusOffset = new Vector3(0, -0.25f, 0);
                        break;
                    }
                    case 2:
                    {
                        var card = Spawn("Foil Card", cube, mFoil, ex.transform, Vector3.zero, new Vector3(1.3f, 1.85f, 0.03f));
                        var sp = card.AddComponent<ShowcaseSpinner>();
                        sp.swingAngle = 38f;
                        sp.swingSpeed = 0.9f;
                        sp.bobHeight = 0.08f;
                        break;
                    }
                    case 3:
                    {
                        Spawn("Wet Cobbles", flatDisc, mRain, ex.transform, topLocal + new Vector3(0, 0.01f, 0), Vector3.one);
                        // A lamp to catch in the puddles.
                        Spawn("Lamp Pole", cylinder, mPole, ex.transform, topLocal + new Vector3(1.1f, 0.9f, 0.7f), new Vector3(0.07f, 1.8f, 0.07f));
                        var bulb = Spawn("Lamp Bulb", sphere, Emissive(new Color(3f, 2.2f, 1.2f), "LampBulb"), ex.transform, topLocal + new Vector3(1.1f, 1.85f, 0.7f), Vector3.one * 0.18f);
                        AddPointLight(bulb.transform, Vector3.zero, new Color(1f, 0.75f, 0.45f), 4f, 4f);
                        AddRain(ex.transform, topLocal + new Vector3(0, 3.2f, 0), mStreak);
                        ex.focusOffset = new Vector3(0, -0.2f, 0);
                        break;
                    }
                    case 4:
                    {
                        var b1 = Spawn("Bubble", sphere, mBubble, ex.transform, new Vector3(0, 0.1f, 0), Vector3.one * 1.3f);
                        AddSpinner(b1, new Vector3(0, 10f, 0), 0.15f);
                        var b2 = Spawn("Bubble", sphere, mBubble, ex.transform, new Vector3(-0.85f, 0.75f, 0.3f), Vector3.one * 0.6f);
                        AddSpinner(b2, new Vector3(0, -15f, 0), 0.25f);
                        var b3 = Spawn("Bubble", sphere, mBubble, ex.transform, new Vector3(0.8f, -0.55f, 0.2f), Vector3.one * 0.42f);
                        AddSpinner(b3, new Vector3(0, 20f, 0), 0.2f);
                        foreach (var b in new[] { b1, b2, b3 }) b.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        break;
                    }
                    case 5:
                    {
                        var w = Spawn("Wireframe Knot", wireKnot, mWire, ex.transform, Vector3.zero, Vector3.one * 0.55f);
                        AddSpinner(w, new Vector3(0, 25f, 0), 0.08f);
                        break;
                    }
                }
            }

            BuildOuterRing(exhibitsRoot, ref order, cylinder, ringXZ, sphere, knot, cube, quad, mIsland, mToon, mToonTeal);
            BuildHell(exhibitsRoot, ref order, cylinder, sphere, gem, quad, ringXZ, mLava);
            BuildHeaven(exhibitsRoot, ref order, cylinder, sphere, ringXY);
            BuildRing5(exhibitsRoot, ref order, cylinder, sphere, cube, quad, ringXZ, gem, knot, mIsland);
            BuildRing6(exhibitsRoot, ref order, cylinder, sphere, cube, ringXZ, knot, mIsland);

            // Ocean + sky as viewable "exhibits".
            {
                var ex = MakeExhibit(exhibitsRoot, "Stylized Ocean", Quaternion.Euler(0f, 150f, 0f) * new Vector3(0, 0.3f, 15.0f), order++,
                    "Gerstner waves • depth colour • refraction • shoreline & crest foam",
                    "Three Gerstner waves move vertices in circles for sharp crests. The depth texture drives shallow-to-deep colour and animated foam where water meets rocks; the opaque texture gives refraction. Fresnel sky reflection and a tight sun glint finish the stylised sea look of sailing and island games.",
                    9f, 14f);
                ex.focusOffset = Vector3.zero;
            }
            {
                var ex = MakeExhibit(exhibitsRoot, "Aurora Night Sky", new Vector3(0, 7f, 0), order++,
                    "Procedural skybox • stars • ray-marched aurora curtains",
                    "No textures: a three-colour gradient, a 3D-cell star field that twinkles without pole pinching, aurora curtains built by marching 12 stacked noise layers through a flat sky plane, and a sun disc that follows the directional light. Typical of exploration and survival games' day/night skies.",
                    14f, -22f);
            }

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
            camData.stopNaN = true; // one bad pixel would otherwise bloom into a white blob
            var showcaseCam = camGo.AddComponent<ShowcaseCamera>();
            showcaseCam.overviewDistance = 72f;
            showcaseCam.overviewPitch = 28f;
            camGo.transform.position = new Vector3(-11f, 16f, -31f);
            camGo.transform.LookAt(new Vector3(0, 2.2f, 0));

            // Underwater screen effect rides on the camera; it only draws below the sea.
            {
                var mUnder = SaveAsset(NewMat("ShaderShowcase/Underwater"), MatDir + "/Underwater.mat");
                var uw = Spawn("Underwater Effect", quad, mUnder, camGo.transform, new Vector3(0, 0, 1f), Vector3.one);
                uw.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var hud = new GameObject("Showcase HUD").AddComponent<ShowcaseHUD>();
            hud.showcaseCamera = showcaseCam;

            var volGo = new GameObject("Global Volume (Post FX)");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile();

            // ---------- Save + lighting ----------
            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            BakeEnvironment(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[ShaderShowcase] Built " + ScenePath + " - press Play to tour the shaders.");
        }

        // ------------------------------------------------------------------ outer ring (ring 4)

        const float OuterRadius = 23f;
        const float OuterStartAngle = 15f; // offset from the ocean viewpoint at 300 deg

        static Vector3 OuterDir(int i)
        {
            float ang = Mathf.Deg2Rad * (OuterStartAngle + i * 60f);
            return new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
        }

        static bool NearOuterRing(Vector3 pos, float size)
        {
            pos.y = 0f;
            if (Vector3.Distance(pos, HellCentre) < 6.5f + size) return true;
            for (int i = 0; i < 6; i++)
            {
                if (Vector3.Distance(pos, OuterDir(i) * OuterRadius) < 3.2f + size) return true;
                if (Vector3.Distance(pos, OuterDir(i) * (OuterRadius + 5.5f)) < 2.5f + size) return true;
            }
            return false;
        }

        static void BuildOuterRing(Transform exhibitsRoot, ref int order, Mesh cylinder, Mesh ringXZ, Mesh sphere, Mesh knot, Mesh cube, Mesh quad,
            Material mIsland, Material mToon, Material mToonTeal)
        {
            const float top = 1.2f;
            const float poolRadius = 1.75f, poolDepth = 0.55f;

            // ---------- Meshes ----------
            Mesh basin = SaveAsset(MeshGen.Basin(poolRadius, poolDepth, 0.14f, 128), MeshDir + "/PoolBasin.asset");
            Mesh poolSurface = SaveAsset(MeshGen.PolarTerrain(poolRadius + 0.01f, 24, 96, (x, z) => 0f), MeshDir + "/PoolSurface.asset");
            Mesh flame = SaveAsset(MeshGen.Lathe(t => 0.34f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.55f))), 0.9f) * (1f - t * 0.45f), 1f, 48, 48), MeshDir + "/Flame.asset");
            Mesh bottle = SaveAsset(MeshGen.Lathe(t =>
            {
                if (t < 0.04f) return Mathf.Lerp(0.0f, 0.3f, Mathf.Sqrt(t / 0.04f));
                if (t < 0.55f) return 0.3f + 0.02f * Mathf.Sin(t * 12f);
                if (t < 0.78f) return Mathf.Lerp(0.3f, 0.085f, Mathf.SmoothStep(0f, 1f, (t - 0.55f) / 0.23f));
                if (t < 0.97f) return 0.085f + (t > 0.93f ? (t - 0.93f) * 0.8f : 0f);
                return Mathf.Lerp(0.117f, 0f, (t - 0.97f) / 0.03f);
            }, 1.15f, 96, 64), MeshDir + "/GlassBottle.asset");
            Mesh amphora = SaveAsset(MeshGen.Lathe(t => (0.08f + 0.17f * Mathf.Sin(Mathf.PI * Mathf.Min(t * 1.2f, 1f))) * Mathf.Sqrt(Mathf.Clamp01(t / 0.04f)) * (t > 0.96f ? (1f - t) / 0.04f : 1f), 0.6f, 48, 48), MeshDir + "/Amphora.asset");
            Mesh paper = SaveAsset(MeshGen.PolarTerrain(1.95f, 20, 96, (x, z) => 0f), MeshDir + "/PaperDisc.asset");

            // ---------- Materials ----------
            float waterLevel = top + poolDepth - 0.1f;
            var mPoolTiles = SaveAsset(NewMat("ShaderShowcase/CausticsSurface"), MatDir + "/CausticsPoolTiles.mat");
            mPoolTiles.SetFloat("_WaterLevel", waterLevel);
            var mPoolStone = SaveAsset(NewMat("ShaderShowcase/CausticsSurface"), MatDir + "/CausticsStone.mat");
            mPoolStone.SetFloat("_WaterLevel", waterLevel);
            mPoolStone.SetFloat("_Tiles", 0f);
            mPoolStone.SetColor("_ColorA", new Color(0.55f, 0.5f, 0.45f));
            mPoolStone.SetColor("_ColorB", new Color(0.35f, 0.33f, 0.32f));
            var mPoolClay = SaveAsset(NewMat("ShaderShowcase/CausticsSurface"), MatDir + "/CausticsClay.mat");
            mPoolClay.SetFloat("_WaterLevel", waterLevel);
            mPoolClay.SetFloat("_Tiles", 0f);
            mPoolClay.SetColor("_ColorA", new Color(0.75f, 0.42f, 0.25f));
            mPoolClay.SetColor("_ColorB", new Color(0.6f, 0.3f, 0.18f));
            var mPoolWater = SaveAsset(NewMat("ShaderShowcase/PoolWater"), MatDir + "/PoolWater.mat");

            var mFire = SaveAsset(NewMat("ShaderShowcase/ToonFire"), MatDir + "/ToonFire.mat");
            var mLog = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/ToonLog.mat");
            mLog.SetColor("_BaseColor", new Color(0.5f, 0.3f, 0.18f));
            mLog.SetColor("_ShadowColor", new Color(0.22f, 0.1f, 0.12f));
            var mToonStone = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/ToonStone.mat");
            mToonStone.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.7f));
            mToonStone.SetColor("_ShadowColor", new Color(0.22f, 0.2f, 0.32f));
            var mEmber = SaveAsset(NewMat("ShaderShowcase/RainStreak"), MatDir + "/Ember.mat");
            mEmber.SetColor("_Color", new Color(4f, 1.6f, 0.4f, 1f));

            var mGlass = SaveAsset(NewMat("ShaderShowcase/Glass"), MatDir + "/GlassClear.mat");
            var mGlassGreen = SaveAsset(NewMat("ShaderShowcase/Glass"), MatDir + "/GlassBottleGreen.mat");
            mGlassGreen.SetColor("_Tint", new Color(0.45f, 0.85f, 0.55f));
            var mGlassFrost = SaveAsset(NewMat("ShaderShowcase/Glass"), MatDir + "/GlassFrostedEtched.mat");
            mGlassFrost.SetFloat("_Frost", 1f);
            mGlassFrost.SetFloat("_Etched", 1f);
            mGlassFrost.SetColor("_Tint", new Color(0.9f, 0.85f, 1f));
            var mToonPink = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/ToonPink.mat");
            mToonPink.SetColor("_BaseColor", new Color(1f, 0.4f, 0.65f));
            mToonPink.SetColor("_ShadowColor", new Color(0.4f, 0.12f, 0.35f));

            var mBuilding = SaveAsset(NewMat("ShaderShowcase/InteriorMapping"), MatDir + "/InteriorMapping.mat");

            var mArc = SaveAsset(NewMat("ShaderShowcase/ElectricArc"), MatDir + "/ElectricArc.mat");
            var mElectrode = SaveAsset(LitMat(new Color(0.75f, 0.78f, 0.85f), 1f, 0.85f, new Color(0.15f, 0.3f, 0.9f)), MatDir + "/Electrode.mat");
            var mCopper = SaveAsset(LitMat(new Color(0.85f, 0.45f, 0.25f), 1f, 0.6f), MatDir + "/Copper.mat");
            var mPole = SaveAsset(LitMat(new Color(0.08f, 0.08f, 0.1f), 0.8f, 0.6f), MatDir + "/CoilBase.mat");

            var mInk = SaveAsset(NewMat("ShaderShowcase/InkHatching"), MatDir + "/InkHatching.mat");
            var mInkWarm = SaveAsset(NewMat("ShaderShowcase/InkHatching"), MatDir + "/InkHatchingWarm.mat");
            mInkWarm.SetColor("_WashColor", new Color(1f, 0.7f, 0.5f));
            var mInkPaper = SaveAsset(NewMat("ShaderShowcase/InkHatching"), MatDir + "/InkHatchingPaper.mat");
            mInkPaper.SetFloat("_WashAmount", 0f);

            var ring4 = new (string title, string tech, string desc, Color tint, float exHeight, float dist, float pitch)[]
            {
                ("Water Caustics", "Animated Voronoi caustics • sun-projected • RGB dispersion • refraction",
                    "Two layers of animated Voronoi cell edges form the bright web of light that a wavy surface focuses onto the pool floor. The pattern is projected from the water plane along the sun direction, split into red, green and blue for a chromatic fringe, and fades with depth and in shadow. A separate surface shader refracts and absorbs light. Pools and shallow seas in adventure games.",
                    new Color(0.4f, 1.3f, 1.6f), 0.4f, 5.6f, 34f),
                ("Toon Fire", "Noise-eroded alpha clip • hard colour bands • vertex sway • HDR",
                    "Rising 3D noise eats away the teardrop mesh with alpha clipping, more at the tip, so tongues of flame break off. Colour snaps into three hard bands: a dark outline at the eroded edge, an orange body and a yellow core where the flame faces you. The vertex shader sways and stretches it, and bloom does the glow. Cartoon campfires, torches and spells.",
                    new Color(1.6f, 0.6f, 0.15f), 0.55f, 4.6f, 14f),
                ("Glass & Refraction", "Opaque-texture refraction • dispersion • fresnel • frosted blur",
                    "The opaque texture behind the object is sampled with an offset from the view-space normal, with red, green and blue bent by different amounts. Thicker, grazing edges bend and tint more, and Schlick fresnel blends to the reflected environment. The frosted sphere blurs the refraction with a rotated disc of taps, etched in bands. Bottles, windows and potions.",
                    new Color(0.5f, 1.2f, 1.4f), 0.95f, 5f, 10f),
                ("Interior Mapping", "Ray-traced fake rooms • per-room randomness • curtains • glass fresnel",
                    "A plain box becomes an apartment block. For each window pixel the shader traces the view ray through an imaginary grid of rooms and shades whichever floor, ceiling or wall it hits, so rooms show real depth with no extra geometry. Each room has its own wallpaper, furniture, curtains and lights that switch on and off, and some flicker with a TV. City skylines in open-world games.",
                    new Color(1.4f, 1.1f, 0.6f), 1.75f, 7.5f, 6f),
                ("Electric Arcs", "Pinned fbm bolts • strobe re-strikes • branches • additive glow",
                    "Each bolt is a jagged fbm offset that is pinned to zero at both electrodes. The noise seed jumps 14 times a second, so the arc re-strikes and flashes, and short branches split off the main path. Every bolt has a white-hot core and a blue glow, drawn additively on three crossed strips so it reads from any angle; the light strobes in sync. Tesla coils, lightning spells and sci-fi hazards.",
                    new Color(0.5f, 0.8f, 2.0f), 1.4f, 4.8f, 6f),
                ("Ink Hatching", "Tonal hatch layers • screen-space pen lines • paper grain • wobbly outline",
                    "Lighting and shadow become a tone, and up to four layers of hatch lines at different angles fade in as it darkens; each line thickens smoothly, so there is no banding. Lines are drawn in screen space with a hand-drawn wobble and pen breaks, over paper grain and a faint watercolour wash, and the inverted-hull outline wavers like a pen. Sketchbook and comic looks in indie games.",
                    new Color(1.3f, 1.25f, 1.1f), 0.9f, 5f, 14f),
            };

            for (int i = 0; i < ring4.Length; i++)
            {
                Vector3 outward = OuterDir(i);
                Vector3 basePos = outward * OuterRadius;
                var r4 = ring4[i];

                Spawn($"Outer Island {i + 1}", cylinder, mIsland, exhibitsRoot, basePos + new Vector3(0, top - 3.1f, 0), new Vector3(4.2f, 6.2f, 4.2f));
                Spawn($"Outer Island Trim {i + 1}", ringXZ, Emissive(r4.tint * 1.3f, $"OuterTrim{i + 1}"), exhibitsRoot, basePos + new Vector3(0, top, 0), new Vector3(2.12f, 1f, 2.12f));

                float exY = top + r4.exHeight;
                var ex = MakeExhibit(exhibitsRoot, r4.title, basePos + new Vector3(0, exY, 0), order++, r4.tech, r4.desc, r4.dist, r4.pitch);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                AddLabel(ex.transform, r4.title, new Vector3(0, i == 3 ? 2.15f : 1.9f, 0), Color.white, 0.03f);
                Vector3 topLocal = new Vector3(0, top - exY, 0);
                if (i != 1 && i != 4)
                    AddPointLight(exhibitsRoot, basePos + outward * 2.2f + new Vector3(0, top + 1.8f, 0), r4.tint, 5f, 2.5f);

                switch (i)
                {
                    case 0: // Water caustics pool
                    {
                        Spawn("Pool Basin", basin, mPoolTiles, ex.transform, topLocal + new Vector3(0, 0.005f, 0), Vector3.one);
                        var poolArea = new Vector4(basePos.x, basePos.z, poolRadius + 0.01f, 0f);
                        foreach (var m in new[] { mPoolTiles, mPoolStone, mPoolClay }) m.SetVector("_PoolArea", poolArea);
                        Spawn("Pool Water", poolSurface, mPoolWater, ex.transform, topLocal + new Vector3(0, waterLevel - top, 0), Vector3.one)
                            .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        Spawn("Sunken Stone", sphere, mPoolStone, ex.transform, topLocal + new Vector3(-0.7f, 0.08f, 0.3f), new Vector3(0.55f, 0.3f, 0.45f));
                        Spawn("Sunken Stone", sphere, mPoolStone, ex.transform, topLocal + new Vector3(0.75f, 0.06f, -0.45f), new Vector3(0.35f, 0.22f, 0.4f));
                        Spawn("Sunken Stone", sphere, mPoolStone, ex.transform, topLocal + new Vector3(0.2f, 0.05f, 0.85f), new Vector3(0.3f, 0.18f, 0.28f));
                        var amph = Spawn("Sunken Amphora", amphora, mPoolClay, ex.transform, topLocal + new Vector3(0.45f, 0.17f, 0.1f), Vector3.one * 0.7f);
                        amph.transform.localRotation = Quaternion.Euler(0f, 30f, 90f);
                        ex.focusOffset = new Vector3(0, -0.2f, 0);
                        break;
                    }
                    case 1: // Toon campfire
                    {
                        for (int s = 0; s < 9; s++)
                        {
                            float a = s / 9f * Mathf.PI * 2f;
                            Spawn("Fire Stone", sphere, mToonStone, ex.transform, topLocal + new Vector3(Mathf.Cos(a) * 0.62f, 0.06f, Mathf.Sin(a) * 0.62f), new Vector3(0.26f, 0.18f, 0.22f));
                        }
                        for (int l = 0; l < 3; l++)
                        {
                            var log = Spawn("Log", cylinder, mLog, ex.transform, topLocal + new Vector3(0, 0.1f + l * 0.03f, 0), new Vector3(0.13f, 0.55f, 0.13f));
                            log.transform.localRotation = Quaternion.Euler(0f, l * 60f, 80f);
                        }
                        Vector3 fireBase = topLocal + new Vector3(0, 0.12f, 0);
                        Spawn("Flame", flame, mFire, ex.transform, fireBase, new Vector3(1f, 1.25f, 1f)).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        var f2 = Spawn("Flame Small", flame, mFire, ex.transform, fireBase + new Vector3(0.2f, 0, 0.05f), new Vector3(0.6f, 0.7f, 0.6f));
                        f2.transform.localRotation = Quaternion.Euler(0, 0, -14f);
                        var f3 = Spawn("Flame Small", flame, mFire, ex.transform, fireBase + new Vector3(-0.18f, 0, -0.08f), new Vector3(0.55f, 0.8f, 0.55f));
                        f3.transform.localRotation = Quaternion.Euler(8f, 0, 12f);
                        foreach (var f in new[] { f2, f3 }) f.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        AddEmbers(ex.transform, fireBase + new Vector3(0, 0.3f, 0), mEmber);
                        var lightGo = new GameObject("Fire Light");
                        lightGo.transform.SetParent(ex.transform, false);
                        lightGo.transform.localPosition = fireBase + new Vector3(0, 0.6f, -0.3f);
                        var fl = lightGo.AddComponent<Light>();
                        fl.type = LightType.Point; fl.color = new Color(1f, 0.55f, 0.2f); fl.range = 5f; fl.intensity = 4f; fl.shadows = LightShadows.None;
                        lightGo.AddComponent<ShowcaseLightFlicker>().mode = ShowcaseLightFlicker.Mode.Fire;
                        break;
                    }
                    case 2: // Glass
                    {
                        Spawn("Glass Bottle", bottle, mGlassGreen, ex.transform, topLocal + new Vector3(-0.75f, 0f, 0.1f), Vector3.one);
                        var stopper = Spawn("Bottle Stopper", sphere, mGlassFrost, ex.transform, topLocal + new Vector3(-0.75f, 1.17f, 0.1f), Vector3.one * 0.16f);
                        var gk = Spawn("Glass Knot", knot, mGlass, ex.transform, new Vector3(0.55f, 0.15f, 0f), Vector3.one * 0.38f);
                        AddSpinner(gk, new Vector3(10f, 30f, 0), 0.1f);
                        var fs = Spawn("Frosted Sphere", sphere, mGlassFrost, ex.transform, new Vector3(0.05f, -0.55f, -0.55f), Vector3.one * 0.62f);
                        AddSpinner(fs, new Vector3(0, 20f, 0), 0.05f);
                        foreach (var g in new[] { stopper, gk, fs }) g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        // Colourful things behind the glass to refract.
                        Spawn("Backdrop Ball", sphere, mToon, ex.transform, topLocal + new Vector3(-0.6f, 0.275f, 1.1f), Vector3.one * 0.55f);
                        Spawn("Backdrop Ball", sphere, mToonTeal, ex.transform, topLocal + new Vector3(0.25f, 0.225f, 1.25f), Vector3.one * 0.45f);
                        Spawn("Backdrop Ball", sphere, mToonPink, ex.transform, topLocal + new Vector3(0.95f, 0.25f, 0.9f), Vector3.one * 0.5f);
                        for (int s = 0; s < 7; s++)
                            Spawn("Backdrop Stripe", cube, s % 2 == 0 ? mToon : mToonTeal, ex.transform, new Vector3(-1.05f + s * 0.35f, 0.05f, 1.55f), new Vector3(0.17f, 1.9f, 0.08f));
                        break;
                    }
                    case 3: // Interior mapping building
                    {
                        var b = Spawn("Apartment Block", cube, mBuilding, ex.transform, topLocal + new Vector3(0, 1.68f, 0), new Vector3(1.65f, 3.36f, 1.65f));
                        b.transform.localRotation = Quaternion.Euler(0, 45f, 0);
                        ex.focusOffset = new Vector3(0, -0.1f, 0);
                        break;
                    }
                    case 4: // Electric arcs between two electrodes
                    {
                        float sphereY = 0f;
                        foreach (float side in new[] { -1f, 1f })
                        {
                            Vector3 x = new Vector3(side * 1.05f, 0, 0);
                            Spawn("Coil Base", cylinder, mPole, ex.transform, topLocal + x + new Vector3(0, 0.08f, 0), new Vector3(0.5f, 0.16f, 0.5f));
                            Spawn("Coil Pole", cylinder, mPole, ex.transform, topLocal + x + new Vector3(0, 0.7f, 0), new Vector3(0.12f, 1.25f, 0.12f));
                            for (int c = 0; c < 6; c++)
                                Spawn("Coil Winding", ringXZ, mCopper, ex.transform, topLocal + x + new Vector3(0, 0.35f + c * 0.12f, 0), new Vector3(0.11f, 1.6f, 0.11f));
                            Spawn("Electrode", sphere, mElectrode, ex.transform, x + new Vector3(0, sphereY, 0), Vector3.one * 0.42f);
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            var strip = Spawn("Arc Strip", quad, mArc, ex.transform, new Vector3(0, sphereY, 0), new Vector3(1.75f, 0.8f, 1f));
                            strip.transform.localRotation = Quaternion.Euler(k * 60f, 0, 0);
                            strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                        }
                        var lightGo = new GameObject("Arc Light");
                        lightGo.transform.SetParent(ex.transform, false);
                        lightGo.transform.localPosition = new Vector3(0, 0.1f, -0.4f);
                        var al = lightGo.AddComponent<Light>();
                        al.type = LightType.Point; al.color = new Color(0.45f, 0.65f, 1f); al.range = 5f; al.intensity = 4f; al.shadows = LightShadows.None;
                        var fl = lightGo.AddComponent<ShowcaseLightFlicker>();
                        fl.mode = ShowcaseLightFlicker.Mode.Electric; fl.amount = 0.6f;
                        break;
                    }
                    case 5: // Ink hatching still life
                    {
                        Spawn("Paper Ground", paper, mInkPaper, ex.transform, topLocal + new Vector3(0, 0.01f, 0), Vector3.one);
                        var ik = Spawn("Ink Knot", knot, mInk, ex.transform, new Vector3(0, 0.05f, 0), Vector3.one * 0.42f);
                        AddSpinner(ik, new Vector3(0, 20f, 0), 0.06f);
                        Spawn("Ink Sphere", sphere, mInkWarm, ex.transform, topLocal + new Vector3(-0.95f, 0.3f, -0.2f), Vector3.one * 0.6f);
                        var box = Spawn("Ink Box", cube, mInkWarm, ex.transform, topLocal + new Vector3(0.95f, 0.25f, 0.1f), Vector3.one * 0.5f);
                        box.transform.localRotation = Quaternion.Euler(0, 35f, 0);
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ heaven & hell

        static readonly Vector3 HellCentre = Quaternion.Euler(0f, -105f, 0f) * new Vector3(31f, 0f, 0f);   // angle 105 deg
        static readonly Vector3 HeavenCentre = Quaternion.Euler(0f, -225f, 0f) * new Vector3(31f, 8f, 0f); // angle 225 deg, floating

        static Mesh Column(float height, float radius)
        {
            return MeshGen.Lathe(t =>
            {
                float r;
                if (t < 0.05f) r = radius * 1.4f;                                   // base block
                else if (t < 0.09f) r = Mathf.Lerp(radius * 1.4f, radius, (t - 0.05f) / 0.04f);
                else if (t < 0.88f) r = radius * (1f - 0.08f * (t - 0.09f));        // gentle taper
                else if (t < 0.93f) r = Mathf.Lerp(radius * 0.94f, radius * 1.35f, (t - 0.88f) / 0.05f); // capital
                else r = radius * 1.35f;
                if (t < 0.01f) r *= t / 0.01f;          // close bottom
                if (t > 0.99f) r *= (1f - t) / 0.01f;   // close top
                return r;
            }, height, 120, 48);
        }

        static void BuildHell(Transform exhibitsRoot, ref int order, Mesh cylinder, Mesh sphere, Mesh gem, Mesh quad, Mesh ringXZ, Material mLava)
        {
            const float top = 1.0f;
            Vector3 C = HellCentre;
            Vector3 outward = new Vector3(C.x, 0, C.z).normalized;
            Quaternion rot = Quaternion.LookRotation(-outward);
            Vector3 W(float x, float y, float z) => C + rot * new Vector3(x, y, z);

            Mesh fireRing = SaveAsset(MeshGen.Lathe(t => 1.62f, 0.6f, 4, 160), MeshDir + "/FireWallRing.asset");
            Mesh column = SaveAsset(Column(2.2f, 0.3f), MeshDir + "/CorruptedColumn.asset");

            var mBasalt = SaveAsset(LitMat(new Color(0.09f, 0.06f, 0.06f), 0f, 0.35f), MatDir + "/HellBasalt.mat");
            var mCircle = SaveAsset(NewMat("ShaderShowcase/HellCircle"), MatDir + "/HellCircle.mat");
            var mFireWall = SaveAsset(NewMat("ShaderShowcase/HellfireWall"), MatDir + "/HellfireWall.mat");
            var mHaze = SaveAsset(NewMat("ShaderShowcase/HeatHaze"), MatDir + "/HeatHaze.mat");
            var mCorrupt = SaveAsset(NewMat("ShaderShowcase/Corruption"), MatDir + "/Corruption.mat");
            mCorrupt.SetFloat("_BaseY", top);
            mCorrupt.SetFloat("_Height", 2.9f);
            var mEmber = SaveAsset(NewMat("ShaderShowcase/RainStreak"), MatDir + "/HellEmber.mat");
            mEmber.SetColor("_Color", new Color(5f, 1.2f, 0.25f, 1f));

            var root = new GameObject("Hell").transform;
            root.SetParent(exhibitsRoot, false);

            Spawn("Hell Island", cylinder, mBasalt, root, new Vector3(C.x, top - 3.1f, C.z), new Vector3(9f, 6.2f, 9f));
            Spawn("Hell Island Trim", ringXZ, Emissive(new Color(3f, 0.35f, 0.05f), "HellTrim"), root, new Vector3(C.x, top, C.z), new Vector3(4.52f, 1f, 4.52f));
            // Jagged spikes around the back edge.
            var rnd = new System.Random(66);
            for (int k = 0; k < 9; k++)
            {
                float a = Mathf.Lerp(-80f, 80f, k / 8f) * Mathf.Deg2Rad;
                float h = 1.2f + (float)rnd.NextDouble() * 1.8f;
                var spike = Spawn("Hell Spike", gem, mBasalt, root, W(Mathf.Sin(a) * 3.9f, top + h * 0.3f, Mathf.Cos(a) * 3.9f), new Vector3(0.45f, h, 0.45f));
                spike.transform.rotation = Quaternion.Euler((float)rnd.NextDouble() * 20f - 10f, (float)rnd.NextDouble() * 360f, (float)rnd.NextDouble() * 20f - 10f);
            }
            AddPointLight(root, W(0f, top + 1.2f, -1.6f), new Color(1f, 0.25f, 0.05f), 7f, 4f);
            AddPointLight(root, W(-2.7f, top + 0.8f, 0.4f), new Color(1f, 0.4f, 0.1f), 4f, 3f);

            // 1) Summoning circle + fire wall.
            {
                var ex = MakeExhibit(exhibitsRoot, "Infernal Summoning Circle", W(0f, top + 0.4f, -0.2f), order++,
                    "Procedural runes • star polygon • polar rings • heartbeat pulse • fire wall",
                    "Everything is drawn in one fragment shader from polar coordinates: concentric rings, a band of runes whose strokes are picked from hash bits on a 3x3 lattice, and a seven-point star that turns against them. Lines get a hot core and an exponential glow that pulses like a heartbeat. A ring of additive hellfire, fbm flames through a black-body colour ramp, burns around it. Ritual circles and boss arenas.",
                    6.2f, 38f);
                ex.transform.rotation = rot;
                AddLabel(ex.transform, "Infernal Summoning Circle", new Vector3(0, 2.2f, 0), Color.white, 0.03f);
                var circle = Spawn("Summoning Circle", quad, mCircle, root, W(0f, top + 0.02f, -0.2f), new Vector3(3.2f, 3.2f, 1f));
                circle.transform.rotation = rot * Quaternion.Euler(90f, 0f, 0f);
                circle.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var wall = Spawn("Hellfire Wall", fireRing, mFireWall, root, W(0f, top, -0.2f), Vector3.one);
                wall.transform.rotation = rot * Quaternion.Euler(0f, -90f, 0f); // texture seam faces away from the camera
                wall.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                AddEmbers(root, W(0f, top + 0.1f, -0.2f) - root.position, mEmber);
            }

            // 2) Heat haze over a lava pool, in front of a lava spire.
            {
                var ex = MakeExhibit(exhibitsRoot, "Heat Haze", W(-2.7f, top + 1.1f, 0.3f), order++,
                    "Opaque-texture distortion • noise-gradient offsets • edge-faded billboard",
                    "A camera-facing quad re-reads the opaque texture with an offset taken from the gradient of rising, scrolling noise, so the lava spire behind it wobbles like air over intense heat. The offset falls to zero at every edge, which makes the quad itself invisible. A faint warm tint sits low over the pool. Heat over lava, desert roads and engine exhaust.",
                    5f, 6f);
                ex.transform.rotation = rot;
                AddLabel(ex.transform, "Heat Haze", new Vector3(0, 2.2f, 0), Color.white, 0.03f);
                Spawn("Lava Pool", sphere, mLava, root, W(-2.7f, top - 0.02f, 0.3f), new Vector3(1.5f, 0.18f, 1.5f));
                var spire = Spawn("Lava Spire", sphere, mLava, root, W(-2.75f, top + 1.3f, 1.55f), new Vector3(1.25f, 3.2f, 1.0f));
                spire.transform.rotation = rot * Quaternion.Euler(0f, 0f, 6f);
                var haze = Spawn("Heat Haze Quad", quad, mHaze, ex.transform, new Vector3(0f, -0.1f, 0f), new Vector3(1.7f, 2.2f, 1f));
                haze.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                haze.AddComponent<ShowcaseBillboard>();
            }

            // 3) Corruption creeping over a marble column and orb.
            {
                var ex = MakeExhibit(exhibitsRoot, "Corruption", W(2.7f, top + 1.4f, 0.3f), order++,
                    "Height + noise spread field • pulsing Voronoi veins • vertex bulge • burning front",
                    "A field built from height and 3D noise rises and recedes over time. Behind its front the marble turns into dark, wet, swollen flesh (the vertex shader bulges it, with a heartbeat) laced with glowing Voronoi veins whose pulses ripple away from the edge; the front itself burns. Ahead of it is clean veined marble. Blight and infection in dark-fantasy games.",
                    5.4f, 8f);
                ex.transform.rotation = rot;
                AddLabel(ex.transform, "Corruption", new Vector3(0, 1.95f, 0), Color.white, 0.03f);
                Spawn("Corrupted Column", column, mCorrupt, root, W(2.7f, top, 0.3f), Vector3.one);
                var orb = Spawn("Corrupted Orb", sphere, mCorrupt, root, W(2.7f, top + 2.55f, 0.3f), Vector3.one * 0.65f);
                AddSpinner(orb, new Vector3(0, 15f, 0), 0.06f);
            }
        }

        static void BuildHeaven(Transform exhibitsRoot, ref int order, Mesh cylinder, Mesh sphere, Mesh ringXY)
        {
            Vector3 C = HeavenCentre;
            float top = C.y + 0.25f;
            Vector3 outward = new Vector3(C.x, 0, C.z).normalized;
            Quaternion rot = Quaternion.LookRotation(-outward);
            Vector3 W(float x, float y, float z) => C + rot * new Vector3(x, y, z);

            Mesh column = SaveAsset(Column(2.6f, 0.22f), MeshDir + "/MarbleColumn.asset");
            Mesh shaft = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(1.0f, 0.3f, t), 8f, 16, 64), MeshDir + "/GodRayCone.asset");

            var mMarble = SaveAsset(NewMat("ShaderShowcase/DivineMarble"), MatDir + "/DivineMarble.mat");
            var mCloud = SaveAsset(NewMat("ShaderShowcase/StylizedCloud"), MatDir + "/StylizedCloud.mat");
            var mRays = SaveAsset(NewMat("ShaderShowcase/GodRays"), MatDir + "/GodRays.mat");
            var mHalo = SaveAsset(NewMat("ShaderShowcase/Halo"), MatDir + "/Halo.mat");

            var root = new GameObject("Heaven").transform;
            root.SetParent(exhibitsRoot, false);

            // Floating marble platform on a cloud bank.
            Spawn("Heaven Platform", cylinder, mMarble, root, C, new Vector3(6.2f, 0.5f, 6.2f));
            var rnd = new System.Random(12);
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.3f;
                float rad = 2.4f + (float)rnd.NextDouble() * 1.4f;
                float s = 1.4f + (float)rnd.NextDouble() * 1.6f;
                var cl = Spawn("Cloud Puff", sphere, mCloud, root, C + new Vector3(Mathf.Cos(a) * rad, -0.55f - (float)rnd.NextDouble() * 0.7f, Mathf.Sin(a) * rad), new Vector3(s * 1.3f, s * 0.75f, s));
                cl.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
            }
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f + 0.4f;
                Spawn("Cloud Underside", sphere, mCloud, root, C + new Vector3(Mathf.Cos(a) * 1.3f, -1.5f - (float)rnd.NextDouble() * 0.5f, Mathf.Sin(a) * 1.3f), new Vector3(2.6f, 1.4f, 2.4f));
            }

            // Colonnade around the back half.
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Lerp(-70f, 70f, k / 4f) * Mathf.Deg2Rad;
                Spawn("Marble Column", column, mMarble, root, W(Mathf.Sin(a) * 2.3f, 0.25f, Mathf.Cos(a) * 2.3f), Vector3.one);
            }
            // Plinth + orb under a halo.
            Spawn("Marble Plinth", cylinder, mMarble, root, W(0f, 0.25f + 0.45f, 0.3f), new Vector3(0.9f, 0.9f, 0.9f));
            var orb = Spawn("Marble Orb", sphere, mMarble, root, W(0f, 0.25f + 1.3f, 0.3f), Vector3.one * 0.75f);
            AddSpinner(orb, new Vector3(0, 12f, 0), 0.05f);
            var halo = Spawn("Halo", ringXY, mHalo, root, W(0f, 0.25f + 2.15f, 0.3f), Vector3.one * 0.42f);
            halo.transform.rotation = rot * Quaternion.Euler(62f, 0f, 0f); // tipped toward the viewer
            halo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            AddSpinner(halo, new Vector3(0, 0, 25f), 0.08f);
            AddPointLight(root, W(0f, 2.6f, -0.6f), new Color(1f, 0.85f, 0.55f), 6f, 3f);

            // God rays pouring down from above.
            var rayRnd = new System.Random(3);
            Vector3[] rayBases = { new Vector3(0f, 0f, 0.3f), new Vector3(-1.6f, 0f, -0.4f), new Vector3(1.5f, 0f, -0.2f), new Vector3(0.5f, 0f, 1.6f) };
            float[] rayScale = { 1.25f, 0.8f, 0.9f, 0.7f };
            for (int k = 0; k < rayBases.Length; k++)
            {
                var ray = Spawn("God Ray", shaft, mRays, root, W(rayBases[k].x, 0.2f, rayBases[k].z), new Vector3(rayScale[k], 1f, rayScale[k]));
                ray.transform.rotation = rot * Quaternion.Euler((float)rayRnd.NextDouble() * 14f - 7f, 0f, (float)rayRnd.NextDouble() * 14f - 7f);
                ray.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Exhibits.
            {
                var ex = MakeExhibit(exhibitsRoot, "Heavenly Clouds", W(0f, -0.6f, -1.2f), order++,
                    "Noise-puffed spheres • soft two-tone wrap light • silver lining • cool underside",
                    "Plain spheres are puffed out along their normals by slow 3D noise, and the lumps catch light through a noise-bent normal. Wrapped lighting is softly stepped between a lavender shadow and warm white, the base turns cooler and darker, and a golden silver lining blooms on the rim, strongest when the sun is behind the cloud. Painterly skies and cloud kingdoms.",
                    9f, 4f);
                ex.transform.rotation = rot;
            }
            {
                var ex = MakeExhibit(exhibitsRoot, "God Rays", W(0f, 3.2f, 0.2f), order++,
                    "Fresnel-softened cones • depth soft intersection • drifting dust motes",
                    "Light shafts are simple additive cones. Brightness follows how squarely you look through the surface, so silhouettes melt away; it also fades along the beam and where the beam meets the platform, using the depth texture like a soft particle. Slow streaks and twinkling dust motes drift inside. Heavenly beams, cathedral light and forest shafts.",
                    10.5f, 2f);
                ex.transform.rotation = rot;
                AddLabel(ex.transform, "Heaven", new Vector3(0, 4.6f, 0), new Color(1f, 0.9f, 0.6f), 0.05f);
            }
            {
                var ex = MakeExhibit(exhibitsRoot, "Divine Marble & Halo", W(0f, 1.5f, 0.3f), order++,
                    "Veined marble • gold kintsugi cracks • travelling glow • flowing halo",
                    "White marble from warped sine veins with a touch of subsurface warmth. A separate, noise-warped Voronoi crack network is filled with polished gold that reflects the sky, glints, and carries slow pulses of divine light up the veins. Above it, an unlit HDR halo with light flowing around the ring and twinkles. Temples, relics and holy characters.",
                    5.2f, 10f);
                ex.transform.rotation = rot;
            }
        }

        // ------------------------------------------------------------------ ring 5 (outermost)

        const float Ring5Radius = 33f;
        static readonly float[] Ring5Angles = { 285f, 165f, 45f, 345f }; // cloak, car paint, watercolour, cloud (picked for sun direction)
        const float WaterfallAngle = 135f, WaterfallRadius = 37f;
        static readonly Vector3 DiveSpot = new Vector3(16f, -3.0f, 0f);  // angle 0, under the sea

        static Vector3 PolarXZ(float angleDeg, float r)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
        }

        static bool NearRing5(Vector3 pos, float size)
        {
            pos.y = 0f;
            foreach (float a in Ring5Angles)
            {
                if (Vector3.Distance(pos, PolarXZ(a, Ring5Radius)) < 3.4f + size) return true;
                if (Vector3.Distance(pos, PolarXZ(a, Ring5Radius + 6f)) < 3f + size) return true;
            }
            if (Vector3.Distance(pos, PolarXZ(WaterfallAngle, WaterfallRadius)) < 5.5f + size) return true;
            if (Vector3.Distance(pos, PolarXZ(WaterfallAngle, WaterfallRadius + 9f)) < 3f + size) return true;
            Vector3 dive = new Vector3(DiveSpot.x, 0f, DiveSpot.z);
            if (Vector3.Distance(pos, dive) < 4.5f + size) return true;
            if (Vector3.Distance(pos, dive + dive.normalized * 7f) < 3f + size) return true;
            return false;
        }

        static Material ToonMat(string name, Color baseColor, Color shadow)
        {
            var m = SaveAsset(NewMat("ShaderShowcase/Toon"), MatDir + "/" + name + ".mat");
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_ShadowColor", shadow);
            return m;
        }

        static Material WatercolorMat(string name, Color pigment, Color shadow)
        {
            var m = SaveAsset(NewMat("ShaderShowcase/Watercolor"), MatDir + "/" + name + ".mat");
            m.SetColor("_Pigment", pigment);
            m.SetColor("_ShadowPigment", shadow);
            return m;
        }

        static void BuildRing5(Transform exhibitsRoot, ref int order, Mesh cylinder, Mesh sphere, Mesh cube, Mesh quad, Mesh ringXZ, Mesh gem, Mesh knot, Material mIsland)
        {
            const float top = 1.2f;
            Mesh capsule = SaveAsset(MeshGen.Capsule(48, 32), MeshDir + "/Capsule.asset");

            int ord = order;
            var root = new GameObject("Outer Isles").transform;
            root.SetParent(exhibitsRoot, false);

            ShowcaseExhibit Island(int idx, string title, Color tint, float exHeight, string tech, string desc, float dist, float pitch)
            {
                Vector3 outward = PolarXZ(Ring5Angles[idx], 1f);
                Vector3 basePos = outward * Ring5Radius;
                Spawn($"Isle {idx + 1}", cylinder, mIsland, root, basePos + new Vector3(0, top - 3.1f, 0), new Vector3(4.2f, 6.2f, 4.2f));
                Spawn($"Isle Trim {idx + 1}", ringXZ, Emissive(tint * 1.3f, $"IsleTrim{idx + 1}"), root, basePos + new Vector3(0, top, 0), new Vector3(2.12f, 1f, 2.12f));
                var ex = MakeExhibit(exhibitsRoot, title, basePos + new Vector3(0, top + exHeight, 0), ord++, tech, desc, dist, pitch);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                return ex;
            }

            // ---------- Invisibility cloak ----------
            {
                const float exH = 1.0f;
                var ex = Island(0, "Invisibility Cloak", new Color(0.4f, 1.6f, 1.3f), exH,
                    "Opaque-texture refraction • hex-cell ripple • sweeping reveal front • glowing seams",
                    "Where the suit is cloaked it simply redraws what is behind it, read from the opaque texture and bent by the surface normal plus a crawling hexagon ripple, with the colour channels split a little at the silhouette. A glitchy scan front sweeps up and down the body: below it is dark armour with glowing hex seams, above it the soldier vanishes. Stealth suits and cloaking devices in shooters.",
                    4.6f, 8f);
                Vector3 floor = new Vector3(0, -exH, 0);
                var mCamo = SaveAsset(NewMat("ShaderShowcase/ActiveCamo"), MatDir + "/ActiveCamo.mat");
                mCamo.SetFloat("_BaseY", top + 0.12f);
                mCamo.SetFloat("_Height", 1.95f);
                var mPlinth = SaveAsset(LitMat(new Color(0.1f, 0.1f, 0.12f), 0.6f, 0.7f), MatDir + "/CloakPlinth.mat");
                Spawn("Cloak Plinth", cylinder, mPlinth, ex.transform, floor + new Vector3(0, 0.06f, 0), new Vector3(1.1f, 0.12f, 1.1f));

                var body = new GameObject("Cloaked Soldier").transform;
                body.SetParent(ex.transform, false);
                body.localPosition = floor + new Vector3(0, 0.12f, 0);
                AddSpinner(body.gameObject, new Vector3(0, 14f, 0), 0f);
                Spawn("Leg L", capsule, mCamo, body, new Vector3(-0.13f, 0.45f, 0), new Vector3(0.2f, 0.45f, 0.2f));
                Spawn("Leg R", capsule, mCamo, body, new Vector3(0.13f, 0.45f, 0), new Vector3(0.2f, 0.45f, 0.2f));
                Spawn("Torso", capsule, mCamo, body, new Vector3(0, 1.22f, 0), new Vector3(0.5f, 0.4f, 0.32f));
                Spawn("Head", sphere, mCamo, body, new Vector3(0, 1.78f, 0), new Vector3(0.28f, 0.32f, 0.3f));
                var armL = Spawn("Arm L", capsule, mCamo, body, new Vector3(-0.34f, 1.12f, 0), new Vector3(0.14f, 0.38f, 0.14f));
                armL.transform.localRotation = Quaternion.Euler(0, 0, -10f);
                var armR = Spawn("Arm R", capsule, mCamo, body, new Vector3(0.34f, 1.12f, 0), new Vector3(0.14f, 0.38f, 0.14f));
                armR.transform.localRotation = Quaternion.Euler(0, 0, 10f);

                // Colourful backdrop so the refraction has something to show.
                var backCols = new[]
                {
                    ToonMat("ToonCloakA", new Color(1f, 0.45f, 0.3f), new Color(0.45f, 0.12f, 0.2f)),
                    ToonMat("ToonCloakB", new Color(1f, 0.85f, 0.3f), new Color(0.5f, 0.3f, 0.15f)),
                    ToonMat("ToonCloakC", new Color(0.3f, 0.85f, 0.75f), new Color(0.1f, 0.25f, 0.4f)),
                };
                for (int k = 0; k < 7; k++)
                {
                    float a = Mathf.Lerp(-65f, 65f, k / 6f) * Mathf.Deg2Rad;
                    float h = 1.6f + 0.45f * Mathf.Sin(k * 1.7f);
                    var panel = Spawn("Backdrop Panel", cube, backCols[k % 3], ex.transform, floor + new Vector3(Mathf.Sin(a) * 1.45f, h * 0.5f, Mathf.Cos(a) * 1.45f), new Vector3(0.36f, h, 0.12f));
                    panel.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
                }
                AddLabel(ex.transform, "Invisibility Cloak", new Vector3(0, 1.75f, 0), Color.white, 0.03f);
                AddPointLight(root, ex.transform.position + ex.transform.forward * -2.2f + new Vector3(0, 1f, 0), new Color(0.5f, 1f, 0.9f), 5f, 1.5f);
            }

            // ---------- Car paint ----------
            {
                const float exH = 0.55f;
                var ex = Island(1, "Car Paint", new Color(1.2f, 0.4f, 1.6f), exH,
                    "Colour-shift base • metallic flakes • clear coat • fresnel reflections",
                    "Three layers like real automotive paint. The base coat shifts hue with viewing angle (purple face, teal flanks). Inside it, millions of tiny flakes are hashed in object space, each a little mirror with its own random tilt, so they glint as the car turns. On top a glossy clear coat adds a razor-sharp sun highlight and a fresnel reflection of the sky. Racing games and car configurators.",
                    4.4f, 14f);
                Vector3 floor = new Vector3(0, -exH, 0);
                var mPaint = SaveAsset(NewMat("ShaderShowcase/CarPaint"), MatDir + "/CarPaint.mat");
                var mPaintGold = SaveAsset(NewMat("ShaderShowcase/CarPaint"), MatDir + "/CarPaintSunset.mat");
                mPaintGold.SetColor("_FaceColor", new Color(0.75f, 0.12f, 0.05f));
                mPaintGold.SetColor("_FlopColor", new Color(0.85f, 0.55f, 0.05f));
                mPaintGold.SetColor("_FlakeColor", new Color(1f, 0.9f, 0.6f));
                var mTyre = SaveAsset(LitMat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.35f), MatDir + "/Tyre.mat");
                var mChrome = SaveAsset(LitMat(new Color(0.9f, 0.9f, 0.95f), 1f, 0.95f), MatDir + "/Chrome.mat");
                var mGlassDark = SaveAsset(LitMat(new Color(0.03f, 0.04f, 0.07f), 0.3f, 0.95f), MatDir + "/CarWindow.mat");
                var mTurntable = SaveAsset(LitMat(new Color(0.12f, 0.12f, 0.14f), 0.8f, 0.8f), MatDir + "/Turntable.mat");

                var table = Spawn("Turntable", cylinder, mTurntable, ex.transform, floor + new Vector3(0, 0.06f, 0), new Vector3(2.5f, 0.12f, 2.5f));
                var car = new GameObject("Toy Car").transform;
                car.SetParent(ex.transform, false);
                car.localPosition = floor + new Vector3(0, 0.12f, 0);
                AddSpinner(car.gameObject, new Vector3(0, 18f, 0), 0f);
                var bodyGo = Spawn("Car Body", capsule, mPaint, car, new Vector3(0, 0.36f, 0), new Vector3(0.42f, 0.88f, 0.78f));
                bodyGo.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                Spawn("Car Cabin", sphere, mPaint, car, new Vector3(-0.12f, 0.56f, 0), new Vector3(0.95f, 0.46f, 0.66f));
                Spawn("Car Windows", sphere, mGlassDark, car, new Vector3(-0.1f, 0.6f, 0), new Vector3(0.86f, 0.38f, 0.68f));
                Spawn("Car Roof", sphere, mPaint, car, new Vector3(-0.14f, 0.66f, 0), new Vector3(0.7f, 0.22f, 0.6f));
                foreach (var w in new[] { new Vector3(0.55f, 0.2f, 0.38f), new Vector3(-0.55f, 0.2f, 0.38f), new Vector3(0.55f, 0.2f, -0.38f), new Vector3(-0.55f, 0.2f, -0.38f) })
                {
                    var tyre = Spawn("Wheel", cylinder, mTyre, car, w, new Vector3(0.4f, 0.14f, 0.4f));
                    tyre.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                    var hub = Spawn("Hub", cylinder, mChrome, car, w + new Vector3(0, 0, Mathf.Sign(w.z) * 0.02f), new Vector3(0.22f, 0.14f, 0.22f));
                    hub.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                }
                Spawn("Headlight L", sphere, Emissive(new Color(2.5f, 2.3f, 1.8f), "Headlight"), car, new Vector3(0.84f, 0.38f, 0.2f), Vector3.one * 0.09f);
                Spawn("Headlight R", sphere, Emissive(new Color(2.5f, 2.3f, 1.8f), "Headlight"), car, new Vector3(0.84f, 0.38f, -0.2f), Vector3.one * 0.09f);

                // Paint swatch sphere on a stand behind.
                Spawn("Swatch Stand", cylinder, mChrome, ex.transform, floor + new Vector3(0.95f, 0.35f, 0.95f), new Vector3(0.06f, 0.7f, 0.06f));
                var swatch = Spawn("Paint Swatch", sphere, mPaintGold, ex.transform, floor + new Vector3(0.95f, 0.95f, 0.95f), Vector3.one * 0.55f);
                AddSpinner(swatch, new Vector3(0, 20f, 0), 0.04f);
                AddLabel(ex.transform, "Car Paint", new Vector3(0, 1.6f, 0), Color.white, 0.03f);
            }

            // ---------- Watercolour still life ----------
            {
                const float exH = 0.6f;
                var ex = Island(2, "Watercolour", new Color(1.3f, 0.8f, 0.9f), exH,
                    "Stepped washes • wobbly wash edges • pigment pooling • granulation • paper",
                    "Light is turned into a few flat washes of paint whose borders wobble with 3D noise. Pigment darkens where washes meet and at the silhouette, like paint drying at the edge of a puddle, shadows shift toward a cool second pigment, grain and screen-space paper texture break it up, and highlights are left as bare paper. No outlines. Storybook and painterly indie games.",
                    4.4f, 16f);
                Vector3 floor = new Vector3(0, -exH, 0);
                Mesh paperDisc = SaveAsset(MeshGen.PolarTerrain(1.95f, 20, 96, (x, z) => 0f), MeshDir + "/WatercolorPaper.asset");
                Mesh vase = SaveAsset(MeshGen.Lathe(t =>
                {
                    float r = 0.1f + 0.17f * Mathf.Sin(Mathf.PI * Mathf.Min(t * 1.35f, 1f)) + (t > 0.8f ? (t - 0.8f) * 0.45f : 0f);
                    if (t < 0.03f) r *= t / 0.03f;
                    if (t > 0.98f) r *= (1f - t) / 0.02f;
                    return r;
                }, 0.85f, 64, 48), MeshDir + "/Vase.asset");
                Mesh pear = SaveAsset(MeshGen.Lathe(t => 0.16f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.62f)) + 0.03f * Mathf.Sin(Mathf.PI * t), 0.42f, 40, 40), MeshDir + "/Pear.asset");

                var mPaper = WatercolorMat("WatercolorPaper", new Color(0.97f, 0.92f, 0.84f), new Color(0.8f, 0.78f, 0.9f));
                mPaper.SetFloat("_EdgeWobble", 0.04f);
                mPaper.SetFloat("_Pooling", 0.25f);
                mPaper.SetFloat("_Granulation", 0.25f);
                var mVase = WatercolorMat("WatercolorVase", new Color(0.2f, 0.45f, 0.85f), new Color(0.25f, 0.15f, 0.5f));
                var mApple = WatercolorMat("WatercolorApple", new Color(0.9f, 0.2f, 0.18f), new Color(0.45f, 0.12f, 0.4f));
                var mGreen = WatercolorMat("WatercolorGreen", new Color(0.45f, 0.75f, 0.25f), new Color(0.15f, 0.35f, 0.45f));
                var mPear = WatercolorMat("WatercolorPear", new Color(0.95f, 0.75f, 0.2f), new Color(0.6f, 0.35f, 0.35f));
                var mCloth = WatercolorMat("WatercolorCloth", new Color(0.85f, 0.55f, 0.75f), new Color(0.35f, 0.3f, 0.65f));
                var mStem = WatercolorMat("WatercolorStem", new Color(0.45f, 0.3f, 0.15f), new Color(0.2f, 0.12f, 0.2f));

                Spawn("Paper Disc", paperDisc, mPaper, ex.transform, floor + new Vector3(0, 0.01f, 0), Vector3.one);
                var board = Spawn("Paper Backdrop", cube, mPaper, ex.transform, floor + new Vector3(0, 0.9f, 1.25f), new Vector3(2.6f, 1.8f, 0.08f));
                board.transform.localRotation = Quaternion.Euler(-8f, 0, 0);
                var cloth = Spawn("Cloth", sphere, mCloth, ex.transform, floor + new Vector3(0.1f, 0.0f, 0.15f), new Vector3(2.0f, 0.16f, 1.3f));
                cloth.transform.localRotation = Quaternion.Euler(0, 20f, 0);
                Spawn("Vase", vase, mVase, ex.transform, floor + new Vector3(-0.45f, 0.04f, 0.45f), Vector3.one);
                Spawn("Apple", sphere, mApple, ex.transform, floor + new Vector3(0.2f, 0.17f, -0.1f), Vector3.one * 0.3f);
                Spawn("Apple Stem", cylinder, mStem, ex.transform, floor + new Vector3(0.2f, 0.34f, -0.1f), new Vector3(0.025f, 0.08f, 0.025f));
                Spawn("Green Apple", sphere, mGreen, ex.transform, floor + new Vector3(0.55f, 0.16f, 0.25f), Vector3.one * 0.28f);
                Spawn("Pear", pear, mPear, ex.transform, floor + new Vector3(-0.05f, 0.04f, -0.45f), Vector3.one);
                var leaf = Spawn("Leaf", sphere, mGreen, ex.transform, floor + new Vector3(0.28f, 0.33f, -0.1f), new Vector3(0.12f, 0.02f, 0.06f));
                leaf.transform.localRotation = Quaternion.Euler(0, 30f, 25f);
                AddLabel(ex.transform, "Watercolour", new Vector3(0, 2.0f, 0), Color.white, 0.03f);
            }

            // ---------- Volumetric cloud ----------
            {
                const float exH = 3.6f;
                var ex = Island(3, "Volumetric Cloud", new Color(1.2f, 1.2f, 1.5f), exH,
                    "Ray marching • Beer's law • light march self-shadowing • phase function silver lining",
                    "A real 3D cloud inside an invisible box. Each pixel marches its view ray through a density field (a flattened blob eaten away by drifting 3D noise) and, at every step, takes a short march toward the sun to see how much cloud is in the way. Light is absorbed with Beer's law, a powder term darkens the sunlit edge of thick parts, and a Henyey-Greenstein phase function makes the rim blaze when the sun is behind it. Skies in open-world and flight games.",
                    10f, -8f);
                var mCloud = SaveAsset(NewMat("ShaderShowcase/VolumetricCloud"), MatDir + "/VolumetricCloud.mat");
                var box = Spawn("Cloud Volume", cube, mCloud, ex.transform, Vector3.zero, new Vector3(6.5f, 3.2f, 6.5f));
                box.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Vector3 floor = new Vector3(0, -exH, 0);
                var mVane = SaveAsset(LitMat(new Color(0.8f, 0.8f, 0.85f), 0.9f, 0.7f), MatDir + "/WeatherVane.mat");
                Spawn("Mast", cylinder, mVane, ex.transform, floor + new Vector3(0.4f, 0.8f, 0.3f), new Vector3(0.06f, 1.6f, 0.06f));
                var cups = Spawn("Anemometer", ringXZ, mVane, ex.transform, floor + new Vector3(0.4f, 1.62f, 0.3f), Vector3.one * 0.25f);
                AddSpinner(cups, new Vector3(0, 220f, 0), 0f);
                Spawn("Station", cube, ToonMat("ToonStation", new Color(0.95f, 0.95f, 1f), new Color(0.3f, 0.32f, 0.5f)), ex.transform, floor + new Vector3(-0.5f, 0.3f, 0.1f), new Vector3(0.8f, 0.6f, 0.7f));
                AddLabel(ex.transform, "Volumetric Cloud", new Vector3(0, -exH + 2.4f, 0), Color.white, 0.03f);
            }

            // ---------- Waterfall ----------
            {
                Vector3 outward = PolarXZ(WaterfallAngle, 1f);
                Vector3 C = outward * WaterfallRadius;
                Quaternion rot = Quaternion.LookRotation(outward); // local +z points out, toward the viewer
                const float cliffTop = 6f, cliffR = 3f;
                var mCliff = SaveAsset(LitMat(new Color(0.24f, 0.2f, 0.2f), 0f, 0.2f), MatDir + "/Cliff.mat");
                var mMoss = ToonMat("ToonMoss", new Color(0.35f, 0.7f, 0.3f), new Color(0.1f, 0.25f, 0.25f));
                var wfRoot = new GameObject("Waterfall Cliff").transform;
                wfRoot.SetParent(root, false);
                Mesh pillar = SaveAsset(MeshGen.RockPillar(cliffR, cliffTop + 3f, 40, 72, 0.35f), MeshDir + "/CliffPillar.asset");
                Spawn("Cliff", pillar, mCliff, wfRoot, C + new Vector3(0, -3f, 0), Vector3.one);
                Spawn("Cliff Moss", sphere, mMoss, wfRoot, C + new Vector3(0, cliffTop - 0.05f, 0), new Vector3(cliffR * 2.1f, 0.5f, cliffR * 2.1f));
                var rnd = new System.Random(21);
                for (int k = 0; k < 9; k++)
                {
                    float a = (k / 9f) * Mathf.PI * 2f + 0.3f;
                    if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 0f)) < 35f) continue; // keep the fall's face clear
                    Vector3 d = rot * new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    float s = 0.7f + (float)rnd.NextDouble() * 0.8f;
                    var b = Spawn("Cliff Boulder", sphere, mCliff, wfRoot, C + d * (cliffR + 0.1f) + new Vector3(0, -0.1f + (float)rnd.NextDouble() * 0.4f, 0), new Vector3(s * 1.4f, s * 0.8f, s));
                    b.transform.rotation = Quaternion.Euler((float)rnd.NextDouble() * 30f, (float)rnd.NextDouble() * 360f, 0);
                }

                Mesh sheet = SaveAsset(MeshGen.WaterfallSheet(1.5f, cliffTop + 0.1f, 0.9f, 24, 64), MeshDir + "/WaterfallSheet.asset");
                Mesh pool = SaveAsset(MeshGen.PolarTerrain(2.4f, 16, 96, (x, z) => 0f), MeshDir + "/WaterfallFoam.asset");
                var mSheet = SaveAsset(NewMat("ShaderShowcase/Waterfall"), MatDir + "/Waterfall.mat");
                var mFoam = SaveAsset(NewMat("ShaderShowcase/Waterfall"), MatDir + "/WaterfallFoam.mat");
                mFoam.SetFloat("_Mode", 1f);
                mFoam.SetFloat("_Radius", 2.4f);
                var mSpray = SaveAsset(NewMat("ShaderShowcase/RainStreak"), MatDir + "/WaterfallSpray.mat");
                mSpray.SetColor("_Color", new Color(0.9f, 0.95f, 1f, 0.5f));

                Vector3 lip = C + outward * (cliffR - 0.15f) + new Vector3(0, cliffTop, 0);
                var sheetGo = Spawn("Waterfall Sheet", sheet, mSheet, wfRoot, lip, Vector3.one);
                sheetGo.transform.rotation = rot;
                sheetGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                Vector3 impact = C + outward * (cliffR + 0.75f);
                Spawn("Waterfall Foam", pool, mFoam, wfRoot, impact + new Vector3(0, 0.12f, 0), Vector3.one)
                    .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                AddSpray(wfRoot, impact + new Vector3(0, 0.15f, 0), mSpray);

                var ex = MakeExhibit(exhibitsRoot, "Waterfall", C + outward * (cliffR + 0.6f) + new Vector3(0, 3f, 0), ord++,
                    "Scrolling streak noise • accelerating flow • lip & impact foam • radial foam rings",
                    "The falling sheet scrolls two layers of stretched noise downward at different speeds; the flow speeds up toward the bottom, so streaks lengthen and turn whiter. Foam boils at the lip and where it lands, the sides fray into ragged transparent edges, and the vertex shader ripples the sheet. At the base, rings of foam are pushed outward and break apart, with spray particles. Stylised adventure and platformer waterfalls.",
                    10.5f, 6f);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                AddLabel(ex.transform, "Waterfall", new Vector3(0, 4.2f, 0), Color.white, 0.04f);
            }

            // ---------- Underwater dive ----------
            {
                var mCoralPink = ToonMat("ToonCoralPink", new Color(1f, 0.45f, 0.6f), new Color(0.4f, 0.1f, 0.35f));
                var mCoralOrange = ToonMat("ToonCoralOrange", new Color(1f, 0.6f, 0.25f), new Color(0.45f, 0.2f, 0.2f));
                var mCoralPurple = ToonMat("ToonCoralPurple", new Color(0.6f, 0.4f, 1f), new Color(0.2f, 0.12f, 0.4f));
                var mKelp = ToonMat("ToonKelp", new Color(0.35f, 0.65f, 0.25f), new Color(0.08f, 0.22f, 0.2f));
                var mBuoy = ToonMat("ToonBuoy", new Color(1f, 0.3f, 0.2f), new Color(0.45f, 0.1f, 0.15f));
                Mesh kelp = SaveAsset(MeshGen.Lathe(t => 0.09f * (1f - t * 0.6f) + 0.035f * Mathf.Sin(t * 30f), 1f, 32, 8), MeshDir + "/Kelp.asset");
                Mesh branch = SaveAsset(MeshGen.Lathe(t => 0.09f * (1f - t * 0.5f) * (t > 0.95f ? (1f - t) / 0.05f : 1f), 1f, 16, 16), MeshDir + "/CoralBranch.asset");

                var dive = new GameObject("Dive Spot").transform;
                dive.SetParent(root, false);
                const float seabed = -4.5f;
                Vector3 outward = new Vector3(DiveSpot.x, 0, DiveSpot.z).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, outward);
                var rnd = new System.Random(5);
                float R() => (float)rnd.NextDouble();

                // Coral clusters.
                for (int k = 0; k < 9; k++)
                {
                    Vector3 p = DiveSpot + side * Mathf.Lerp(-3.2f, 3.2f, k / 8f + (R() - 0.5f) * 0.1f) - outward * (0.5f + R() * 1.6f);
                    p.y = seabed;
                    var mat = (k % 3) switch { 0 => mCoralPink, 1 => mCoralOrange, _ => mCoralPurple };
                    if (k % 2 == 0)
                    {
                        for (int b = 0; b < 5; b++)
                        {
                            var br = Spawn("Coral Branch", branch, mat, dive, p, new Vector3(1f, 0.7f + R() * 0.9f, 1f));
                            br.transform.rotation = Quaternion.Euler(-25f + R() * 50f, R() * 360f, -25f + R() * 50f);
                        }
                    }
                    else
                    {
                        float s = 0.6f + R() * 0.6f;
                        Spawn("Brain Coral", sphere, mat, dive, p + new Vector3(0, s * 0.25f, 0), new Vector3(s, s * 0.7f, s));
                        Spawn("Coral Gem", gem, mat, dive, p + side * 0.4f + new Vector3(0, 0.1f, 0), Vector3.one * 0.25f);
                    }
                }
                // Kelp forest swaying.
                for (int k = 0; k < 14; k++)
                {
                    Vector3 p = DiveSpot + side * (R() * 8f - 4f) - outward * (1.2f + R() * 3f);
                    p.y = seabed;
                    var kg = Spawn("Kelp", kelp, mKelp, dive, p, new Vector3(1f, 2.2f + R() * 1.6f, 1f));
                    kg.transform.rotation = Quaternion.Euler(R() * 8f - 4f, R() * 360f, R() * 8f - 4f);
                    var sp = kg.AddComponent<ShowcaseSpinner>();
                    sp.swingAngle = 9f; sp.swingSpeed = 0.6f + R() * 0.4f; sp.bobHeight = 0f;
                }
                // Seabed rocks.
                for (int k = 0; k < 6; k++)
                {
                    Vector3 p = DiveSpot + side * (R() * 7f - 3.5f) - outward * (R() * 2.5f) + new Vector3(0, 0, 0);
                    p.y = seabed + 0.1f;
                    float s = 0.5f + R() * 0.9f;
                    Spawn("Seabed Rock", sphere, mIsland, dive, p, new Vector3(s * 1.3f, s * 0.6f, s));
                }
                // A buoy marks the spot from above.
                var buoy = Spawn("Dive Buoy", sphere, mBuoy, dive, new Vector3(DiveSpot.x, 0.05f, DiveSpot.z) + outward * 0.5f, new Vector3(0.6f, 0.5f, 0.6f));
                AddSpinner(buoy, Vector3.zero, 0.08f);
                Spawn("Buoy Mast", cylinder, mBuoy, dive, new Vector3(DiveSpot.x, 0.55f, DiveSpot.z) + outward * 0.5f, new Vector3(0.05f, 0.6f, 0.05f));

                var ex = MakeExhibit(exhibitsRoot, "Underwater", DiveSpot, ord++,
                    "Full-screen effect • depth reconstruction • absorption fog • caustics • light shafts • Snell's window",
                    "A quad stuck to the camera covers the screen whenever the camera is below the sea. It rebuilds each pixel's world position from the depth buffer, wobbles the image, absorbs red light first so distance fades to blue-green, projects animated caustics onto anything facing up, and gathers light shafts by marching along the view ray. Looking up, the surface is a bright, rippling Snell's window ringed by mirror-like total internal reflection. Diving sections in adventure games.",
                    6.5f, 3f);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
            }
            order = ord;
        }

        // ------------------------------------------------------------------ ring 6: haunted isle + neon, retro, flag

        const float HauntedAngle = 255f, HauntedRadius = 37f;
        const float Ring6Radius = 35f;
        static readonly float[] Ring6Angles = { 15f, 75f, 195f }; // neon sign, PSX retro, waving flag

        static bool NearRing6(Vector3 pos, float size)
        {
            pos.y = 0f;
            if (Vector3.Distance(pos, PolarXZ(HauntedAngle, HauntedRadius)) < 6f + size) return true;
            if (Vector3.Distance(pos, PolarXZ(HauntedAngle, HauntedRadius + 8f)) < 3f + size) return true;
            foreach (float a in Ring6Angles)
            {
                if (Vector3.Distance(pos, PolarXZ(a, Ring6Radius)) < 3.4f + size) return true;
                if (Vector3.Distance(pos, PolarXZ(a, Ring6Radius + 6f)) < 3f + size) return true;
            }
            return false;
        }

        static void AddFlicker(GameObject lightOwner, float speed, float amount)
        {
            var light = lightOwner.GetComponentInChildren<Light>();
            if (light == null) return;
            var f = light.gameObject.AddComponent<ShowcaseLightFlicker>();
            f.mode = ShowcaseLightFlicker.Mode.Fire;
            f.speed = speed;
            f.amount = amount;
        }

        static void BuildRing6(Transform exhibitsRoot, ref int order, Mesh cylinder, Mesh sphere, Mesh cube, Mesh ringXZ, Mesh knot, Material mIsland)
        {
            int ord = order;
            var root = new GameObject("Haunted & Far Isles").transform;
            root.SetParent(exhibitsRoot, false);

            // ================= Haunted isle =================
            {
                const float top = 1.0f;
                Vector3 outward = PolarXZ(HauntedAngle, 1f);
                Vector3 C = outward * HauntedRadius;
                Quaternion rot = Quaternion.LookRotation(-outward);
                Vector3 W(float x, float y, float z) => C + rot * new Vector3(x, y, z);

                var mGround = SaveAsset(LitMat(new Color(0.07f, 0.09f, 0.07f), 0f, 0.2f), MatDir + "/HauntedGround.mat");
                var mGrave = SaveAsset(LitMat(new Color(0.34f, 0.35f, 0.38f), 0f, 0.15f), MatDir + "/Gravestone.mat");
                var mBark = SaveAsset(LitMat(new Color(0.09f, 0.07f, 0.07f), 0f, 0.15f), MatDir + "/DeadBark.mat");
                var mStem = ToonMat("ToonPumpkinStem", new Color(0.35f, 0.45f, 0.15f), new Color(0.1f, 0.15f, 0.08f));
                var mGhost = SaveAsset(NewMat("ShaderShowcase/Ghost"), MatDir + "/Ghost.mat");
                var mGhostSmall = SaveAsset(NewMat("ShaderShowcase/Ghost"), MatDir + "/GhostViolet.mat");
                mGhostSmall.SetColor("_GlowColor", new Color(1.1f, 0.6f, 1.8f));
                mGhostSmall.SetColor("_BodyColor", new Color(0.9f, 0.75f, 1f));

                var hauntRoot = new GameObject("Haunted Isle").transform;
                hauntRoot.SetParent(root, false);
                Spawn("Haunted Island", cylinder, mGround, hauntRoot, new Vector3(C.x, top - 3.1f, C.z), new Vector3(9f, 6.2f, 9f));
                Spawn("Haunted Trim", ringXZ, Emissive(new Color(0.3f, 1.4f, 0.8f), "HauntedTrim"), hauntRoot, new Vector3(C.x, top, C.z), new Vector3(4.52f, 1f, 4.52f));

                // Gravestones and crosses around the back half.
                var rnd = new System.Random(13);
                float R() => (float)rnd.NextDouble();
                for (int k = 0; k < 8; k++)
                {
                    float a = Mathf.Lerp(-80f, 80f, k / 7f) * Mathf.Deg2Rad;
                    float rad = 2.3f + (k % 2) * 1.0f + R() * 0.3f;
                    Vector3 p = W(Mathf.Sin(a) * rad, top, Mathf.Cos(a) * rad);
                    var g = new GameObject("Grave").transform;
                    g.SetParent(hauntRoot, false);
                    g.position = p;
                    g.rotation = rot * Quaternion.Euler(R() * 14f - 7f, a * Mathf.Rad2Deg + R() * 20f - 10f, R() * 14f - 7f);
                    if (k % 3 == 2)
                    {
                        Spawn("Cross Post", cube, mGrave, g, new Vector3(0, 0.45f, 0), new Vector3(0.1f, 0.9f, 0.1f));
                        Spawn("Cross Arm", cube, mGrave, g, new Vector3(0, 0.62f, 0), new Vector3(0.45f, 0.1f, 0.1f));
                    }
                    else
                    {
                        float hgt = 0.5f + R() * 0.25f;
                        Spawn("Headstone", cube, mGrave, g, new Vector3(0, hgt * 0.5f, 0), new Vector3(0.5f, hgt, 0.12f));
                        var cap = Spawn("Headstone Top", cylinder, mGrave, g, new Vector3(0, hgt, 0), new Vector3(0.5f, 0.12f, 0.5f));
                        cap.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                        Spawn("Grave Mound", sphere, mGround, g, new Vector3(0, 0, -0.45f), new Vector3(0.55f, 0.18f, 0.9f));
                    }
                }
                // Dead tree.
                Mesh trunk = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(0.2f, 0.03f, Mathf.Pow(t, 0.8f)) * (t > 0.98f ? (1f - t) / 0.02f : 1f), 2.8f, 24, 16), MeshDir + "/DeadTrunk.asset");
                Mesh twig = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(0.06f, 0.01f, t), 1f, 8, 8), MeshDir + "/DeadTwig.asset");
                Vector3 treePos = W(2.4f, top, 1.6f);
                var tree = Spawn("Dead Tree", trunk, mBark, hauntRoot, treePos, Vector3.one);
                tree.transform.rotation = Quaternion.Euler(0, 0, -6f);
                for (int k = 0; k < 6; k++)
                {
                    var br = Spawn("Branch", twig, mBark, hauntRoot, treePos + new Vector3(0, 1.1f + k * 0.28f, 0), new Vector3(1f, 0.6f + R() * 0.6f, 1f));
                    br.transform.rotation = Quaternion.Euler(0, k * 137f, 0) * Quaternion.Euler(0, 0, 45f + R() * 25f);
                }
                // Fence posts along the rim.
                for (int k = 0; k < 15; k++)
                {
                    float a = Mathf.Lerp(-110f, 110f, k / 14f) * Mathf.Deg2Rad;
                    var post = Spawn("Fence Post", cube, mBark, hauntRoot, W(Mathf.Sin(a) * 4.15f, top + 0.35f, Mathf.Cos(a) * 4.15f), new Vector3(0.07f, 0.7f + R() * 0.15f, 0.07f));
                    post.transform.rotation = rot * Quaternion.Euler(R() * 10f - 5f, a * Mathf.Rad2Deg, R() * 10f - 5f);
                }

                // Ghosts.
                Mesh ghostMesh = SaveAsset(MeshGen.Lathe(t =>
                {
                    if (t > 0.62f) return 0.36f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.62f) / 0.38f, 2f)));
                    return 0.36f + 0.07f * Mathf.Pow(1f - t / 0.62f, 2f);
                }, 1.4f, 64, 48), MeshDir + "/Ghost.asset");
                var ghost = Spawn("Ghost", ghostMesh, mGhost, hauntRoot, W(0f, top + 0.55f, 0.3f), Vector3.one);
                ghost.transform.rotation = rot;
                ghost.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var gs = ghost.AddComponent<ShowcaseSpinner>(); gs.swingAngle = 12f; gs.swingSpeed = 0.5f; gs.bobHeight = 0.15f; gs.bobSpeed = 1.1f;
                var orbit = new GameObject("Ghost Orbit").transform;
                orbit.SetParent(hauntRoot, false);
                orbit.position = W(0f, top + 0.9f, 0.3f);
                AddSpinner(orbit.gameObject, new Vector3(0, 40f, 0), 0.2f);
                var small = Spawn("Little Ghost", ghostMesh, mGhostSmall, orbit, new Vector3(1.35f, 0f, 0f), Vector3.one * 0.5f);
                small.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                small.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                AddPointLight(hauntRoot, W(0f, top + 1.4f, -0.4f), new Color(0.4f, 1f, 0.8f), 5f, 1.6f);

                // Jack-o'-lanterns.
                Mesh pumpkin = SaveAsset(MeshGen.Pumpkin(0.5f, 0.38f, 10, 40, 96), MeshDir + "/Pumpkin.asset");
                Mesh stem = SaveAsset(MeshGen.Lathe(t => Mathf.Lerp(0.07f, 0.045f, t) * (t > 0.95f ? 0.6f : 1f), 0.18f, 6, 12), MeshDir + "/PumpkinStem.asset");
                var lanterns = new (Vector3 pos, float scale, float yaw, float expr)[]
                {
                    (new Vector3(-1.15f, 0f, -1.75f), 1.0f, 8f, 0f),
                    (new Vector3(-0.3f, 0f, -2.35f), 0.62f, -18f, 1f),
                    (new Vector3(1.25f, 0f, -1.7f), 0.8f, -12f, 1f),
                };
                for (int k = 0; k < lanterns.Length; k++)
                {
                    var L = lanterns[k];
                    var m = SaveAsset(NewMat("ShaderShowcase/JackOLantern"), MatDir + $"/JackOLantern{k + 1}.mat");
                    m.SetFloat("_Seed", k * 3.7f);
                    m.SetFloat("_Expression", L.expr);
                    var pk = Spawn("Jack-o'-Lantern", pumpkin, m, hauntRoot, W(L.pos.x, top + 0.38f * L.scale, L.pos.z), Vector3.one * L.scale);
                    pk.transform.rotation = rot * Quaternion.Euler(0, L.yaw, 0);
                    var st = Spawn("Stem", stem, mStem, pk.transform, new Vector3(0, 0.34f, 0), Vector3.one);
                    st.transform.localRotation = Quaternion.Euler(10f, 0, 8f);
                    AddPointLight(hauntRoot, W(L.pos.x, top + 0.45f * L.scale, L.pos.z - 0.55f * L.scale), new Color(1f, 0.55f, 0.15f), 2.6f * L.scale + 0.6f, 1.6f);
                    AddFlicker(hauntRoot.GetChild(hauntRoot.childCount - 1).gameObject, 7f + k, 0.45f);
                }

                // Spectral fog layers.
                Mesh fogDisc = SaveAsset(MeshGen.PolarTerrain(4.3f, 12, 72, (x, z) => 0f), MeshDir + "/FogDisc.asset");
                for (int k = 0; k < 3; k++)
                {
                    var mf = SaveAsset(NewMat("ShaderShowcase/SpectralFog"), MatDir + $"/SpectralFog{k + 1}.mat");
                    mf.SetFloat("_Layer", k);
                    mf.SetFloat("_Density", 0.6f - k * 0.12f);
                    mf.SetFloat("_Radius", 4.3f);
                    var fg = Spawn("Spectral Fog Layer", fogDisc, mf, hauntRoot, new Vector3(C.x, top + 0.06f + k * 0.22f, C.z), Vector3.one);
                    fg.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }

                {
                    var ex = MakeExhibit(exhibitsRoot, "Ghosts", W(0f, top + 1.35f, 0.3f), ord++,
                        "Fresnel glow • rising noise wisps • dissolving tail • vertex swirl • blink-out",
                        "The ghost is a simple lathed sheet. The vertex shader scallops its hem and swirls the lower half like a trailing tail. It is see-through except for a fresnel glow on the silhouette and wisps of 3D noise drifting up inside, the bottom dissolves into noise, the eyes and mouth are carved out in object space, and it breathes and now and then blinks out. Spirits and haunted enemies.",
                        5.4f, 6f);
                    ex.transform.rotation = rot;
                    AddLabel(ex.transform, "Haunted Isle", new Vector3(0, 2.2f, 0), new Color(0.6f, 1f, 0.85f), 0.045f);
                }
                {
                    var ex = MakeExhibit(exhibitsRoot, "Jack-o'-Lanterns", W(-0.35f, top + 0.4f, -1.9f), ord++,
                        "SDF carved face • clipped shell • candle-lit back faces • glowing cut edges",
                        "The pumpkin is a thin, ribbed shell. Its face is a set of 2D signed-distance shapes in (angle, height) space, and front faces inside them are clipped away. With culling off, what you see through the holes is the inside of the far wall, which is shaded as candle-lit pulp that flickers and is brightest near the bottom, while the skin around each cut glows like thin backlit flesh. Seasonal events and spooky props.",
                        3.6f, 12f);
                    ex.transform.rotation = rot;
                }
                {
                    var ex = MakeExhibit(exhibitsRoot, "Spectral Fog", W(0f, top + 0.4f, 0f), ord++,
                        "Stacked fbm layers • depth-soft intersections • radial fade • ghost-light pulses",
                        "Three discs hug the ground, each scrolling two layers of fbm noise in different directions so banks of mist roll and curl. The depth texture fades the fog out where it touches the ground and gravestones, so there are no hard lines, the disc edges fade away, and slow rings of ghost-light pulse outward through the mist. Graveyards, swamps and moody low fog.",
                        9.5f, 26f);
                    ex.transform.rotation = rot;
                }
            }

            ShowcaseExhibit Isle(int idx, string title, Color tint, float exHeight, string tech, string desc, float dist, float pitch, out Vector3 basePos)
            {
                const float top = 1.2f;
                Vector3 outward = PolarXZ(Ring6Angles[idx], 1f);
                basePos = outward * Ring6Radius;
                Spawn($"Far Isle {idx + 1}", cylinder, mIsland, root, basePos + new Vector3(0, top - 3.1f, 0), new Vector3(4.2f, 6.2f, 4.2f));
                Spawn($"Far Isle Trim {idx + 1}", ringXZ, Emissive(tint * 1.3f, $"FarIsleTrim{idx + 1}"), root, basePos + new Vector3(0, top, 0), new Vector3(2.12f, 1f, 2.12f));
                var ex = MakeExhibit(exhibitsRoot, title, basePos + new Vector3(0, top + exHeight, 0), ord++, tech, desc, dist, pitch);
                ex.transform.rotation = Quaternion.LookRotation(-outward);
                return ex;
            }

            // ================= Neon sign =================
            {
                const float exH = 1.2f;
                var ex = Isle(0, "Neon Sign", new Color(1.6f, 0.4f, 1.2f), exH,
                    "Glowing gas core • glass fresnel • mains hum • per-letter flicker • broken letter",
                    "Each letter is a glass tube built along a path. The gas glows white-hot where you look straight through the tube and more saturated toward the edges, with a mains-hum shimmer. Every letter hashes its own position so they flicker independently, and the broken O stutters in bursts and drops to dead grey glass. Bloom does the halo. Cyberpunk streets, diners and arcades.",
                    4.2f, 6f, out var basePos);
                Vector3 floor = new Vector3(0, -exH, 0);
                var mWall = SaveAsset(LitMat(new Color(0.28f, 0.11f, 0.1f), 0f, 0.35f), MatDir + "/NeonWall.mat");
                var mWet = SaveAsset(LitMat(new Color(0.04f, 0.04f, 0.05f), 0.2f, 0.92f), MatDir + "/WetAsphalt.mat");
                Spawn("Wet Ground", cylinder, mWet, ex.transform, floor + new Vector3(0, 0.02f, 0), new Vector3(4.1f, 0.04f, 4.1f));
                Spawn("Brick Wall", cube, mWall, ex.transform, floor + new Vector3(0, 1.05f, 0.45f), new Vector3(2.4f, 2.1f, 0.2f));
                Spawn("Sign Backer", cube, SaveAsset(LitMat(new Color(0.02f, 0.02f, 0.03f), 0.5f, 0.6f), MatDir + "/SignBacker.mat"), ex.transform, new Vector3(0, 0.15f, 0.32f), new Vector3(2.0f, 1.05f, 0.05f));

                Material NeonMat(string name, Color c, float broken)
                {
                    var m = SaveAsset(NewMat("ShaderShowcase/NeonTube"), MatDir + "/" + name + ".mat");
                    m.SetColor("_Color", c);
                    m.SetFloat("_Broken", broken);
                    return m;
                }
                var mPink = NeonMat("NeonPink", new Color(2.4f, 0.15f, 1.1f), 0f);
                var mCyan = NeonMat("NeonCyan", new Color(0.1f, 1.5f, 2.6f), 0f);
                var mYellow = NeonMat("NeonYellowBroken", new Color(2.4f, 1.6f, 0.15f), 1f);
                var mOrange = NeonMat("NeonOrange", new Color(2.6f, 0.6f, 0.05f), 0f);

                const float s = 0.5f, adv = 0.44f, w = 0.3f;
                float x0 = -(3 * adv + w) * 0.5f;
                Vector3 P(float x, float y, float lx) => new Vector3(x0 + lx + x * s, (y - 0.5f) * s + 0.25f, 0.2f);
                List<Vector3> Line(float lx, params float[] xy) { var l = new List<Vector3>(); for (int i = 0; i < xy.Length; i += 2) l.Add(P(xy[i], xy[i + 1], lx)); return l; }
                List<Vector3> Ellipse(float lx) { var l = new List<Vector3>(); for (int i = 0; i <= 40; i++) { float a = i / 40f * Mathf.PI * 2f; l.Add(P(0.3f + Mathf.Sin(a) * 0.3f, 0.5f + Mathf.Cos(a) * 0.5f, lx)); } return l; }
                const float r = 0.022f;
                Mesh mN1 = SaveAsset(MeshGen.Tube(new List<List<Vector3>> { Line(0, 0, 0, 0, 1, 0.6f, 0, 0.6f, 1) }, r, 10), MeshDir + "/NeonN1.asset");
                Mesh mE = SaveAsset(MeshGen.Tube(new List<List<Vector3>> { Line(adv, 0.6f, 1, 0, 1, 0, 0, 0.6f, 0), Line(adv, 0, 0.5f, 0.45f, 0.5f) }, r, 10), MeshDir + "/NeonE.asset");
                Mesh mO = SaveAsset(MeshGen.Tube(new List<List<Vector3>> { Ellipse(adv * 2) }, r, 10), MeshDir + "/NeonO.asset");
                Mesh mN2 = SaveAsset(MeshGen.Tube(new List<List<Vector3>> { Line(adv * 3, 0, 0, 0, 1, 0.6f, 0, 0.6f, 1) }, r, 10), MeshDir + "/NeonN2.asset");
                float span = 3 * adv + w;
                Mesh mArrow = SaveAsset(MeshGen.Tube(new List<List<Vector3>> {
                    Line(0, -0.1f, -0.42f, span / s + 0.1f, -0.42f),
                    Line(0, span / s - 0.15f, -0.27f, span / s + 0.1f, -0.42f, span / s - 0.15f, -0.57f) }, r * 0.8f, 8), MeshDir + "/NeonArrow.asset");
                // Separate objects so each letter flickers on its own.
                foreach (var (mesh, mat, name) in new[] { (mN1, mPink, "Neon N"), (mE, mCyan, "Neon E"), (mO, mYellow, "Neon O"), (mN2, mPink, "Neon N2"), (mArrow, mOrange, "Neon Arrow") })
                {
                    var go = Spawn(name, mesh, mat, ex.transform, Vector3.zero, Vector3.one);
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                AddPointLight(root, ex.transform.TransformPoint(new Vector3(-0.5f, 0.2f, -0.5f)), new Color(1f, 0.3f, 0.8f), 4f, 2.2f);
                AddPointLight(root, ex.transform.TransformPoint(new Vector3(0.6f, 0.2f, -0.5f)), new Color(0.3f, 0.8f, 1f), 4f, 2.0f);
                AddLabel(ex.transform, "Neon Sign", new Vector3(0, 1.3f, 0), Color.white, 0.03f);
            }

            // ================= PSX retro =================
            {
                const float exH = 0.5f;
                var ex = Isle(1, "PS1 Retro", new Color(0.9f, 0.9f, 1.5f), exH,
                    "Vertex snapping • affine texture warp • Gouraud lighting • 15-bit dither",
                    "A love letter to 1995 hardware. Vertices snap to a coarse 160x120 grid, so models jitter and wobble as they move. Textures are interpolated in screen space without perspective correction, so the big floor tiles bend and swim. Lighting and fog are worked out per vertex, texels are point-sampled from tiny procedural textures, and the colour is crushed to 15-bit with an ordered dither. Retro horror and throwback games.",
                    4.4f, 14f, out var basePos);
                Vector3 floor = new Vector3(0, -exH, 0);
                Material PSX(string name, float pattern, Color a, Color b, float tiling)
                {
                    var m = SaveAsset(NewMat("ShaderShowcase/PSXRetro"), MatDir + "/" + name + ".mat");
                    m.SetFloat("_Pattern", pattern);
                    m.SetColor("_ColorA", a);
                    m.SetColor("_ColorB", b);
                    m.SetVector("_Tiling", new Vector4(tiling, tiling, 0, 0));
                    return m;
                }
                var mCrate = PSX("PSXCrate", 0, new Color(0.7f, 0.48f, 0.25f), new Color(0.32f, 0.2f, 0.1f), 1);
                var mFloor = PSX("PSXFloor", 2, new Color(0.55f, 0.55f, 0.6f), new Color(0.18f, 0.16f, 0.22f), 2);
                var mBarrel = PSX("PSXBarrel", 3, new Color(0.75f, 0.15f, 0.1f), new Color(0.3f, 0.3f, 0.32f), 1);
                var mBrick = PSX("PSXBrick", 1, new Color(0.6f, 0.3f, 0.22f), new Color(0.25f, 0.22f, 0.2f), 1);
                var mStatue = PSX("PSXStatue", 2, new Color(0.2f, 0.85f, 0.9f), new Color(0.75f, 0.15f, 0.65f), 6);
                Mesh lowCyl = SaveAsset(MeshGen.Cylinder(8, 0.5f, 1f), MeshDir + "/LowCylinder.asset");
                Mesh lowKnot = SaveAsset(MeshGen.TorusKnot(2, 3, 48, 6, 1f, 0.32f), MeshDir + "/LowKnot.asset");

                Spawn("PSX Floor", cube, mFloor, ex.transform, floor + new Vector3(0, 0.03f, 0), new Vector3(3.0f, 0.06f, 3.0f));
                var c1 = Spawn("PSX Crate", cube, mCrate, ex.transform, floor + new Vector3(-0.75f, 0.36f, 0.35f), Vector3.one * 0.66f);
                c1.transform.localRotation = Quaternion.Euler(0, 12f, 0);
                var c2 = Spawn("PSX Crate", cube, mCrate, ex.transform, floor + new Vector3(-0.7f, 0.93f, 0.4f), Vector3.one * 0.48f);
                c2.transform.localRotation = Quaternion.Euler(0, -20f, 0);
                Spawn("PSX Barrel", lowCyl, mBarrel, ex.transform, floor + new Vector3(0.85f, 0.42f, 0.45f), new Vector3(0.55f, 0.8f, 0.55f));
                Spawn("PSX Wall", cube, mBrick, ex.transform, floor + new Vector3(0.1f, 0.6f, 1.25f), new Vector3(2.4f, 1.2f, 0.2f));
                var statue = Spawn("PSX Knot", lowKnot, mStatue, ex.transform, floor + new Vector3(0.05f, 1.45f, 0.75f), Vector3.one * 0.3f);
                AddSpinner(statue, new Vector3(0, 45f, 20f), 0.1f);
                AddLabel(ex.transform, "PS1 Retro", new Vector3(0, 1.7f, 0), Color.white, 0.03f);
            }

            // ================= Waving flag =================
            {
                const float exH = 2.1f;
                var ex = Isle(2, "Waving Flag", new Color(1.4f, 1.1f, 0.4f), exH,
                    "Vertex wave animation • gust noise • rebuilt normals • fold AO • back-lighting",
                    "All the motion is in the vertex shader: travelling sine waves plus gust noise run along the cloth, pinned at the pole and growing toward the free edge, and the flag droops when the wind drops. Normals are rebuilt from the same function, folds darken like cloth AO, light shines through from behind, and the design (band, border, star and weave) is drawn procedurally. Castles, ships and capture-the-flag.",
                    6.2f, 4f, out var basePos);
                Vector3 floor = new Vector3(0, -exH, 0);
                var mPole = SaveAsset(LitMat(new Color(0.75f, 0.75f, 0.8f), 0.9f, 0.7f), MatDir + "/FlagPole.mat");
                var mGold = SaveAsset(LitMat(new Color(1f, 0.75f, 0.3f), 1f, 0.8f), MatDir + "/FlagGold.mat");
                var mFlag = SaveAsset(NewMat("ShaderShowcase/WavingFlag"), MatDir + "/WavingFlag.mat");
                var mPennant = SaveAsset(NewMat("ShaderShowcase/WavingFlag"), MatDir + "/WavingPennant.mat");
                mPennant.SetColor("_FieldColor", new Color(0.1f, 0.4f, 0.2f));
                mPennant.SetColor("_BandColor", new Color(0.95f, 0.95f, 0.9f));
                mPennant.SetColor("_EmblemColor", new Color(0.9f, 0.2f, 0.15f));
                mPennant.SetVector("_Size", new Vector4(1.1f, 0.65f, 0, 0));
                mPennant.SetFloat("_Amplitude", 0.09f);
                mPennant.SetFloat("_WindSpeed", 2.9f);
                Mesh flagMesh = SaveAsset(MeshGen.FlagPlane(1.8f, 1.1f, 60, 36), MeshDir + "/FlagPlane.asset");
                Mesh pennantMesh = SaveAsset(MeshGen.FlagPlane(1.1f, 0.65f, 40, 24), MeshDir + "/PennantPlane.asset");

                Spawn("Flag Plinth", cylinder, SaveAsset(LitMat(new Color(0.35f, 0.33f, 0.36f), 0f, 0.3f), MatDir + "/FlagPlinth.mat"), ex.transform, floor + new Vector3(-0.9f, 0.15f, 0), new Vector3(0.6f, 0.3f, 0.6f));
                Spawn("Flag Pole", cylinder, mPole, ex.transform, floor + new Vector3(-0.9f, 1.7f, 0), new Vector3(0.07f, 3.4f, 0.07f));
                Spawn("Pole Finial", sphere, mGold, ex.transform, floor + new Vector3(-0.9f, 3.44f, 0), Vector3.one * 0.14f);
                Spawn("Flag", flagMesh, mFlag, ex.transform, floor + new Vector3(-0.87f, 2.75f, 0), Vector3.one);
                Spawn("Pennant Pole", cylinder, mPole, ex.transform, floor + new Vector3(0.9f, 1.1f, 0.7f), new Vector3(0.05f, 2.2f, 0.05f));
                Spawn("Pennant Finial", sphere, mGold, ex.transform, floor + new Vector3(0.9f, 2.22f, 0.7f), Vector3.one * 0.1f);
                Spawn("Pennant", pennantMesh, mPennant, ex.transform, floor + new Vector3(0.92f, 1.8f, 0.7f), Vector3.one);
                AddLabel(ex.transform, "Waving Flag", new Vector3(0, 1.75f, 0), Color.white, 0.03f);
            }

            order = ord;
        }

        static void AddSpray(Transform parent, Vector3 pos, Material mat)
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = 0.6f;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 160f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 40f;
            shape.radius = 0.7f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1.5f;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            main.playOnAwake = true;
        }

        static void AddEmbers(Transform parent, Vector3 localPos, Material mat)
        {
            var go = new GameObject("Embers");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // emit up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(1f, 0.8f, 0.5f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 18f;
            shape.radius = 0.2f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 1.2f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            main.playOnAwake = true;
        }

        // ------------------------------------------------------------------ helpers

        static ShowcaseExhibit MakeExhibit(Transform parent, string title, Vector3 pos, int order, string tech, string desc, float focusDist, float focusPitch)
        {
            var go = new GameObject("Exhibit - " + title);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ex = go.AddComponent<ShowcaseExhibit>();
            ex.order = order;
            ex.title = title;
            ex.technique = tech;
            ex.description = desc;
            ex.focusDistance = focusDist;
            ex.focusPitch = focusPitch;
            return ex;
        }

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

        static void AddSpinner(GameObject go, Vector3 dps, float bob, Space space = Space.Self)
        {
            var s = go.AddComponent<ShowcaseSpinner>();
            s.degreesPerSecond = dps;
            s.bobHeight = bob;
            s.space = space;
        }

        static void AddPointLight(Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            var l = new GameObject("Accent Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point;
            l.color = new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b));
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        static void AddRain(Transform parent, Vector3 localPos, Material streak)
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // emit along +Z = straight down
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = 0.36f;
            main.startSpeed = 9f;
            main.startSize = 0.025f;
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.8f, 0.85f, 1f, 0.55f);
            var emission = ps.emission;
            emission.rateOverTime = 1100f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.8f;
            shape.radiusThickness = 1f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.045f;
            renderer.lengthScale = 1f;
            renderer.sharedMaterial = streak;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            main.playOnAwake = true;
        }

        static void AddLabel(Transform parent, string text, Vector3 localPos, Color color, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.text = text;
            tm.fontSize = 96;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            go.AddComponent<ShowcaseBillboard>();
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Material NewMat(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception($"[ShaderShowcase] Shader '{shaderName}' not found - check the Console for shader compile errors.");
            return new Material(shader);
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
            string path = GenDir + "/ShowcasePostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.35f);
            color.contrast.Override(12f);
            color.saturation.Override(12f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);

            foreach (var c in profile.components)
                AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static void BakeEnvironment(Scene scene)
        {
            // Only the environment (ambient probe + skybox reflection) needs baking; no lightmaps.
            string lsPath = GenDir + "/ShowcaseLighting.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = "ShowcaseLighting" };
                AssetDatabase.CreateAsset(ls, lsPath);
            }
            ls.bakedGI = false;
            ls.realtimeGI = false;
            Lightmapping.lightingSettings = ls;
            try
            {
                if (!Lightmapping.Bake())
                    Debug.LogWarning("[ShaderShowcase] Environment bake did not complete; use Window > Rendering > Lighting > Generate Lighting.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ShaderShowcase] Environment bake failed: " + e.Message);
            }
        }

        static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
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

    /// <summary>Procedural meshes so the showcase needs no imported models.</summary>
    static class MeshGen
    {
        public static Mesh TorusKnot(int p, int q, int tubular, int radial, float radius, float tube)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 Pos(float u)
            {
                float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                float quOverP = (float)q / p * u;
                float cs = Mathf.Cos(quOverP);
                return new Vector3(radius * (2 + cs) * 0.5f * cu, radius * (2 + cs) * 0.5f * su, radius * Mathf.Sin(quOverP) * 0.5f);
            }

            for (int i = 0; i <= tubular; i++)
            {
                float u = (float)i / tubular * p * Mathf.PI * 2f;
                Vector3 p1 = Pos(u);
                Vector3 p2 = Pos(u + 0.01f);
                Vector3 T = p2 - p1;
                Vector3 N = p2 + p1;
                Vector3 B = Vector3.Cross(T, N).normalized;
                N = Vector3.Cross(B, T).normalized;
                for (int j = 0; j <= radial; j++)
                {
                    float v = (float)j / radial * Mathf.PI * 2f;
                    float cx = -tube * Mathf.Cos(v);
                    float cy = tube * Mathf.Sin(v);
                    Vector3 vert = p1 + cx * N + cy * B;
                    verts.Add(vert);
                    norms.Add((vert - p1).normalized);
                    uvs.Add(new Vector2((float)i / tubular, (float)j / radial));
                }
            }
            for (int i = 0; i < tubular; i++)
            for (int j = 0; j < radial; j++)
            {
                int a = i * (radial + 1) + j, b = (i + 1) * (radial + 1) + j, c = b + 1, d = a + 1;
                tris.AddRange(new[] { a, b, d, b, c, d });
            }
            return Finish("TorusKnot", verts, norms, uvs, tris);
        }

        public static Mesh UVSphere(int lon, int lat, float r)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float v = (float)y / lat;
                float theta = v * Mathf.PI;
                for (int x = 0; x <= lon; x++)
                {
                    float u = (float)x / lon;
                    float phi = u * Mathf.PI * 2f;
                    var n = new Vector3(-Mathf.Cos(phi) * Mathf.Sin(theta), Mathf.Cos(theta), Mathf.Sin(phi) * Mathf.Sin(theta));
                    verts.Add(n * r);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int a = y * (lon + 1) + x, b = a + lon + 1;
                if (y != 0) tris.AddRange(new[] { a, b, a + 1 });
                if (y != lat - 1) tris.AddRange(new[] { a + 1, b, b + 1 });
            }
            return Finish("Sphere", verts, norms, uvs, tris);
        }

        public static Mesh Cylinder(int seg, float r, float h)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float y0 = -h * 0.5f, y1 = h * 0.5f;
            // Sides.
            for (int i = 0; i <= seg; i++)
            {
                float a = (float)i / seg * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                verts.Add(n * r + Vector3.up * y0); norms.Add(n); uvs.Add(new Vector2((float)i / seg, 0));
                verts.Add(n * r + Vector3.up * y1); norms.Add(n); uvs.Add(new Vector2((float)i / seg, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                tris.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
            }
            // Caps.
            foreach (float y in new[] { y0, y1 })
            {
                var n = y > 0 ? Vector3.up : Vector3.down;
                int centre = verts.Count;
                verts.Add(new Vector3(0, y, 0)); norms.Add(n); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = (float)i / seg * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); norms.Add(n);
                    uvs.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
                }
                for (int i = 0; i < seg; i++)
                    tris.AddRange(new[] { centre, centre + 1 + i, centre + 2 + i });
            }
            return Finish("Cylinder", verts, norms, uvs, tris);
        }

        /// <summary>Torus around the Z axis (ring in the XY plane), or in XZ when flat.</summary>
        public static Mesh Torus(float major, float minor, int seg, int sides, bool flat = false)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = (float)i / seg * Mathf.PI * 2f;
                var c = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0) * major;
                var radial = c.normalized;
                for (int j = 0; j <= sides; j++)
                {
                    float v = (float)j / sides * Mathf.PI * 2f;
                    var n = radial * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    var p = c + n * minor;
                    if (flat) { p = new Vector3(p.x, p.z, p.y); n = new Vector3(n.x, n.z, n.y); }
                    verts.Add(p); norms.Add(n); uvs.Add(new Vector2((float)i / seg, (float)j / sides));
                }
            }
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * (sides + 1) + j, b = (i + 1) * (sides + 1) + j;
                tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
            }
            return Finish("Torus", verts, norms, uvs, tris);
        }

        /// <summary>Faceted gem: top apex, crown ring, girdle ring, long pavilion point. Flat-shaded.</summary>
        public static Mesh Gem(int sides, float crownR, float girdleY, float topY, float bottomDepth)
        {
            var top = new Vector3(0, topY, 0);
            var bottom = new Vector3(0, -bottomDepth, 0);
            var crown = new Vector3[sides];
            var girdle = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a0 = (float)i / sides * Mathf.PI * 2f;
                float a1 = (i + 0.5f) / sides * Mathf.PI * 2f;
                crown[i] = new Vector3(Mathf.Cos(a0) * crownR * 0.62f, girdleY + 0.35f, Mathf.Sin(a0) * crownR * 0.62f);
                girdle[i] = new Vector3(Mathf.Cos(a1) * crownR, girdleY, Mathf.Sin(a1) * crownR);
            }
            var faces = new List<Vector3[]>();
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                faces.Add(new[] { top, crown[i], crown[n] });
                faces.Add(new[] { crown[i], girdle[i], crown[n] });
                faces.Add(new[] { crown[n], girdle[i], girdle[n] });
                faces.Add(new[] { girdle[i], bottom, girdle[n] });
            }
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var centre = new Vector3(0, (topY - bottomDepth) * 0.25f, 0);
            foreach (var f in faces)
            {
                var n = Vector3.Cross(f[1] - f[0], f[2] - f[0]).normalized;
                var mid = (f[0] + f[1] + f[2]) / 3f;
                if (Vector3.Dot(n, mid - centre) < 0) { (f[1], f[2]) = (f[2], f[1]); n = -n; }
                foreach (var v in f) { tris.Add(verts.Count); verts.Add(v); norms.Add(n); uvs.Add(Vector2.zero); }
            }
            return Finish("Gem", verts, norms, uvs, tris);
        }

        /// <summary>Thousands of tapered blades in a disc. uv1 = (root.xyz, random).</summary>
        public static Mesh GrassPatch(float radius, int count, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector4>();
            var tris = new List<int>();
            const int segs = 3;
            for (int b = 0; b < count; b++)
            {
                float a = R() * Mathf.PI * 2f;
                float r = Mathf.Sqrt(R()) * radius;
                var root = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                float yaw = R() * Mathf.PI * 2f;
                var side = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                var facing = Vector3.Cross(side, Vector3.up);
                float height = 0.22f + R() * 0.26f;
                float width = 0.018f + R() * 0.014f;
                float lean = (R() - 0.3f) * 0.12f;
                float rnd = R();
                int start = verts.Count;
                for (int k = 0; k <= segs; k++)
                {
                    float h = (float)k / (segs + 1);
                    float w = width * (1f - h);
                    var centre = root + Vector3.up * height * h + facing * lean * h * h;
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        verts.Add(centre + side * w * sgn); norms.Add(facing);
                        uv0.Add(new Vector2(sgn * 0.5f + 0.5f, h)); uv1.Add(new Vector4(root.x, root.y, root.z, rnd));
                    }
                }
                verts.Add(root + Vector3.up * height + facing * lean); norms.Add(facing);
                uv0.Add(new Vector2(0.5f, 1f)); uv1.Add(new Vector4(root.x, root.y, root.z, rnd));
                for (int k = 0; k < segs; k++)
                {
                    int i0 = start + k * 2;
                    tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3 });
                }
                int last = start + segs * 2;
                tris.AddRange(new[] { last, start + (segs + 1) * 2, last + 1 });
            }
            var m = new Mesh { name = "GrassPatch", indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uv0); m.SetUVs(1, uv1);
            m.SetTriangles(tris, 0);
            m.bounds = new Bounds(new Vector3(0, 0.3f, 0), new Vector3(radius * 2f + 1f, 1.2f, radius * 2f + 1f));
            return m;
        }

        /// <summary>Duplicates a mesh into N shells; uv1.x = shell height 0..1.</summary>
        public static Mesh FurShells(Mesh baseMesh, int shells)
        {
            var bv = baseMesh.vertices; var bn = baseMesh.normals; var bt = baseMesh.tangents;
            var buv = baseMesh.uv; var btri = baseMesh.triangles;
            int n = bv.Length;
            var verts = new Vector3[n * shells]; var norms = new Vector3[n * shells];
            var tans = new Vector4[n * shells]; var uv0 = new Vector2[n * shells]; var uv1 = new Vector2[n * shells];
            var tris = new int[btri.Length * shells];
            for (int s = 0; s < shells; s++)
            {
                float h = (float)s / (shells - 1);
                for (int i = 0; i < n; i++)
                {
                    int k = s * n + i;
                    verts[k] = bv[i]; norms[k] = bn[i]; tans[k] = bt[i]; uv0[k] = buv[i]; uv1[k] = new Vector2(h, 0);
                }
                for (int t = 0; t < btri.Length; t++) tris[s * btri.Length + t] = btri[t] + s * n;
            }
            var m = new Mesh { name = "FurShells", indexFormat = IndexFormat.UInt32 };
            m.vertices = verts; m.normals = norms; m.tangents = tans; m.uv = uv0; m.uv2 = uv1;
            m.triangles = tris;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1.6f);
            return m;
        }

        /// <summary>Square grid with fbm hills that fall off toward a circular edge.</summary>
        public static Mesh TerrainDisc(float size, int cells, float radius, int seed)
        {
            float ox = seed * 13.7f, oz = seed * 7.3f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                float px = ((float)x / cells - 0.5f) * size;
                float pz = ((float)z / cells - 0.5f) * size;
                float hgt = 0f, amp = 0.5f, freq = 0.9f;
                for (int o = 0; o < 5; o++)
                {
                    hgt += Mathf.PerlinNoise(px * freq + ox, pz * freq + oz) * amp;
                    amp *= 0.5f; freq *= 2.1f;
                }
                float edge = Mathf.Clamp01(1f - Mathf.Sqrt(px * px + pz * pz) / radius);
                hgt = Mathf.Max(0f, hgt - 0.25f) * 1.5f * Mathf.SmoothStep(0f, 1f, edge * 2.5f);
                verts.Add(new Vector3(px, hgt, pz));
                uvs.Add(new Vector2((float)x / cells, (float)z / cells));
            }
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z * (cells + 1) + x, b = a + 1, c = a + cells + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = new Mesh { name = "Terrain", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Flat ring in XZ. uv.x = angle 0..1, uv.y = 0 inner .. 1 outer.</summary>
        public static Mesh Annulus(float inner, float outer, int seg, int rings)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = (float)i / seg * Mathf.PI * 2f;
                for (int j = 0; j <= rings; j++)
                {
                    float t = (float)j / rings;
                    float r = Mathf.Lerp(inner, outer, t);
                    verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2((float)i / seg, t));
                }
            }
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < rings; j++)
            {
                int a = i * (rings + 1) + j, b = (i + 1) * (rings + 1) + j;
                tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
            }
            return Finish("Annulus", verts, norms, uvs, tris);
        }

        /// <summary>Unit quad with cube-sized bounds so camera-facing billboards are never culled.</summary>
        /// <summary>Surface of revolution around Y. radius(t) for t in 0..1 from bottom to top; uv.y = t.</summary>
        public static Mesh Lathe(System.Func<float, float> radius, float height, int rings, int segs)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const float e = 0.002f;
            for (int j = 0; j <= rings; j++)
            {
                float t = (float)j / rings;
                float r = radius(t);
                float t0 = Mathf.Max(t - e, 0f), t1 = Mathf.Min(t + e, 1f);
                float dr = (radius(t1) - radius(t0)) / ((t1 - t0) * height);
                for (int s = 0; s <= segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                    v.Add(new Vector3(c * r, t * height, sn * r));
                    n.Add(new Vector3(c, -dr, sn).normalized);
                    uv.Add(new Vector2((float)s / segs, t));
                }
            }
            int row = segs + 1;
            for (int j = 0; j < rings; j++)
            for (int s = 0; s < segs; s++)
            {
                int a = j * row + s, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            return Finish("Lathe", v, n, uv, tris);
        }

        /// <summary>Round pool: floor, inner wall, top lip and outer wall (floor at y = 0).</summary>
        public static Mesh Basin(float r, float depth, float lip, int segs)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            void Strip(float r0, float y0, float r1, float y1, System.Func<Vector3, Vector3> normal)
            {
                int start = v.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(dir * r0 + Vector3.up * y0); n.Add(normal(dir)); uv.Add(new Vector2((float)s / segs, 0));
                    v.Add(dir * r1 + Vector3.up * y1); n.Add(normal(dir)); uv.Add(new Vector2((float)s / segs, 1));
                }
                for (int s = 0; s < segs; s++)
                {
                    int a = start + s * 2;
                    tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
            // Floor as concentric strips so it isn't one giant fan.
            for (int k = 0; k < 6; k++)
                Strip(r * k / 6f, 0f, r * (k + 1) / 6f, 0f, d => Vector3.up);
            Strip(r, 0f, r, depth, d => -d);                 // inner wall faces the centre
            Strip(r, depth, r + lip, depth, d => Vector3.up); // lip
            Strip(r + lip, depth, r + lip, -0.02f, d => d);  // outer wall
            return Finish("Basin", v, n, uv, tris);
        }

        /// <summary>Falling water sheet: starts at the origin, arcs out along +z and drops to y = -height. uv.y runs down the fall.</summary>
        public static Mesh WaterfallSheet(float width, float height, float throwOut, int segsX, int segsY)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            Vector3 P(float x01, float s)
            {
                float w = width * (1f + 0.3f * s);
                float x = (x01 - 0.5f) * w;
                float z = throwOut * (1f - Mathf.Pow(1f - s, 3f)) + 0.12f * Mathf.Cos((x01 - 0.5f) * Mathf.PI);
                return new Vector3(x, -height * s, z);
            }
            for (int j = 0; j <= segsY; j++)
            for (int i = 0; i <= segsX; i++)
            {
                float s = (float)j / segsY, x01 = (float)i / segsX;
                Vector3 p = P(x01, s);
                Vector3 ts = P(x01, Mathf.Min(s + 0.01f, 1f)) - P(x01, Mathf.Max(s - 0.01f, 0f));
                Vector3 tx = P(Mathf.Min(x01 + 0.01f, 1f), s) - P(Mathf.Max(x01 - 0.01f, 0f), s);
                Vector3 nn = Vector3.Cross(ts, tx).normalized;
                if (nn.z < 0) nn = -nn;
                v.Add(p); n.Add(nn); uv.Add(new Vector2(x01, s));
            }
            int row = segsX + 1;
            for (int j = 0; j < segsY; j++)
            for (int i = 0; i < segsX; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            return Finish("WaterfallSheet", v, n, uv, tris);
        }

        /// <summary>Capsule (radius 0.5, height 2) centred on the origin, like Unity's primitive.</summary>
        public static Mesh Capsule(int rings, int segs)
        {
            var m = Lathe(t =>
            {
                float y = t * 2f;
                if (y < 0.5f) return Mathf.Sqrt(Mathf.Max(0f, 0.25f - (0.5f - y) * (0.5f - y)));
                if (y > 1.5f) return Mathf.Sqrt(Mathf.Max(0f, 0.25f - (y - 1.5f) * (y - 1.5f)));
                return 0.5f;
            }, 2f, rings, segs);
            var v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i].y -= 1f;
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.name = "Capsule";
            return m;
        }

        /// <summary>Craggy cylinder of rock (base at y = 0) with Perlin bumps and ledges.</summary>
        public static Mesh RockPillar(float radius, float height, int rings, int segs, float roughness)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= rings; j++)
            for (int s = 0; s <= segs; s++)
            {
                float t = (float)j / rings, a = (float)(s % segs) / segs * Mathf.PI * 2f;
                float bump = Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + 5f, t * height * 0.35f + Mathf.Sin(a) * 2.2f) - 0.5f;
                float ledge = Mathf.Round(t * height * 0.8f) * 0.06f % 0.18f;
                float r = radius * (1f + bump * roughness * 2f) + ledge - (t > 0.97f ? (t - 0.97f) * 12f : 0f);
                v.Add(new Vector3(Mathf.Cos(a) * r, t * height, Mathf.Sin(a) * r));
                n.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                uv.Add(new Vector2((float)s / segs, t));
            }
            int row = segs + 1;
            for (int j = 0; j < rings; j++)
            for (int s = 0; s < segs; s++)
            {
                int a = j * row + s, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            int centre = v.Count;
            v.Add(new Vector3(0, height, 0)); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 1f));
            for (int s = 0; s < segs; s++) tris.AddRange(new[] { rings * row + s, centre, rings * row + s + 1 });
            var m = Finish("RockPillar", v, n, uv, tris);
            m.RecalculateNormals();
            return m;
        }

        /// <summary>Ribbed pumpkin shell centred on the origin; seam at the back (+Z).</summary>
        public static Mesh Pumpkin(float radius, float halfHeight, int ribs, int rings, int segs)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= rings; j++)
            for (int s = 0; s <= segs; s++)
            {
                float t = (float)j / rings, phi = (float)s / segs * Mathf.PI * 2f;
                float th = t * Mathf.PI;
                float rib = 0.9f + 0.1f * Mathf.Pow(Mathf.Abs(Mathf.Cos(phi * ribs * 0.5f)), 0.6f);
                float r = Mathf.Sin(th) * radius * rib;
                float y = -Mathf.Cos(th) * halfHeight;
                y += (Mathf.Pow(1f - Mathf.Sin(th), 6f)) * halfHeight * 0.25f * -Mathf.Sign(y); // dimples at the poles
                v.Add(new Vector3(Mathf.Sin(phi) * r, y, Mathf.Cos(phi) * r));
                n.Add(new Vector3(Mathf.Sin(phi) * Mathf.Sin(th), -Mathf.Cos(th), Mathf.Cos(phi) * Mathf.Sin(th)));
                uv.Add(new Vector2((float)s / segs, t));
            }
            int row = segs + 1;
            for (int j = 0; j < rings; j++)
            for (int s = 0; s < segs; s++)
            {
                int a = j * row + s, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = Finish("Pumpkin", v, n, uv, tris);
            m.RecalculateNormals();
            return m;
        }

        /// <summary>Round tubes swept along polylines (for neon letters).</summary>
        public static Mesh Tube(List<List<Vector3>> paths, float radius, int sides)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var path in paths)
            {
                int start = v.Count;
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 tIn = i > 0 ? (path[i] - path[i - 1]).normalized : (path[1] - path[0]).normalized;
                    Vector3 tOut = i < path.Count - 1 ? (path[i + 1] - path[i]).normalized : tIn;
                    Vector3 tan = (tIn + tOut).normalized;
                    if (tan.sqrMagnitude < 1e-4f) tan = tOut;
                    float miter = 1f / Mathf.Max(0.35f, Vector3.Dot(tan, tOut));
                    Vector3 side = Vector3.Cross(tan, Vector3.forward).normalized;
                    Vector3 up = Vector3.Cross(side, tan).normalized;
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = (float)k / sides * Mathf.PI * 2f;
                        Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                        float stretch = 1f + (miter - 1f) * Mathf.Abs(Vector3.Dot(dir, (tOut - tIn).normalized));
                        v.Add(path[i] + dir * radius * stretch); n.Add(dir); uv.Add(new Vector2((float)k / sides, i));
                    }
                }
                int row = sides + 1;
                for (int i = 0; i < path.Count - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * row + k, b = a + 1, c = a + row, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            }
            return Finish("Tube", v, n, uv, tris);
        }

        /// <summary>Flat flag grid in XY, hoist edge at x = 0. The shader animates it from uv.</summary>
        public static Mesh FlagPlane(float width, float height, int cellsX, int cellsY)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= cellsY; j++)
            for (int i = 0; i <= cellsX; i++)
            {
                float u = (float)i / cellsX, w = (float)j / cellsY;
                v.Add(new Vector3(u * width, (w - 0.5f) * height, 0)); n.Add(Vector3.back); uv.Add(new Vector2(u, w));
            }
            int row = cellsX + 1;
            for (int j = 0; j < cellsY; j++)
            for (int i = 0; i < cellsX; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = Finish("FlagPlane", v, n, uv, tris);
            m.bounds = new Bounds(new Vector3(width * 0.5f, 0, 0), new Vector3(width + 0.5f, height + 0.6f, 1.2f));
            return m;
        }

        public static Mesh PaddedQuad()
        {
            var m = new Mesh { name = "BillboardQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1.2f);
            return m;
        }

        /// <summary>Round terrain built from rings, so it fits a circular base exactly.</summary>
        public static Mesh PolarTerrain(float radius, int rings, int segs, System.Func<float, float, float> height)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            verts.Add(new Vector3(0, height(0, 0), 0));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float rr = radius * r / rings;
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((radius - rr) / (radius * 0.18f)));
                for (int s = 0; s < segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * rr, z = Mathf.Sin(a) * rr;
                    verts.Add(new Vector3(x, height(x, z) * edge, z));
                    uvs.Add(new Vector2(x / (radius * 2f) + 0.5f, z / (radius * 2f) + 0.5f));
                }
            }
            for (int s = 0; s < segs; s++)
                tris.AddRange(new[] { 0, 1 + (s + 1) % segs, 1 + s });
            for (int r = 1; r < rings; r++)
            {
                int a0 = 1 + (r - 1) * segs, b0 = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    tris.AddRange(new[] { a0 + s, a0 + s1, b0 + s, a0 + s1, b0 + s1, b0 + s });
                }
            }
            var m = new Mesh { name = "PolarTerrain", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            // Make sure it faces up.
            if (m.normals[0].y < 0) { var t = m.triangles; for (int i = 0; i < t.Length; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); m.triangles = t; m.RecalculateNormals(); }
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>Unshares triangles and stores barycentric coordinates in vertex colour.</summary>
        public static Mesh Barycentric(Mesh src)
        {
            var sv = src.vertices; var sn = src.normals; var st = src.triangles;
            var verts = new Vector3[st.Length]; var norms = new Vector3[st.Length];
            var cols = new Color[st.Length]; var tris = new int[st.Length];
            var bary = new[] { new Color(1, 0, 0, 1), new Color(0, 1, 0, 1), new Color(0, 0, 1, 1) };
            for (int i = 0; i < st.Length; i++)
            {
                verts[i] = sv[st[i]]; norms[i] = sn[st[i]]; cols[i] = bary[i % 3]; tris[i] = i;
            }
            var m = new Mesh { name = "Barycentric", indexFormat = st.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.vertices = verts; m.normals = norms; m.colors = cols; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Grid(float size, int cells)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int z = 0; z <= cells; z++)
            for (int x = 0; x <= cells; x++)
            {
                verts.Add(new Vector3(((float)x / cells - 0.5f) * size, 0, ((float)z / cells - 0.5f) * size));
                norms.Add(Vector3.up);
                uvs.Add(new Vector2((float)x / cells, (float)z / cells));
            }
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z * (cells + 1) + x, b = a + 1, c = a + cells + 1, d = c + 1;
                tris.AddRange(new[] { a, c, b, b, c, d });
            }
            var m = Finish("Grid", verts, norms, uvs, tris);
            // Waves move vertices; pad bounds so the ocean is never culled.
            m.bounds = new Bounds(Vector3.zero, new Vector3(size, 4f, size));
            return m;
        }

        /// <summary>Builds the mesh and flips any triangle whose winding disagrees with its vertex normals.</summary>
        static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 face = Vector3.Cross(b - a, c - a);
                Vector3 avg = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                if (Vector3.Dot(face, avg) < 0) { (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }
            }
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
