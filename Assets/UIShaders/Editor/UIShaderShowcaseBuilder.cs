using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UIShaders.EditorTools
{
    /// <summary>
    /// Builds a fake armory screen that shows every UI/Game shader the way a live game would:
    /// glass panels, a foil card, pill bars, a claim button, a ready frame, a cooldown.
    /// Menu: Tools &gt; UI Shaders &gt; Build Showcase
    /// </summary>
    public static partial class UIShaderShowcaseBuilder
    {
        const string Root = "Assets/UIShaders/Showcase";
        const string SpriteDir = Root + "/Sprites";
        const string MatDir = Root + "/Materials";
        public const string ScenePath = "Assets/Scenes/UIShaderShowcase.unity";

        static readonly Color Gold = new Color(1f, 0.86f, 0.45f);
        static readonly Color Ivory = new Color(0.96f, 0.94f, 0.90f);
        static readonly Color Muted = new Color(0.62f, 0.66f, 0.76f);
        static readonly Color Ink = new Color(0.18f, 0.09f, 0.03f);

        [MenuItem("Tools/UI Shaders/Build Showcase")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        public static void Build()
        {
            Folder(SpriteDir);
            Folder(MatDir);

            var white = SaveSprite("White", UIShaderArt.White());
            var sword = SaveSprite("Sword", UIShaderArt.Sword());
            var heart = SaveSprite("Heart", UIShaderArt.Heart());
            var bolt = SaveSprite("Bolt", UIShaderArt.Bolt());
            var shield = SaveSprite("Shield", UIShaderArt.Shield());
            var gem = SaveSprite("Gem", UIShaderArt.Gem());
            var chest = SaveSprite("Chest", UIShaderArt.Chest());
            var card = SaveSprite("Card", UIShaderArt.Card());
            var ring = SaveSprite("Ring", UIShaderArt.Ring());
            var banner = SaveSprite("Banner", UIShaderArt.Banner());

            var backdrop = Mat("UI/Game/Gradient", "Backdrop", m =>
            {
                m.SetFloat("_Mode", 0);
                SetColor(m, "_TopColor", new Color(0.11f, 0.08f, 0.20f, 1f));
                SetColor(m, "_BottomColor", new Color(0.025f, 0.02f, 0.05f, 1f));
                m.SetFloat("_Gloss", 0);
                m.SetFloat("_Shine", 0);
                m.SetFloat("_RoundRadius", 0);
                m.SetFloat("_Vignette", 0.72f);
                m.SetFloat("_Stars", 0.85f);
            });
            var panel = GlassPanelMat();
            var header = HeaderBarMat();
            var claim = Mat("UI/Game/Gradient", "ClaimButton", m =>
            {
                SetColor(m, "_TopColor", new Color(1f, 0.88f, 0.48f, 1f));
                SetColor(m, "_BottomColor", new Color(0.55f, 0.24f, 0.04f, 1f));
                m.SetFloat("_RoundRadius", 22);
                m.SetFloat("_Gloss", 0.85f);
                m.SetFloat("_Shine", 1.15f);
                m.SetFloat("_ShineWidth", 0.08f);
                m.SetFloat("_Border", 2f);
                SetColor(m, "_BorderColor", new Color(1f, 0.96f, 0.75f, 1f));
                m.SetFloat("_Vignette", 0);
                m.SetFloat("_Stars", 0);
            });
            var hp = Bar("Health", new Color(0.72f, 0.08f, 0.18f), new Color(1f, 0.45f, 0.42f), new Color(0.20f, 0.05f, 0.07f), 0.74f);
            var mp = Bar("Mana", new Color(0.10f, 0.32f, 0.85f), new Color(0.45f, 0.82f, 1f), new Color(0.04f, 0.07f, 0.16f), 0.42f);
            var xp = Bar("Experience", new Color(0.75f, 0.52f, 0.08f), new Color(1f, 0.92f, 0.55f), new Color(0.14f, 0.10f, 0.04f), 0.86f);
            var cool = Mat("UI/Game/Progress", "Cooldown", m =>
            {
                m.SetFloat("_FillMode", 2);
                m.SetFloat("_Fill", 0.63f);
                SetColor(m, "_TrackColor", new Color(0.07f, 0.08f, 0.12f, 1f));
                SetColor(m, "_EdgeColor", new Color(1.3f, 1.05f, 0.7f, 1f));
                m.SetFloat("_Edge", 2.2f);
                m.SetFloat("_Energy", 0);
                m.SetFloat("_RoundRadius", 0);
            });
            var glow = Mat("UI/Game/Glow", "LegendaryGlow", m =>
            {
                SetColor(m, "_GlowColor", new Color(1.2f, 0.72f, 0.22f, 1f));
                m.SetFloat("_Size", 16);
                m.SetFloat("_Intensity", 1.5f);
                m.SetFloat("_Pulse", 0.8f);
                SetColor(m, "_RimColor", new Color(1f, 0.95f, 0.8f, 1f));
                m.SetFloat("_Rim", 0.7f);
            });
            var ready = Mat("UI/Game/Flow Border", "ReadyFrame", m =>
            {
                SetColor(m, "_RimColor", new Color(1f, 0.84f, 0.35f, 1f));
                m.SetFloat("_RimSize", 12);
                m.SetFloat("_RimIntensity", 1.35f);
                SetColor(m, "_CometColor", new Color(1.5f, 1.2f, 0.7f, 1f));
                m.SetFloat("_Speed", 0.32f);
                m.SetFloat("_Comet", 1.7f);
                m.SetFloat("_Twin", 0.4f);
            });
            var rare = Mat("UI/Game/Sparkle", "RareSparkle", m =>
            {
                SetColor(m, "_SparkleColor", new Color(0.8f, 0.95f, 1.3f, 1f));
                m.SetFloat("_Intensity", 1.1f);
                m.SetFloat("_Density", 7);
                m.SetFloat("_Large", 0.9f);
            });
            var currency = Mat("UI/Game/Sparkle", "CurrencySparkle", m =>
            {
                SetColor(m, "_SparkleColor", new Color(1.4f, 1.2f, 0.7f, 1f));
                m.SetFloat("_Intensity", 1.4f);
                m.SetFloat("_Density", 8);
                m.SetFloat("_Large", 1.1f);
            });
            var foil = Mat("UI/Game/Holo Foil", "CardFoil", m =>
            {
                m.SetFloat("_Foil", 0.85f);
                m.SetFloat("_Scale", 1.8f);
                m.SetFloat("_Speed", 0.16f);
                m.SetFloat("_Glare", 0.85f);
                m.SetFloat("_Glitter", 1f);
                m.SetFloat("_Highlights", 0.6f);
            });
            var burn = Mat("UI/Game/Dissolve", "RewardDissolve", m =>
            {
                m.SetFloat("_Dissolve", 0.28f);
                m.SetFloat("_Scale", 6.5f);
                m.SetFloat("_Directional", 0.55f);
                m.SetFloat("_EdgeWidth", 0.07f);
                SetColor(m, "_EdgeColor", new Color(1.5f, 0.45f, 0.08f, 1f));
                m.SetFloat("_Embers", 1f);
            });
            var glitch = Mat("UI/Game/Glitch", "AlertGlitch", m =>
            {
                m.SetFloat("_Amount", 0.65f);
                m.SetFloat("_Rate", 8f);
                m.SetFloat("_Chroma", 0.018f);
                m.SetFloat("_Scan", 0.45f);
                m.SetFloat("_Flicker", 0.35f);
                SetColor(m, "_ScanColor", new Color(0.35f, 1.2f, 1.3f, 1f));
            });
            var shine = Mat("UI/Game/Shine", "BannerShine", m =>
            {
                m.SetFloat("_ShineIntensity", 0.75f);
                m.SetFloat("_ShineAngle", 24);
                m.SetFloat("_Gloss", 0.2f);
                m.SetFloat("_RoundRadius", 0);
            });

            var root = NewShowcaseScene(out var scene);
            Stretch(root, "Backdrop", white, backdrop);
            Header(root, white, header, "UI SHADERS", "The effects live games put on buttons, cards, bars and windows");

            // ----- loadout -----
            var left = Panel(root, "Loadout", white, panel, -610, "LOADOUT", "skills  ·  vitals");

            Icon(left, "Ready", sword, ready, new Vector2(-120, 175));
            Icon(left, "Legendary", heart, glow, new Vector2(120, 175));
            var coolIcon = Icon(left, "Cooldown", bolt, cool, new Vector2(-120, 0));
            Icon(left, "Rare", shield, rare, new Vector2(120, 0));
            Caption(left, "READY", -120, 78);
            Caption(left, "GLOW", 120, 78);
            Caption(left, "COOLDOWN", -120, -97);
            Caption(left, "SPARKLE", 120, -97);

            var health = BarImage(left, "HP", white, hp, new Vector2(28, -180), new Vector2(360, 40));
            var mana = BarImage(left, "MP", white, mp, new Vector2(28, -248), new Vector2(360, 40));
            var xpBar = BarImage(left, "XP", white, xp, new Vector2(28, -308), new Vector2(360, 16));
            Label(left, "HPLabel", "HP", 14, Muted, new Vector2(-196, -180), new Vector2(60, 28));
            Label(left, "MPLabel", "MP", 14, Muted, new Vector2(-196, -248), new Vector2(60, 28));
            Label(left, "XPLabel", "XP", 14, Muted, new Vector2(-196, -308), new Vector2(60, 28));

            Drive(health, "_Fill", UIShaderAnimate.Wave.PingPong, 0.22f, 0.18f, 0.96f);
            Drive(mana, "_Fill", UIShaderAnimate.Wave.PingPong, 0.15f, 0.12f, 0.88f);
            Drive(xpBar, "_Fill", UIShaderAnimate.Wave.PingPong, 0.08f, 0.35f, 1f);
            Drive(coolIcon, "_Fill", UIShaderAnimate.Wave.Saw, 0.16f, 1f, 0f);

            // ----- card -----
            MakeImage(root, "CardRing", ring, shine, new Vector2(0, 8), new Vector2(470, 690));
            MakeImage(root, "Card", card, foil, new Vector2(0, 8), new Vector2(400, 600));
            Label(root, "CardName", "AURORA BLADE", 20, Gold, new Vector2(0, -318), new Vector2(400, 28));
            Label(root, "CardRarity", "HOLO FOIL", 13, Muted, new Vector2(0, -344), new Vector2(400, 20), FontStyle.Italic);

            // ----- rewards -----
            var right = Panel(root, "Rewards", white, panel, 610, "REWARDS", "shop button  ·  reveal  ·  alert");

            MakeImage(right, "Claim", white, claim, new Vector2(0, 210), new Vector2(400, 96));
            Label(right, "ClaimText", "CLAIM", 32, Ink, new Vector2(0, 210), new Vector2(380, 48));

            var chestImg = MakeImage(right, "Chest", chest, burn, new Vector2(0, 40), new Vector2(210, 210));
            Caption(right, "DISSOLVE", 0, -78);
            Drive(chestImg, "_Dissolve", UIShaderAnimate.Wave.Saw, 0.18f, 0f, 1f);

            MakeImage(right, "Alert", banner, glitch, new Vector2(0, -155), new Vector2(430, 100));
            Caption(right, "GLITCH", 0, -218);

            MakeImage(right, "Gem", gem, currency, new Vector2(0, -300), new Vector2(108, 108));

            Footer(root);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("UI shader showcase built at " + ScenePath);
        }

        static Material GlassPanelMat()
        {
            return Mat("UI/Game/Rounded Panel", "GlassPanel", m =>
            {
                SetColor(m, "_TopColor", new Color(0.13f, 0.14f, 0.22f, 0.94f));
                SetColor(m, "_BottomColor", new Color(0.05f, 0.055f, 0.09f, 0.96f));
                m.SetFloat("_Radius", 26);
                m.SetFloat("_Inset", 34);
                m.SetFloat("_Border", 1.6f);
                SetColor(m, "_BorderColor", new Color(0.93f, 0.76f, 0.40f, 1f));
                m.SetFloat("_Highlight", 0.7f);
                m.SetFloat("_Shadow", 26);
                m.SetFloat("_ShadowAlpha", 0.55f);
            });
        }

        static Material HeaderBarMat()
        {
            return Mat("UI/Game/Gradient", "HeaderBar", m =>
            {
                SetColor(m, "_TopColor", new Color(0.22f, 0.16f, 0.10f, 0.95f));
                SetColor(m, "_BottomColor", new Color(0.08f, 0.06f, 0.10f, 0.92f));
                m.SetFloat("_RoundRadius", 18);
                m.SetFloat("_Gloss", 0.35f);
                m.SetFloat("_Shine", 0.45f);
                m.SetFloat("_Border", 1.5f);
                SetColor(m, "_BorderColor", new Color(0.95f, 0.80f, 0.42f, 1f));
                m.SetFloat("_Vignette", 0);
                m.SetFloat("_Stars", 0);
            });
        }

        // Empty scene with an orthographic URP camera and a 1920x1080 camera-space canvas.
        static Transform NewShowcaseScene(out UnityEngine.SceneManagement.Scene scene)
        {
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.016f, 0.04f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();
            if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
                camGo.AddComponent<UniversalAdditionalCameraData>();

            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            return canvasGo.transform;
        }

        static void Header(Transform root, Sprite white, Material header, string title, string subtitle)
        {
            MakeImage(root, "Header", white, header, new Vector2(0, 478), new Vector2(820, 78));
            Label(root, "Title", title, 40, Gold, new Vector2(0, 486), new Vector2(760, 48));
            Label(root, "Subtitle", subtitle, 16, Muted, new Vector2(0, 452), new Vector2(760, 24), FontStyle.Italic);
        }

        // A 560x800 glass panel; its content area is about ±246 x ±366 around the returned transform.
        static Transform Panel(Transform root, string name, Sprite white, Material panel, float x, string heading, string sub)
        {
            var t = MakeImage(root, name, white, panel, new Vector2(x, -16), new Vector2(560, 800)).transform;
            Label(t, "Heading", heading, 26, Gold, new Vector2(0, 332), new Vector2(440, 36));
            Label(t, "Sub", sub, 14, Muted, new Vector2(0, 300), new Vector2(440, 22), FontStyle.Italic);
            return t;
        }

        static void Footer(Transform root)
        {
            Label(root, "Footer", "UI/Game/*    ·    any Image    ·    Mask, Rect Mask 2D, CanvasGroup", 14, Muted, new Vector2(0, -500), new Vector2(1200, 24));
        }

        static Material Bar(string name, Color fill, Color hi, Color track, float amount)
        {
            return Mat("UI/Game/Progress", name, m =>
            {
                m.SetFloat("_FillMode", 0);
                m.SetFloat("_Fill", amount);
                SetColor(m, "_FillColor", fill);
                SetColor(m, "_FillColorB", hi);
                SetColor(m, "_TrackColor", track);
                SetColor(m, "_EdgeColor", new Color(1.2f, 0.95f, 0.9f, 1f));
                m.SetFloat("_RoundRadius", 14);
                m.SetFloat("_Energy", 0.35f);
                m.SetFloat("_Scroll", 1.2f);
            });
        }

        static void SetColor(Material m, string prop, Color c)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, c);
        }

        static Material Mat(string shaderName, string assetName, Action<Material> setup)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Shader not found: " + shaderName + ". Wait for compilation, then build again.");
            var path = MatDir + "/" + assetName + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Sprite SaveSprite(string name, Texture2D tex)
        {
            var path = SpriteDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.filterMode = FilterMode.Bilinear;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteExtrude = 0;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("Sprite import failed: " + path);
            return sprite;
        }

        static RectTransform Place(GameObject go, Transform parent, Vector2 pos, Vector2 size)
        {
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static UnityEngine.UI.Image MakeImage(Transform parent, string name, Sprite sprite, Material mat, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            Place(go, parent, pos, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.material = mat;
            img.color = Color.white;
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            return img;
        }

        static UnityEngine.UI.Image Stretch(Transform parent, string name, Sprite sprite, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.material = mat;
            img.raycastTarget = false;
            return img;
        }

        static UnityEngine.UI.Image Icon(Transform parent, string name, Sprite sprite, Material mat, Vector2 pos)
        {
            return MakeImage(parent, name, sprite, mat, pos, new Vector2(156, 156));
        }

        static UnityEngine.UI.Image BarImage(Transform parent, string name, Sprite sprite, Material mat, Vector2 pos, Vector2? size = null)
        {
            return MakeImage(parent, name, sprite, mat, pos, size ?? new Vector2(400, 42));
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, Vector2 pos, Vector2 rect, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject(name);
            Place(go, parent, pos, rect);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.55f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            return t;
        }

        static void Caption(Transform parent, string text, float x, float y)
        {
            Label(parent, text, text, 13, Muted, new Vector2(x, y), new Vector2(150, 20));
        }

        static void Drive(UnityEngine.UI.Image image, string property, UIShaderAnimate.Wave wave, float speed, float min, float max)
        {
            var a = image.gameObject.AddComponent<UIShaderAnimate>();
            a.property = property;
            a.wave = wave;
            a.speed = speed;
            a.min = min;
            a.max = max;
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
