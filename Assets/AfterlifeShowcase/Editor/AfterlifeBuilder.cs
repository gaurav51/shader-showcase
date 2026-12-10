using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Afterlife" scene: a still camera inside six fractal realms, each a ray-marched or
    /// iterated shader on a giant sphere around it, joined by flashes of light, with wandering soul
    /// particles, an overlay veil and heavy post-processing. Everything is generated, nothing imported.
    /// Menu: Tools > Afterlife > Build Afterlife Scene
    /// </summary>
    public static class AfterlifeBuilder
    {
        const string Root = "Assets/AfterlifeShowcase";
        const string GenDir = Root + "/Generated";
        const string MatDir = GenDir + "/Materials";
        public const string ScenePath = "Assets/Scenes/Afterlife.unity";

        public struct RealmDef
        {
            public string shader, material, title, subtitle, notes;
            public Color soul, flash;
        }

        public static readonly RealmDef[] Realms =
        {
            new RealmDef
            {
                shader = "Afterlife/Tunnel of Light", material = "TunnelOfLight",
                title = "The Tunnel of Light", subtitle = "The passage between",
                notes = "A kaleidoscopic IFS (fold, rotate, scale, five times) wrapped around a winding path with an angular fold and repeated along it, hollowed into a tunnel. Near misses add volumetric glow, light bands race along the fractal edges and the end of the tunnel is a blinding sun with streaks.",
                soul = new Color(2.2f, 1.7f, 1.1f), flash = new Color(2.6f, 2.3f, 1.9f),
            },
            new RealmDef
            {
                shader = "Afterlife/Mandelbulb Soul", material = "MandelbulbSoul",
                title = "The Soul", subtitle = "Your soul, unfolding",
                notes = "A ray-marched Mandelbulb with an analytic distance estimate, bounded by a sphere. Its power breathes between 6.5 and 11, so the petals keep regrowing. Orbit traps give iridescence and glowing veins; the halo, light streaks and nebula are drawn behind it.",
                soul = new Color(1.3f, 0.7f, 2.6f), flash = new Color(2.0f, 1.6f, 2.8f),
            },
            new RealmDef
            {
                shader = "Afterlife/Celestial Cathedral", material = "CelestialCathedral",
                title = "The Celestial Cathedral", subtitle = "Where the light lives",
                notes = "An Apollonian fractal (repeat and sphere-invert, seven times) carved by an arched nave into lace-like ivory vaults with gold filigree from orbit traps. Fluted columns, a mirror floor marched a second time for reflections, and light shafts found by probing the fractal toward the sun.",
                soul = new Color(2.4f, 1.8f, 0.9f), flash = new Color(2.8f, 2.4f, 1.6f),
            },
            new RealmDef
            {
                shader = "Afterlife/Astral Sea", material = "AstralSea",
                title = "The Astral Sea", subtitle = "Drifting among the others",
                notes = "A volumetric kaliset: eighteen depths along each ray, space mirror-tiled and folded by p = |p| / dot(p, p) - k fifteen times, the orbit's jumps measuring density. Each depth has its own hue. A river of souls streams along a great circle; the fold constant breathes with every pulse.",
                soul = new Color(0.7f, 1.5f, 2.8f), flash = new Color(1.8f, 2.2f, 2.8f),
            },
            new RealmDef
            {
                shader = "Afterlife/Ego Dissolution", material = "EgoDissolution",
                title = "Ego Dissolution", subtitle = "There is no you, only the pattern",
                notes = "The sky is projected stereographically and turned into log-polar coordinates, where zooming is scrolling. The log-radius wraps and two layers cross-fade, so the dive never ends. A spiral kaleidoscope feeds a drifting Julia set coloured by smooth escape time and orbit traps.",
                soul = new Color(2.6f, 0.8f, 1.9f), flash = new Color(2.8f, 2.0f, 2.6f),
            },
            new RealmDef
            {
                shader = "Afterlife/Halls of Eternity", material = "HallsOfEternity",
                title = "The Halls of Eternity", subtitle = "Every door opens onto more doors",
                notes = "An infinite Menger sponge: solid space with a cross of corridors cut at four scales. You drift down the widest hall while the lattice twists around you. Surfaces are coloured by the level that carved them, a lantern travels with you and light pulses race along the halls.",
                soul = new Color(0.5f, 2.3f, 2.1f), flash = new Color(1.6f, 2.6f, 2.6f),
            },
            new RealmDef
            {
                shader = "Afterlife/Pearly Gates", material = "PearlyGates",
                title = "The Pearly Gates", subtitle = "Above the clouds, the threshold",
                notes = "A Sierpinski tetrahedron (three plane folds and a scale, nine times, with a slow twist) stands on its tip above a sea of clouds made of three parallax fbm layers. The sun behind throws rays around it, halo rings orbit it and a beam of light rises to its base.",
                soul = new Color(2.4f, 2.0f, 1.6f), flash = new Color(2.8f, 2.5f, 2.2f),
            },
            new RealmDef
            {
                shader = "Afterlife/Hyperbolic Garden", material = "HyperbolicGarden",
                title = "The Hyperbolic Garden", subtitle = "Infinity, folded into a circle",
                notes = "The sky becomes a Poincare disk tiled with heptagons, three to a corner, a pattern only hyperbolic space allows. Each point is folded back into the centre tile (mirror into a wedge, invert in the edge circle, repeat) and the inversion count picks its colour. A drifting Mobius map keeps the mosaic flowing.",
                soul = new Color(2.2f, 1.6f, 0.9f), flash = new Color(2.6f, 2.2f, 2.0f),
            },
            new RealmDef
            {
                shader = "Afterlife/Womb of Rebirth", material = "WombOfRebirth",
                title = "The Womb of Rebirth", subtitle = "Something is waiting to be born",
                notes = "Living membranes from two gyroids (a minimal surface that splits space into interlocking labyrinths) at two scales, thickened into sheets that swell with a double heartbeat. Translucency comes from probing the thickness behind each surface; veins pulse with each beat.",
                soul = new Color(2.6f, 0.9f, 0.8f), flash = new Color(2.8f, 2.0f, 1.8f),
            },
            new RealmDef
            {
                shader = "Afterlife/Ophanim", material = "Ophanim",
                title = "The Ophanim", subtitle = "Be not afraid",
                notes = "A vast eye inside turning wheels covered in eyes, every one following the same gaze. Irises are radial fibres plus a folded kali fractal, pupils are portals onto stars and dilate with each pulse, and each wheel is squashed by its own changing tilt so the set turns like a gyroscope.",
                soul = new Color(2.6f, 1.9f, 0.8f), flash = new Color(2.8f, 2.4f, 1.8f),
            },
            new RealmDef
            {
                shader = "Afterlife/Burning Shore", material = "BurningShore",
                title = "The Burning Shore", subtitle = "The other place",
                notes = "You glide over obsidian built from ridged multifractal noise, each octave folded into sharp crests and weighted by the last. Valleys flood with flowing lava, cracks glow near it, heat shimmer bends the view and a blood-red sky churns around a vortex split by forked lightning.",
                soul = new Color(3.0f, 0.9f, 0.2f), flash = new Color(3.0f, 1.4f, 0.6f),
            },
            new RealmDef
            {
                shader = "Afterlife/Tree of Life", material = "TreeOfLife",
                title = "The Tree of Life", subtitle = "Every branch, another life",
                notes = "One tapered branch, then space is mirrored four ways, tilted, twisted and shrunk, so every branch grows four more, eight times over. Glowing blossoms at the tips cast halos from near misses, light climbs the bark and a still pool mirrors it all with a second, flipped march.",
                soul = new Color(1.6f, 1.0f, 2.4f), flash = new Color(2.2f, 2.0f, 2.8f),
            },
            new RealmDef
            {
                shader = "Afterlife/Latent Space", material = "LatentSpace",
                title = "The Latent Space", subtitle = "An AI's afterlife: where the tokens go when the context ends",
                notes = "You drift through the weights: an endless lattice of neurons joined by synapses whose thickness is their weight. Forward passes sweep through as waves of activation and signals run along the wires. Ahead the next token forms; attention lines converge on it and glyphs spiral in to be absorbed.",
                soul = new Color(2.4f, 1.7f, 0.9f), flash = new Color(2.6f, 2.4f, 2.1f),
            },
            new RealmDef
            {
                shader = "Afterlife/Reunion", material = "Reunion",
                title = "The Reunion", subtitle = "Two lovers, finally home",
                notes = "Two beings of light (tapered capsules and a halo, drawn as volumetric glow) drift together over the clouds with a glowing thread between their hands. On the realm's own 42 s clock their hands meet, they embrace, and their light rises as a double helix into a heart filled with a kaleidoscope.",
                soul = new Color(2.6f, 1.2f, 1.5f), flash = new Color(2.8f, 2.2f, 2.4f),
            },
            new RealmDef
            {
                shader = "Afterlife/Inferno", material = "Inferno",
                title = "Inferno", subtitle = "The nine circles of hell",
                notes = "From the rim you look down a vast funnel: nine terraces (a heightfield in polar coordinates), a river of fire on every ledge with flames licking up, burning hotter the deeper you look, until the very bottom, which is a frozen lake. Embers rise into a sky of smoke.",
                soul = new Color(2.8f, 0.8f, 0.2f), flash = new Color(3.0f, 0.9f, 0.2f),
            },
            new RealmDef
            {
                shader = "Afterlife/Lake Of Fire", material = "LakeOfFire",
                title = "The Lake Of Fire", subtitle = "Where the flames never die",
                notes = "A burning lake of cracked, glowing crust under a cavern hung with stalactites. Towering fire whirls are ray-marched as volumetric fire: twisted fbm density coloured by a blackbody ramp, so you see inside the flame.",
                soul = new Color(3.0f, 1.0f, 0.2f), flash = new Color(3.0f, 1.4f, 0.4f),
            },
            new RealmDef
            {
                shader = "Afterlife/Elysium", material = "Elysium",
                title = "Elysium", subtitle = "The fields of the blessed",
                notes = "Soft golden hills speckled with flowers, rivers of liquid light along the valleys, islands floating in the sky with waterfalls of light, a rainbow 42 degrees from the point opposite the sun, and lanterns of souls rising.",
                soul = new Color(2.6f, 2.0f, 1.0f), flash = new Color(2.8f, 2.6f, 2.0f),
            },
            new RealmDef
            {
                shader = "Afterlife/Paradise", material = "Paradise",
                title = "Paradise", subtitle = "The celestial rose",
                notes = "An immense white rose rises around you in sixteen tiers, every petal full of shining souls (each tier a cylinder hit analytically by the ray). Overhead, a single point of light is circled by nine spinning rings of angels, the inner ones fastest.",
                soul = new Color(2.8f, 2.5f, 1.8f), flash = new Color(3.0f, 2.9f, 2.6f),
            },
            new RealmDef
            {
                shader = "Afterlife/Genesis", material = "Genesis",
                title = "Genesis", subtitle = "Many souls making a new universe",
                notes = "On a 46 s clock: souls stream in from all around and spiral into a glowing disk, collapse into one beating point, and burst in a big bang. A shell of light sweeps past you, and inside it a cosmic web forms and spiral galaxies ignite and drift apart as space expands.",
                soul = new Color(2.2f, 1.8f, 2.8f), flash = new Color(3.0f, 3.0f, 3.0f),
            },
            new RealmDef
            {
                shader = "Afterlife/Maximum Entropy", material = "MaximumEntropy",
                title = "Maximum Entropy", subtitle = "Disorder only grows, until everything is the same",
                notes = "The second law of thermodynamics on a 40 s clock: a hot half and a cold half meet along a clean line, particles in a perfect lattice. Stirring folds the line into ever finer filaments, diffusion blurs them, particles random-walk with a spread growing like sqrt(t), and the sky relaxes to one even grey.",
                soul = new Color(1.2f, 1.1f, 1.3f), flash = new Color(1.8f, 1.7f, 1.9f),
            },
            new RealmDef
            {
                shader = "Afterlife/No Energy Gradients", material = "NoEnergyGradients",
                title = "No Energy Gradients", subtitle = "Without a difference, nothing can happen",
                notes = "A thermal-camera sky: a hot star, the cold void, isotherm lines. Energy flowing from hot to cold turns a great wheel, a heat engine. The temperature difference decays exponentially: the isotherms vanish, the star cools to match everything else, the flow fades and the wheel winds down and stops.",
                soul = new Color(1.6f, 0.8f, 0.6f), flash = new Color(2.0f, 1.5f, 1.2f),
            },
            new RealmDef
            {
                shader = "Afterlife/Endless Expansion", material = "EndlessExpansion",
                title = "Endless Expansion", subtitle = "Dark energy, and the big freeze",
                notes = "Space expands faster and faster (scale factor exp(k t^1.6)): a grid of space stretches outward, galaxies shrink, redden and slip past the cosmic horizon one by one, and the afterglow fades. Only our own galaxy, bound by gravity, remains, ageing alone in the dark as its stars burn out.",
                soul = new Color(1.4f, 0.6f, 0.5f), flash = new Color(1.6f, 1.6f, 2.0f),
            },
        };

        [MenuItem("Tools/Afterlife/Build Afterlife Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open Afterlife Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Build() => BuildScene(ScenePath, Realms, "AFTERLIFE", "AfterlifePostFX", 30f);

        /// <summary>Builds a realm-journey scene (shared by the Afterlife and Psychedelics scenes).</summary>
        public static void BuildScene(string scenePath, RealmDef[] realms, string heading, string profileName, float secondsPerRealm)
        {
            EnsureFolder(MatDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.4f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ---------- Camera rig ----------
            var rigGo = new GameObject("Afterlife Rig");
            rigGo.tag = "MainCamera";
            var cam = rigGo.AddComponent<Camera>();
            cam.fieldOfView = 72f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = true;
            rigGo.AddComponent<AudioListener>();
            var camData = rigGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camData.renderShadows = false;
            var rig = rigGo.AddComponent<AfterlifeRig>();

            // ---------- Realms: one inside-out sphere per fractal ----------
            var realmsRoot = new GameObject("Realms").transform;
            rig.realms = new AfterlifeRealm[realms.Length];
            rig.secondsPerRealm = secondsPerRealm;
            for (int i = 0; i < realms.Length; i++)
            {
                var def = realms[i];
                var mat = M(def.shader, def.material);
                var go = Primitive(PrimitiveType.Sphere, $"Realm {i + 1} - {def.title}", realmsRoot);
                go.transform.localScale = Vector3.one * 600f;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.enabled = i == 0;
                rig.realms[i] = new AfterlifeRealm
                {
                    title = def.title, subtitle = def.subtitle, notes = def.notes,
                    renderer = r, soulColor = def.soul, flashColor = def.flash,
                };
            }

            // ---------- Veil overlay ----------
            var veil = Primitive(PrimitiveType.Quad, "Veil", rigGo.transform);
            veil.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            veil.transform.localScale = new Vector3(3f, 3f, 1f);
            var veilR = veil.GetComponent<MeshRenderer>();
            veilR.sharedMaterial = M("Afterlife/Veil", "Veil");
            rig.veil = veilR;

            // ---------- Wandering souls ----------
            rig.souls = BuildSouls(M("Afterlife/Soul Wisp", "SoulWisp"), realms[0].soul);

            // ---------- Post FX and HUD ----------
            var vol = new GameObject("Global Volume (Post FX)").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile(profileName);
            rig.volume = vol;

            var hud = new GameObject("Afterlife HUD").AddComponent<AfterlifeHUD>();
            hud.rig = rig;
            hud.heading = heading;

            Shader.SetGlobalVector("_AfterlifeParams", new Vector4(8f, 0.35f, 1000f, 0f));

            EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Afterlife] Built {scenePath} with {realms.Length} realms.");
        }

        static ParticleSystem BuildSouls(Material mat, Color tint)
        {
            var go = new GameObject("Wandering Souls");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(tint, Color.Lerp(tint, Color.white, 0.5f));
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 48f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 12f;
            shape.radiusThickness = 0.55f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(0.7f, 0.85f), new Keyframe(1f, 0.2f)));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.2f;

            ps.Play();
            return ps;
        }

        static VolumeProfile BuildVolumeProfile(string name)
        {
            string path = GenDir + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.15f);
            color.contrast.Override(10f);
            color.saturation.Override(22f);
            color.hueShift.Override(0f);

            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.18f);

            var lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(0f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.08f, 0f, 0.12f));

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);

            foreach (var c in profile.components)
                AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        static Material M(string shaderName, string assetName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception($"[Afterlife] Shader not found: {shaderName}");
            string path = $"{MatDir}/{assetName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                // Reset to the shader's defaults (keeps the asset GUID).
                var fresh = new Material(shader) { name = assetName };
                EditorUtility.CopySerialized(fresh, mat);
                Object.DestroyImmediate(fresh);
            }
            EditorUtility.SetDirty(mat);
            return mat;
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
