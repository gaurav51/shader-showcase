using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace UIShaders.EditorTools
{
    /// <summary>
    /// Third showcase: the newer effects pack — ripple, neon, frost, warp, LED matrix,
    /// energy shield, confetti and brushed metal.
    /// Menu: Tools &gt; UI Shaders &gt; Build Showcase 3
    /// </summary>
    public static partial class UIShaderShowcaseBuilder
    {
        public const string Scene3Path = "Assets/Scenes/UIShaderShowcase3.unity";

        [MenuItem("Tools/UI Shaders/Build Showcase 3")]
        public static void Build3FromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build3();
        }

        public static void Build3()
        {
            Folder(SpriteDir);
            Folder(MatDir);

            var white = Existing("White", UIShaderArt.White);
            var sword = Existing("Sword", UIShaderArt.Sword);
            var gem = Existing("Gem", UIShaderArt.Gem);
            var shield = Existing("Shield", UIShaderArt.Shield);
            var boltPadded = Existing("BoltPadded", UIShaderArt.BoltPadded);
            var swordPadded = Existing("SwordPadded", UIShaderArt.SwordPadded);
            var heart = Existing("Heart", UIShaderArt.Heart);
            var banner = Existing("Banner", UIShaderArt.Banner);
            var vista = Existing("Vista", UIShaderArt.Vista);
            var nova = Existing("PortraitNova", () => UIShaderArt.Portrait(0));

            var backdrop = Mat("UI/Game/Gradient", "FxBackdrop", m =>
            {
                SetColor(m, "_TopColor", new Color(0.04f, 0.05f, 0.08f, 1f));
                SetColor(m, "_BottomColor", new Color(0.09f, 0.07f, 0.14f, 1f));
                m.SetFloat("_Mode", 0);
                m.SetFloat("_Shine", 0);
                m.SetFloat("_Vignette", 0.55f);
                m.SetFloat("_Stars", 0.35f);
            });

            var panel = Mat("UI/Game/Rounded Panel", "FxPanel", m =>
            {
                SetColor(m, "_TopColor", new Color(0.10f, 0.11f, 0.16f, 0.94f));
                SetColor(m, "_BottomColor", new Color(0.05f, 0.06f, 0.09f, 0.94f));
                SetColor(m, "_BorderColor", new Color(0.45f, 0.55f, 0.7f, 0.55f));
                m.SetFloat("_Radius", 22);
                m.SetFloat("_Border", 1.5f);
                m.SetFloat("_Shadow", 10);
                m.SetFloat("_ShadowAlpha", 0.5f);
                m.SetFloat("_Inset", 12);
            });

            var ripple = Mat("UI/Game/Ripple", "FxRipple", m =>
            {
                SetColor(m, "_RippleColor", new Color(1.5f, 1.6f, 1.9f, 1f));
                m.SetFloat("_Burst", 1);
                m.SetFloat("_Speed", 0.9f);
                m.SetFloat("_Rings", 3);
                m.SetFloat("_Thickness", 5);
                m.SetFloat("_MaxRadius", 140);
                m.SetFloat("_Fill", 0.18f);
                m.SetFloat("_RoundRadius", 18);
            });

            var neon = Mat("UI/Game/Neon", "FxNeon", m =>
            {
                SetColor(m, "_NeonColor", new Color(0.35f, 1.7f, 2.2f, 1f));
                SetColor(m, "_NeonColorB", new Color(0.2f, 0.55f, 1.5f, 1f));
                m.SetFloat("_Intensity", 1.35f);
                m.SetFloat("_Width", 2.4f);
                m.SetFloat("_Bloom", 16);
                m.SetFloat("_Fill", 0.2f);
                m.SetFloat("_Flicker", 0.4f);
                m.SetFloat("_Crawl", 1.1f);
                m.SetFloat("_Segments", 0);
            });

            var frost = Mat("UI/Game/Frost", "FxFrost", m =>
            {
                SetColor(m, "_Color", new Color(0.7f, 0.86f, 1f, 0.9f));
                SetColor(m, "_IceColor", new Color(0.65f, 0.88f, 1.25f, 1f));
                SetColor(m, "_RimColor", new Color(1.5f, 1.8f, 2.1f, 1f));
                m.SetFloat("_Blur", 3.5f);
                m.SetFloat("_Opacity", 0.78f);
                m.SetFloat("_Crystals", 0.65f);
                m.SetFloat("_CrystalScale", 14);
                m.SetFloat("_FrostAmount", 0.7f);
                m.SetFloat("_Rim", 20);
                m.SetFloat("_RoundRadius", 20);
                m.SetFloat("_Shimmer", 0.5f);
            });

            var warp = Mat("UI/Game/Warp", "FxWarp", m =>
            {
                m.SetFloat("_Amount", 0.85f);
                m.SetFloat("_Scale", 7);
                m.SetFloat("_Speed", 1.2f);
                m.SetFloat("_Strength", 16);
                m.SetFloat("_Mode", 0);
                m.SetFloat("_Chroma", 0.015f);
                SetColor(m, "_EdgeColor", new Color(0.45f, 1.5f, 1.9f, 1f));
                m.SetFloat("_Edge", 0.4f);
                m.SetFloat("_RoundRadius", 16);
            });

            var warpVortex = Mat("UI/Game/Warp", "FxWarpVortex", m =>
            {
                m.SetFloat("_Amount", 1f);
                m.SetFloat("_Scale", 5);
                m.SetFloat("_Speed", 0.9f);
                m.SetFloat("_Strength", 18);
                m.SetFloat("_Mode", 1);
                m.SetFloat("_Chroma", 0.02f);
                SetColor(m, "_EdgeColor", new Color(1.2f, 0.5f, 1.8f, 1f));
                m.SetFloat("_Edge", 0.5f);
                m.SetFloat("_RoundRadius", 16);
            });

            var dots = Mat("UI/Game/Dot Matrix", "FxDotMatrix", m =>
            {
                SetColor(m, "_OnColor", new Color(0.3f, 1.55f, 0.55f, 1f));
                SetColor(m, "_OffColor", new Color(0.02f, 0.06f, 0.03f, 1f));
                m.SetFloat("_Cell", 9);
                m.SetFloat("_Dot", 0.7f);
                m.SetFloat("_Threshold", 0.28f);
                m.SetFloat("_Glow", 0.7f);
                m.SetFloat("_Scan", 0.3f);
                m.SetFloat("_Flicker", 0.18f);
                m.SetFloat("_RoundRadius", 10);
            });

            var shieldMat = Mat("UI/Game/Energy Shield", "FxShield", m =>
            {
                SetColor(m, "_ShieldColor", new Color(0.35f, 1.55f, 1.9f, 1f));
                SetColor(m, "_HitColor", new Color(1.9f, 1.4f, 0.55f, 1f));
                m.SetFloat("_Intensity", 1.1f);
                m.SetFloat("_CellSize", 26);
                m.SetFloat("_Line", 0.1f);
                m.SetFloat("_Fill", 0.14f);
                m.SetFloat("_Pulse", 0.5f);
                m.SetFloat("_Hit", 0.55f);
                m.SetFloat("_HexMask", 0);
                m.SetFloat("_RoundRadius", 18);
            });

            var confetti = Mat("UI/Game/Confetti", "FxConfetti", m =>
            {
                SetColor(m, "_ColorA", new Color(1.7f, 0.35f, 0.4f, 1f));
                SetColor(m, "_ColorB", new Color(1.55f, 1.25f, 0.3f, 1f));
                SetColor(m, "_ColorC", new Color(0.4f, 1.35f, 0.7f, 1f));
                SetColor(m, "_ColorD", new Color(0.45f, 0.75f, 1.7f, 1f));
                m.SetFloat("_Amount", 1);
                m.SetFloat("_Count", 30);
                m.SetFloat("_Size", 7);
                m.SetFloat("_Speed", 0.8f);
                m.SetFloat("_Spin", 3.2f);
                m.SetFloat("_Seed", 11);
                m.SetFloat("_Backdrop", 0.08f);
            });

            var metal = Mat("UI/Game/Brushed Metal", "FxMetal", m =>
            {
                SetColor(m, "_MetalColor", new Color(0.62f, 0.65f, 0.7f, 1f));
                SetColor(m, "_MetalDark", new Color(0.2f, 0.21f, 0.24f, 1f));
                SetColor(m, "_SpecColor", new Color(1.7f, 1.75f, 1.85f, 1f));
                m.SetFloat("_Brush", 0.75f);
                m.SetFloat("_BrushScale", 160);
                m.SetFloat("_BrushAngle", 8);
                m.SetFloat("_Spec", 0.95f);
                m.SetFloat("_SpecWidth", 0.1f);
                m.SetFloat("_SpecSpeed", 0.32f);
                m.SetFloat("_Edge", 0.5f);
                m.SetFloat("_RoundRadius", 16);
                m.SetFloat("_Inset", 2);
            });

            var goldMetal = Mat("UI/Game/Brushed Metal", "FxGoldBadge", m =>
            {
                SetColor(m, "_MetalColor", new Color(0.95f, 0.78f, 0.35f, 1f));
                SetColor(m, "_MetalDark", new Color(0.35f, 0.22f, 0.08f, 1f));
                SetColor(m, "_SpecColor", new Color(1.8f, 1.5f, 0.9f, 1f));
                m.SetFloat("_Brush", 0.55f);
                m.SetFloat("_BrushScale", 110);
                m.SetFloat("_BrushAngle", 20);
                m.SetFloat("_Spec", 1.1f);
                m.SetFloat("_RoundRadius", 40);
                m.SetFloat("_Inset", 1);
            });

            // ----- scene -----
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.03f, 0.03f, 0.05f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
            }

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            var root = canvasGo.transform;
            Stretch(root, "Backdrop", white, backdrop);
            MakeImage(root, "Panel", white, panel, Vector2.zero, new Vector2(1480, 820));

            Label(root, "Title", "UI / GAME  ·  EFFECTS PACK", 34, Ivory, new Vector2(0, 360), new Vector2(900, 48));
            Label(root, "Sub", "Ripple · Neon · Frost · Warp · Dot Matrix · Energy Shield · Confetti · Brushed Metal", 16, Muted, new Vector2(0, 320), new Vector2(1200, 28), FontStyle.Normal);

            // Row 1
            var rippleTile = Tile(root, "Ripple", white, ripple, new Vector2(-480, 140), new Vector2(260, 180), "RIPPLE");
            rippleTile.color = new Color(0.12f, 0.18f, 0.32f, 1f);
            Tile(root, "Neon", boltPadded, neon, new Vector2(-160, 140), new Vector2(260, 180), "NEON");
            Tile(root, "Frost", vista, frost, new Vector2(160, 140), new Vector2(260, 180), "FROST");
            Tile(root, "Metal", white, metal, new Vector2(480, 140), new Vector2(260, 180), "BRUSHED METAL");
            MakeImage(root, "GoldBadge", gem, goldMetal, new Vector2(480, 140), new Vector2(88, 88));

            // Row 2
            Tile(root, "WarpHeat", vista, warp, new Vector2(-480, -80), new Vector2(260, 180), "WARP · HEAT");
            Tile(root, "WarpVortex", vista, warpVortex, new Vector2(-160, -80), new Vector2(260, 180), "WARP · VORTEX");
            Tile(root, "Shield", nova, null, new Vector2(160, -80), new Vector2(260, 180), "ENERGY SHIELD");
            var shieldOverlay = MakeImage(root, "ShieldOverlay", white, shieldMat, new Vector2(160, -80), new Vector2(260, 180));
            shieldOverlay.color = new Color(1f, 1f, 1f, 1f);
            Tile(root, "Dots", banner, dots, new Vector2(480, -80), new Vector2(260, 180), "DOT MATRIX");

            // Row 3 — full width celebration strip
            MakeImage(root, "ConfettiPanel", white, panel, new Vector2(0, -300), new Vector2(1320, 160));
            MakeImage(root, "Confetti", white, confetti, new Vector2(0, -300), new Vector2(1280, 150));
            MakeImage(root, "RewardIcon", swordPadded, null, new Vector2(0, -300), new Vector2(96, 96));
            Caption(root, "CONFETTI", 0, -390);

            var rippleImg = FindImage(root, "Ripple");
            if (rippleImg != null) Drive(rippleImg, "_Burst", UIShaderAnimate.Wave.PingPong, 0.35f, 0.4f, 1f);
            Drive(shieldOverlay, "_Hit", UIShaderAnimate.Wave.Saw, 0.35f, 0f, 1f);
            var warpHeat = FindImage(root, "WarpHeat");
            if (warpHeat != null) Drive(warpHeat, "_Amount", UIShaderAnimate.Wave.PingPong, 0.2f, 0.25f, 0.7f);
            var warpV = FindImage(root, "WarpVortex");
            if (warpV != null) Drive(warpV, "_Amount", UIShaderAnimate.Wave.PingPong, 0.15f, 0.35f, 0.85f);

            Label(root, "Footer3", "Tools ▸ UI Shaders ▸ Build Showcase 3    ·    UI/Game/*", 13, Muted, new Vector2(0, -430), new Vector2(900, 22), FontStyle.Normal);

            EditorSceneManager.SaveScene(scene, Scene3Path);
            AssetDatabase.SaveAssets();
            Debug.Log("UI shader showcase 3 built at " + Scene3Path);
        }

        static UnityEngine.UI.Image Tile(Transform parent, string name, Sprite sprite, Material mat, Vector2 pos, Vector2 size, string caption)
        {
            var img = MakeImage(parent, name, sprite, mat, pos, size);
            Caption(parent, caption, pos.x, pos.y - size.y * 0.5f - 22f);
            return img;
        }

        static UnityEngine.UI.Image FindImage(Transform root, string name)
        {
            var t = root.Find(name);
            return t != null ? t.GetComponent<UnityEngine.UI.Image>() : null;
        }
    }
}
