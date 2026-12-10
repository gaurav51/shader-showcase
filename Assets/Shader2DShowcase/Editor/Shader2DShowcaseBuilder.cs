using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Shader2DShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Shader2DShowcase" scene: an orthographic gallery wall of thirty 2D shader
    /// exhibits (sprite effects, procedural FX and full-panel scenes). Every sprite is painted in
    /// code, so nothing is imported.
    /// Menu: Tools > 2D Shader Showcase > Build 2D Shader Scene
    /// </summary>
    public static class Shader2DShowcaseBuilder
    {
        const string Root = "Assets/Shader2DShowcase";
        const string GenDir = Root + "/Generated";
        const string SpriteDir = GenDir + "/Sprites";
        const string MatDir = GenDir + "/Materials";
        public const string ScenePath = "Assets/Scenes/Shader2DShowcase.unity";

        public const int Columns = 6;
        public const int Rows = 5;
        public const float SpacingX = 4.8f;
        public const float SpacingY = 5.3f;
        public const float FrameSize = 4.2f;
        public const float ContentSize = 3.6f;

        static Mesh s_Quad;
        static Material s_FrameMat;
        static Transform s_Exhibits;

        [MenuItem("Tools/2D Shader Showcase/Build 2D Shader Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/2D Shader Showcase/Open 2D Shader Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static Vector2 GridPosition(int index)
        {
            int col = index % Columns;
            int row = index / Columns;
            return new Vector2((col - (Columns - 1) * 0.5f) * SpacingX, ((Rows - 1) * 0.5f - row) * SpacingY);
        }

        public static void Build()
        {
            EnsureFolder(SpriteDir);
            EnsureFolder(MatDir);

            // ---------- Procedural art ----------
            var heart = SaveSprite("CrystalHeart", Shader2DSpritePainter.CrystalHeart());
            var shield = SaveSprite("Shield", Shader2DSpritePainter.Shield());
            var robot = SaveSprite("RobotHead", Shader2DSpritePainter.Robot());
            var coin = SaveSprite("CoinHeight", Shader2DSpritePainter.CoinHeight(), srgb: false);
            var grass = SaveSprite("GrassTuft", Shader2DSpritePainter.GrassTuft());
            var card = SaveSprite("TradingCard", Shader2DSpritePainter.Card());
            var sunset = SaveSprite("SunsetLandscape", Shader2DSpritePainter.SunsetLandscape());
            var city = SaveSprite("NightCity", Shader2DSpritePainter.NightCity(), wrap: TextureWrapMode.Repeat);
            var dungeon = SaveSprite("DungeonMap", Shader2DSpritePainter.DungeonMap());
            var hex = SaveSprite("HexMosaic", Shader2DSpritePainter.HexMosaic());
            var sword = SaveSprite("Sword", Shader2DSpritePainter.Sword());
            var potion = SaveSprite("Potion", Shader2DSpritePainter.Potion());
            var hero = SaveSprite("Hero", Shader2DSpritePainter.Hero());

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            s_Quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;

            // ---------- Backdrop ----------
            var backdrop = Quad("Gallery Backdrop", null, M("Shader2D/Gallery Backdrop", "GalleryBackdrop"), new Vector3(0f, 0f, 5f), new Vector2(100f, 72f));
            backdrop.GetComponent<MeshRenderer>().sortingOrder = -100;

            s_FrameMat = M("Shader2D/Panel Frame", "PanelFrame", m => m.SetFloat("_Inner", ContentSize * 0.5f / FrameSize));
            s_Exhibits = new GameObject("Exhibits").transform;
            int i = 0;

            // ---------- Row 1: sprite effects ----------
            {
                var p = Panel(i++, "Sprite Outline Glow", "Alpha dilation • rainbow outline • halo • inner rim",
                    "Sixteen taps around each pixel find where the sprite's alpha ends: that band becomes the outline, a wider ring averages into a soft halo and a tight inner ring lights the inside edge. The colour flows around the sprite with a highlight chasing it.",
                    "Hover to thicken the outline.");
                AddSprite(p, heart, M("Shader2D/Sprite Outline Glow", "OutlineGlow"), ContentSize * 0.92f);
            }
            {
                var p = Panel(i++, "Dissolve & Burn", "Noise threshold • black-body edge • char band • rising embers",
                    "A threshold sweeps through fbm noise plus distance from an origin, so the sprite burns away from that point. Pixels just past the cut glow on a fire ramp, a wider band chars the paint, and embers rise from freshly burnt pixels.",
                    "Click the shield to ignite it from that spot.");
                AddSprite(p, shield, M("Shader2D/Sprite Dissolve", "Dissolve"), ContentSize * 0.95f);
            }
            {
                var p = Panel(i++, "Hologram Glitch", "Hashed bursts • block shear • RGB split • scanlines",
                    "Time is cut into slices and hashed: some slices become bursts that shear random row blocks, pull the colour channels apart and drop pieces out. Between bursts it is a steady hologram with scanlines, a scan bar, edge glow and flicker.",
                    "Hover for more glitches, click for a burst.");
                AddSprite(p, robot, M("Shader2D/Sprite Holo Glitch", "HoloGlitch"), ContentSize * 0.95f);
            }
            {
                var p = Panel(i++, "Embossed Gold & Shine", "Height-map normals • banded reflection • glint sweep • sparkles",
                    "The sprite's red channel is a height map: central differences give a normal per pixel, lit by a moving light and reflecting a banded fake environment through a gold gradient map. A diagonal glint sweeps across and star sparkles twinkle.",
                    "Hover to move the light, click for a glint.");
                AddSprite(p, coin, M("Shader2D/Sprite Metal Shine", "MetalShine"), ContentSize * 0.95f);
            }
            {
                var p = Panel(i++, "Wind Sway Foliage", "Height-weighted UV shear • gusts • pointer push",
                    "Done in the fragment so it works on any sprite: the lookup is sheared by a sway that grows with height squared, mixing a slow wave, noise gusts and per-blade flutter. Tips catch the light as they bend; the roots never move.",
                    "Sweep the pointer through the grass to push it.");
                AddSprite(p, grass, M("Shader2D/Sprite Wind Sway", "WindSway"), ContentSize * 0.98f);
            }
            {
                var p = Panel(i++, "Holographic Foil Card", "Tilt-driven rainbow • diamond emboss • glitter facets • glare",
                    "A tilt vector shifts a rainbow along the card, broken up by a diamond emboss and noise like thin-film foil. Foil shows on the frame and the dark art, a glare band slides with the tilt and glitter cells flash when their facet faces you.",
                    "Hover to tilt the card.");
                var r = AddSprite(p, card, M("Shader2D/Holo Foil Card", "HoloFoilCard"), ContentSize * 0.97f);
                p.contentSize = new Vector2(r.bounds.size.x, r.bounds.size.y);
            }

            // ---------- Row 2: procedural effects ----------
            {
                var p = Panel(i++, "Toon Campfire", "Eroded teardrops • posterised bands • wind lean • sparks",
                    "A teardrop gradient is eroded by fbm scrolling upward, then posterised into hard cartoon bands with a thin anti-aliased edge. Three tongues, crossed logs with glowing rings, an ember bed and rising sparks complete the fire.",
                    "Hover to blow the flames toward the pointer.");
                AddQuad(p, M("Shader2D/Stylized Fire 2D", "StylizedFire"));
            }
            {
                var p = Panel(i++, "Vortex Portal", "1/r twist • lensed starfield • photon ring • infalling sparks",
                    "Space is rotated by an angle that grows toward the centre, so fbm sampled there spirals inward. Stars behind are lensed toward the hole, the event horizon gets a photon ring and sparks fall in along log spirals.",
                    "Hover to spin it up, click for a shock ring.");
                AddQuad(p, M("Shader2D/Vortex Portal 2D", "VortexPortal"));
            }
            {
                var p = Panel(i++, "Lightning Strike", "Pinned jagged noise • branches • strike envelope • lit clouds",
                    "Each bolt is a distance field to a centre line displaced by piecewise-linear noise at four octaves and pinned at both ends; three branches fork off it. A flash, re-strike and decay envelope lights the clouds and the ground.",
                    "Hover to pull the arc to the pointer, click to strike there.");
                AddQuad(p, M("Shader2D/Lightning 2D", "Lightning"));
            }
            {
                var p = Panel(i++, "Shockwave Distortion", "Gaussian-derivative displacement • chromatic split",
                    "Each ring pushes pixels outward ahead of its front and pulls them in behind (a gaussian derivative), so the image visibly bulges. Red, green and blue are displaced by different amounts for a chromatic fringe; the front gets a bright rim.",
                    "Click anywhere on the mosaic to fire a shockwave.");
                AddQuad(p, M("Shader2D/Shockwave 2D", "Shockwave", m => m.SetTexture("_MainTex", hex.texture)));
            }
            {
                var p = Panel(i++, "Metaball Lava Lamp", "Inverse-square field • gradient normals • glass",
                    "Eight wax blobs drift on Lissajous paths and sum an inverse-square field with pools at both ends. The iso-surface is shaded from the field's gradient for a soft rim and glint and coloured by height, inside a glass capsule.",
                    "Hover to drop your own blob into the lamp.");
                AddQuad(p, M("Shader2D/Lava Lamp 2D", "LavaLamp"));
            }
            {
                var p = Panel(i++, "Liquid Orb", "Spring-driven slosh • travelling waves • bubbles • glass",
                    "The surface is the fill level plus a tilt and two travelling waves whose size follows a damped spring in C#, so the liquid sloshes and settles. Depth gradient, swirl, bubbles and a bright meniscus sit inside a glass sphere.",
                    "Hover to set the level, click to take a gulp.");
                var r = AddQuad(p, M("Shader2D/Liquid Orb", "LiquidOrb"));
                var orb = p.gameObject.AddComponent<Shader2DLiquidOrb>();
                orb.panel = p;
                orb.target = r;
            }

            // ---------- Row 3: whole-panel scenes ----------
            {
                var p = Panel(i++, "Moonlit Lake Reflection", "Mirrored scene function • perspective waves • moon glitter",
                    "The sky, moon, mountains and cabin are one procedural function. The lake calls it again mirrored about the horizon, with wave offsets that grow toward the viewer, then adds a depth tint and a glittering moon path.",
                    "Click the water to drop a pebble.");
                AddQuad(p, M("Shader2D/Water Reflection 2D", "WaterReflection"));
            }
            {
                var p = Panel(i++, "Top-Down Ocean", "Shore SDF • toon depth • Voronoi caustics • rolling foam",
                    "Islands are a noisy signed distance field. Distance from shore drives a banded depth ramp, two drifting Voronoi layers make caustics in the shallows and foam bands roll in and break up with noise. Trees cast toon shadows.",
                    "Hover to make a wake, click to splash.");
                AddQuad(p, M("Shader2D/Top-Down Water", "TopDownWater"));
            }
            {
                var p = Panel(i++, "Fog of War", "Noisy reveal mask • torch light • layered fog",
                    "Light sources carve a visibility mask with a noise-wobbled edge. Seen ground is torch-lit with flicker; unseen ground is dimmed, desaturated and buried under two layers of drifting fog that glow where they meet the light.",
                    "Hover to carry a lantern, click to drop a flare.");
                AddQuad(p, M("Shader2D/Fog of War", "FogOfWar", m => m.SetTexture("_MainTex", dungeon.texture)));
            }
            {
                var p = Panel(i++, "Retro Palette Dither", "Pixel snapping • 4-colour palettes • Bayer dithering",
                    "UVs snap to a low-res grid and each pixel maps to the nearest of four palette colours after a 4×4 Bayer ordered-dither offset, the way old handhelds faked gradients. A wipe compares it against the original.",
                    "Hover to drag the wipe, click to switch palette.");
                AddQuad(p, M("Shader2D/Retro Palette Dither", "RetroDither", m => m.SetTexture("_MainTex", sunset.texture)));
            }
            {
                var p = Panel(i++, "CRT Monitor", "Barrel distortion • scanlines • aperture grille • channel static",
                    "The screen is barrel-distorted, each colour channel is sampled with a small convergence error, then multiplied by scanlines and an RGB aperture grille. A rolling refresh bar, line wobble, vignette and glare sell the tube.",
                    "Click to change the channel.");
                AddQuad(p, M("Shader2D/CRT Monitor", "CrtMonitor", m => m.SetTexture("_MainTex", city.texture)));
            }
            {
                var p = Panel(i++, "Kaleidoscope", "Polar folding • Voronoi stained glass • domain warp",
                    "The angle is folded into one mirrored wedge, which is zoomed, rotated and filled with animated Voronoi glass over warped noise, so every wedge repeats the same pattern. Lead lines come from the cell border distance.",
                    "Move the pointer left and right to change the segment count.");
                AddQuad(p, M("Shader2D/Kaleidoscope", "Kaleidoscope"));
            }

            // ---------- Row 4 ----------
            {
                var p = Panel(i++, "Impact Flash", "Hit flash • chromatic split • radial cracks • shock ring",
                    "A click dumps a white flash that falls off from the impact point and splits the colour channels along the hit vector. Radial cracks are contours of polar fbm, kept only where a second noise says the fracture branched, and a shock ring races outward.",
                    "It strikes on its own. Click the blade to hit that spot. Hover to light the edge.");
                var r = AddSprite(p, sword, M("Shader2D/Sprite Impact", "ImpactFlash"), ContentSize * 0.96f);
                p.contentSize = new Vector2(r.bounds.size.x, r.bounds.size.y);
            }
            {
                var p = Panel(i++, "Creeping Frost", "Noise threshold • Voronoi facets • refractive frost",
                    "A threshold sweeps through fbm plus distance from an origin, so frost claims the sprite from that point and then thaws. Frozen pixels take a cold tint, Voronoi crystal facets and hairline borders, and the texture lookup is nudged so the ice refracts.",
                    "Hover to thaw a hole. Click to freeze from that spot.");
                var r = AddSprite(p, potion, M("Shader2D/Sprite Frost", "SpriteFrost"), ContentSize * 0.96f);
                p.contentSize = new Vector2(r.bounds.size.x, r.bounds.size.y);
            }
            {
                var p = Panel(i++, "Rain on Glass", "Spherical drop lenses • trails • dry-glass blur",
                    "Each grid cell may hold a drop: a spherical lens with a tapering trail, and the lens normal refracts the picture behind the glass. Dry glass is a five-tap blur; wet pixels stay sharp. A wipe clears a hole around the pointer.",
                    "Hover to wipe the glass. Click to throw a ripple.");
                AddQuad(p, M("Shader2D/Rain on Glass", "RainOnGlass", m => m.SetTexture("_MainTex", city.texture)));
            }
            {
                var p = Panel(i++, "Arcane Sigil", "Counter-rotating rings • hashed rune tablets • hexagram",
                    "Rings and tick marks spin in opposite directions. Eight rune tablets ride the outer ring; each one is a handful of bars and a dot whose layout is hashed, and the whole set swaps every few seconds. Two triangles chase each other into a hexagram while a beam tracks the pointer.",
                    "Hover to aim the beam. Click to flash the circle.");
                AddQuad(p, M("Shader2D/Arcane Sigil", "ArcaneSigil"));
            }
            {
                var p = Panel(i++, "Plasma Globe", "Pinned jagged filaments • fresnel glass • inner gas",
                    "Each arc is the distance to a noise-displaced line pinned at the electrode and at a point on the glass. One filament is dragged to the pointer, and a click yanks every arc there for a flash. The shell is a fresnel rim and a hard highlight over slow inner gas.",
                    "Hover to pull a filament. Click to flash the globe.");
                AddQuad(p, M("Shader2D/Plasma Globe", "PlasmaGlobe"));
            }
            {
                var p = Panel(i++, "Synthwave Horizon", "Banded sun • ridge silhouettes • perspective grid",
                    "The sun is a disc with horizontal cuts that thicken toward its base. Two fbm ridges sit on the horizon with neon rims. Below it, grid coordinates are divided by distance to the horizon so the lines converge, and they scroll toward the camera.",
                    "Hover to slide the sun. Click to send a pulse down the road.");
                AddQuad(p, M("Shader2D/Synthwave Grid", "SynthwaveGrid"));
            }

            // ---------- Row 5: techniques from 2D games ----------
            {
                var p = Panel(i++, "Gradient Map", "Luminance ramp • palette wipe • status recolor",
                    "The sprite is reduced to brightness and pushed through a colour ramp, the way action platformers recolor a character for a curse, a burn or a buff. A wipe swaps to the next ramp. Four ramps cycle, and a dark outline keeps the silhouette readable.",
                    "Click to jump to the next palette. Hover to flare the highlights.");
                var r = AddSprite(p, hero, M("Shader2D/Sprite Gradient Map", "GradientMap"), ContentSize * 0.96f);
                p.contentSize = new Vector2(r.bounds.size.x, r.bounds.size.y);
            }
            {
                var p = Panel(i++, "Dash Ghosts", "Lunge offset • squashed afterimages • tinted silhouettes",
                    "The sprite is pushed along an aim vector and squashed on that axis, and four earlier positions are drawn behind it as flat-coloured silhouettes. That is the readable dash used by precision platformers. It lunges on a loop.",
                    "Hover to aim the dash. Click to lunge that way.");
                var r = AddSprite(p, hero, M("Shader2D/Sprite Dash Ghost", "DashGhost"), ContentSize * 0.96f);
                p.contentSize = new Vector2(r.bounds.size.x, r.bounds.size.y);
            }
            {
                var p = Panel(i++, "Crescent Slash", "Sweeping arc • hot leading edge • three-hit combo",
                    "Each swing is a thick arc whose coverage comes from radius and wrapped angle. The leading edge stays white-hot and the trail cools to red. A click plays three alternating swings; otherwise one slow slash keeps turning.",
                    "Hover to aim. Click for a three-hit combo.");
                AddQuad(p, M("Shader2D/Crescent Slash", "CrescentSlash"));
            }
            {
                var p = Panel(i++, "Bullet Curtain", "Spiral volley • aimed stream • bomb clear",
                    "A spiral of shots orbits out of a core, and a second stream bends toward the pointer, which is drawn as the player's hitbox and graze ring. A click sends a bomb ring that erases every bullet it overtakes.",
                    "Hover to move. Click to bomb.");
                AddQuad(p, M("Shader2D/Danmaku", "Danmaku"));
            }
            {
                var p = Panel(i++, "Iris Wipe", "Circular mask • pixelated edge • two-scene swap",
                    "Two pictures trade places through a circle. The boundary is smooth, then crumbs into pixels right on the edge, which is how a lot of 2D games cut from one room to the next. The circle breathes open and shut.",
                    "Hover to place the iris. Click to punch it open.");
                AddQuad(p, M("Shader2D/Iris Wipe", "IrisWipe", m =>
                {
                    m.SetTexture("_MainTex", city.texture);
                    m.SetTexture("_NextTex", sunset.texture);
                }));
            }
            {
                var p = Panel(i++, "Spirit Glade", "Silhouette occlusion • ray-marched shafts • wisp",
                    "Tree canopies and a noisy ground are a signed distance. Shafts are angular bands, and seven steps toward the lamp throw away any light that hits solid scenery on the way. A wisp idles in the beam until a click plants it.",
                    "Hover to carry the lamp. Click to leave a wisp.");
                AddQuad(p, M("Shader2D/Spirit Glade", "SpiritGlade"));
            }

            // ---------- Camera, post FX, HUD ----------
            var camGo = new GameObject("Gallery Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.renderShadows = false;
            camData.stopNaN = true;
            var gallery = camGo.AddComponent<Shader2DGalleryCamera>();
            gallery.overviewBounds = OverviewBounds();
            gallery.focusDropFactor = 0.11f;

            var hud = new GameObject("Gallery HUD").AddComponent<Shader2DHUD>();
            hud.galleryCamera = gallery;

            var vol = new GameObject("Global Volume (Post FX)").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = BuildVolumeProfile();

            // ---------- Save ----------
            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Shader2DShowcase] Built " + ScenePath + " - press Play and click a panel.");
        }

        public static Rect OverviewBounds()
        {
            float w = (Columns - 1) * SpacingX + FrameSize;
            float h = (Rows - 1) * SpacingY + FrameSize;
            // Room for the captions under the bottom row and the title above the top row.
            float bottom = -h * 0.5f - 0.8f;
            float top = h * 0.5f + 1.5f;
            return new Rect(-w * 0.5f, bottom, w, top - bottom);
        }

        // ------------------------------------------------------------------ panels

        static Shader2DPanel Panel(int index, string title, string tech, string desc, string interaction)
        {
            var go = new GameObject($"Exhibit {index + 1:00} - {title}");
            go.transform.SetParent(s_Exhibits, false);
            go.transform.position = GridPosition(index);
            var p = go.AddComponent<Shader2DPanel>();
            p.order = index;
            p.title = title;
            p.technique = tech;
            p.description = desc;
            p.interaction = interaction;
            p.contentSize = new Vector2(ContentSize, ContentSize);

            var frame = Quad("Frame", go.transform, s_FrameMat, new Vector3(0f, 0f, 0.05f), new Vector2(FrameSize, FrameSize));
            var fr = frame.GetComponent<MeshRenderer>();
            fr.sortingOrder = 0;
            p.frameRenderer = fr;
            p.contentRenderers = new Renderer[0];
            return p;
        }

        static void AddContent(Shader2DPanel p, Renderer r)
        {
            var list = new List<Renderer>(p.contentRenderers) { r };
            p.contentRenderers = list.ToArray();
        }

        static Renderer AddQuad(Shader2DPanel p, Material mat)
        {
            var go = Quad("Content", p.transform, mat, Vector3.zero, new Vector2(ContentSize, ContentSize));
            var r = go.GetComponent<MeshRenderer>();
            r.sortingOrder = 1;
            AddContent(p, r);
            return r;
        }

        static Renderer AddSprite(Shader2DPanel p, Sprite sprite, Material mat, float height)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(p.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = mat;
            sr.sortingOrder = 1;
            float k = height / sprite.bounds.size.y;
            go.transform.localScale = new Vector3(k, k, 1f);
            AddContent(p, sr);
            return sr;
        }

        static GameObject Quad(string name, Transform parent, Material mat, Vector3 localPos, Vector2 size)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = s_Quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        // ------------------------------------------------------------------ assets

        static Sprite SaveSprite(string name, Canvas2D canvas, bool srgb = true, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            string path = $"{SpriteDir}/{name}.png";
            File.WriteAllBytes(path, canvas.EncodePNG());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = srgb;
            ti.wrapMode = wrap;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 1024;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteExtrude = 0;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Material M(string shaderName, string name, System.Action<Material> setup = null)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception($"[Shader2DShowcase] Shader '{shaderName}' not found - check the Console for shader compile errors.");
            var m = new Material(shader);
            setup?.Invoke(m);
            return SaveAsset(m, $"{MatDir}/{name}.mat");
        }

        static VolumeProfile BuildVolumeProfile()
        {
            string path = GenDir + "/Shader2DPostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            bloom.highQualityFiltering.Override(true);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.None);

            var color = profile.Add<ColorAdjustments>(true);
            color.contrast.Override(6f);
            color.saturation.Override(6f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);

            foreach (var c in profile.components)
                AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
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
