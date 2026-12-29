using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UIShaders.EditorTools
{
    /// <summary>
    /// Second showcase: a fake combat HUD and squad/shop screen for the newer UI/Game shaders —
    /// minimap, ultimate ring, segmented health with chip damage, loot rays, sticker outlines,
    /// portraits, item states, potions, transitions and the damage overlay, driven by a demo fight.
    /// Menu: Tools &gt; UI Shaders &gt; Build Showcase 2
    /// </summary>
    public static partial class UIShaderShowcaseBuilder
    {
        public const string Scene2Path = "Assets/Scenes/UIShaderShowcase2.unity";

        [MenuItem("Tools/UI Shaders/Build Showcase 2")]
        public static void Build2FromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build2();
        }

        public static void Build2()
        {
            Folder(SpriteDir);
            Folder(MatDir);

            var white = Existing("White", UIShaderArt.White);
            var sword = Existing("Sword", UIShaderArt.Sword);
            var heart = Existing("Heart", UIShaderArt.Heart);
            var shield = Existing("Shield", UIShaderArt.Shield);
            var gem = Existing("Gem", UIShaderArt.Gem);
            var chest = Existing("Chest", UIShaderArt.Chest);
            var boltPadded = SaveSprite("BoltPadded", UIShaderArt.BoltPadded());
            var swordPadded = SaveSprite("SwordPadded", UIShaderArt.SwordPadded());
            var map = SaveSprite("Map", UIShaderArt.Map());
            var flask = SaveSprite("Flask", UIShaderArt.Flask());
            var lockIcon = SaveSprite("Lock", UIShaderArt.Lock());
            var vista = SaveSprite("Vista", UIShaderArt.Vista());
            var nova = SaveSprite("PortraitNova", UIShaderArt.Portrait(0));
            var rhino = SaveSprite("PortraitRhino", UIShaderArt.Portrait(1));
            var vex = SaveSprite("PortraitVex", UIShaderArt.Portrait(2));

            var panel = GlassPanelMat();
            var header = HeaderBarMat();
            var backdrop = Mat("UI/Game/Pattern", "HexBackdrop", m =>
            {
                m.SetFloat("_Pattern", 4);
                SetColor(m, "_ColorA", new Color(0.05f, 0.04f, 0.10f, 1f));
                SetColor(m, "_ColorB", new Color(0.14f, 0.11f, 0.26f, 1f));
                m.SetFloat("_Scale", 58);
                m.SetFloat("_Angle", 0);
                m.SetFloat("_Thickness", 0.25f);
                m.SetFloat("_Softness", 1.2f);
                m.SetFloat("_ScrollX", 0.02f);
                m.SetFloat("_ScrollY", 0.035f);
                m.SetFloat("_Wave", 0);
                m.SetFloat("_Pulse", 0);
                m.SetFloat("_Twinkle", 0.7f);
                m.SetFloat("_FadeMode", 1);
                m.SetFloat("_Fade", 0.8f);
                SetColor(m, "_FadeColor", new Color(0.015f, 0.012f, 0.03f, 1f));
            });

            // ----- combat HUD -----
            var radar = Mat("UI/Game/Radar", "Minimap", m =>
            {
                m.SetFloat("_MapBrightness", 0.9f);
                m.SetFloat("_MapTint", 0.45f);
                m.SetFloat("_Zoom", 1.25f);
                m.SetFloat("_Rotation", 0);
                SetColor(m, "_RadarColor", new Color(0.3f, 1.25f, 0.95f, 1f));
                m.SetFloat("_Rings", 3);
                m.SetFloat("_Grid", 0.45f);
                m.SetFloat("_SweepSpeed", 0.28f);
                m.SetFloat("_SweepTrail", 0.22f);
                m.SetFloat("_Sweep", 0.9f);
                SetColor(m, "_BlipColor", new Color(1.7f, 0.4f, 0.32f, 1f));
                m.SetFloat("_Blips", 6);
                m.SetFloat("_BlipSize", 4);
                m.SetFloat("_Seed", 3);
                m.SetFloat("_Border", 4);
                SetColor(m, "_BorderColor", new Color(0.85f, 0.95f, 1f, 1f));
                m.SetFloat("_Ticks", 0.8f);
                m.SetFloat("_Player", 1);
            });
            var objective = Ping("ObjectivePing", 1, new Color(1.5f, 1.05f, 0.3f, 1f), new Color(1.7f, 1.3f, 0.5f, 1f), 2, 0.6f, 2.5f, 0.25f, 0.2f);
            var danger = Ping("DangerPing", 0, new Color(1.6f, 0.3f, 0.25f, 1f), new Color(1.8f, 0.5f, 0.4f, 1f), 3, 0.55f, 3f, 0.15f, 0.14f);
            var ult = Ring("UltRing", 0, 0.8f, 0.13f, 0, new Color(1.4f, 0.55f, 0.12f, 1f), new Color(1.6f, 1.2f, 0.4f, 1f), new Color(1.4f, 0.7f, 0.2f, 1f), 1.1f);
            var revive = Ring("ReviveRing", 0, 0.84f, 0.14f, 12, new Color(0.35f, 1.3f, 0.6f, 1f), new Color(0.8f, 1.6f, 0.9f, 1f), new Color(0.3f, 1.3f, 0.6f, 1f), 0f);
            var spinner = Ring("Spinner", 1, 0.7f, 0.16f, 0, new Color(0.3f, 0.8f, 1.4f, 1f), new Color(1.1f, 0.45f, 1.6f, 1f), new Color(0.35f, 0.75f, 1.6f, 1f), 0.8f);
            var aura = Mat("UI/Game/Aura", "UltAura", m =>
            {
                SetColor(m, "_AuraColor", new Color(2.2f, 1.1f, 0.3f, 1f));
                SetColor(m, "_AuraColorB", new Color(1.3f, 0.22f, 0.05f, 1f));
                m.SetFloat("_Intensity", 1f);
                m.SetFloat("_Size", 16);
                m.SetFloat("_Rise", 0.7f);
                m.SetFloat("_Speed", 1.4f);
                m.SetFloat("_Scale", 7);
                m.SetFloat("_Turbulence", 0.6f);
                m.SetFloat("_Rim", 0.6f);
            });
            var shieldBar = Segments("ShieldBar", 4, 4, new Color(0.45f, 0.8f, 1f, 1f), new Color(0.08f, 0.3f, 0.75f, 1f),
                new Color(1.4f, 1.4f, 1.6f, 1f), new Color(0.5f, 1.1f, 1.6f, 1f), 0f);
            var healthBar = Segments("HealthBar", 10, 3, new Color(0.4f, 1f, 0.55f, 1f), new Color(0.05f, 0.5f, 0.25f, 1f),
                new Color(1.5f, 1.25f, 0.95f, 1f), new Color(0.55f, 1.5f, 0.85f, 1f), 0.3f);

            // ----- loot -----
            var rays = Mat("UI/Game/Sunburst", "LootRays", m =>
            {
                SetColor(m, "_RayColor", new Color(1.5f, 1.05f, 0.4f, 1f));
                m.SetFloat("_Rays", 14);
                m.SetFloat("_Width", 0.4f);
                m.SetFloat("_Softness", 0.3f);
                m.SetFloat("_Speed", 0.03f);
                m.SetFloat("_Twist", 0);
                SetColor(m, "_RayColorB", new Color(1.2f, 0.55f, 0.18f, 1f));
                m.SetFloat("_Counter", 0.5f);
                SetColor(m, "_GlowColor", new Color(1.7f, 1.3f, 0.75f, 1f));
                m.SetFloat("_Glow", 0.3f);
                m.SetFloat("_Falloff", 1.3f);
                m.SetFloat("_Pulse", 0.25f);
                m.SetFloat("_Sparkles", 0.8f);
                m.SetFloat("_Additive", 1f);
            });
            var lootOutline = Outline("LootOutline", new Color(1f, 0.95f, 0.8f, 1f), 6f, new Color(0.05f, 0.02f, 0f, 0.6f), 3f, -7f, 3f);
            var sticker = Outline("ItemSticker", Color.white, 4.5f, new Color(0f, 0f, 0f, 0.55f), 2.5f, -5f, 1.5f);

            // ----- squad & shop -----
            var online = Avatar("AvatarOnline", 0, 0.84f, new Color(1f, 0.88f, 0.5f, 1f), new Color(0.7f, 0.42f, 0.12f, 1f), 0f, 1f);
            var speaking = Avatar("AvatarSpeaking", 2, 0.8f, new Color(0.6f, 1f, 0.85f, 1f), new Color(0.1f, 0.5f, 0.4f, 1f), 1.2f, 0f);
            var badge = Avatar("AvatarBadge", 1, 0.82f, new Color(0.85f, 0.7f, 1f, 1f), new Color(0.35f, 0.15f, 0.6f, 1f), 0f, 0f);
            var badgePing = Ping("BadgePing", 0, new Color(1.6f, 0.35f, 0.3f, 1f), new Color(1.3f, 0.2f, 0.18f, 1f), 1, 0.8f, 2f, 0.4f, 0.36f);
            var tile = Mat("UI/Game/Rounded Panel", "ItemTile", m =>
            {
                SetColor(m, "_TopColor", new Color(0.17f, 0.17f, 0.27f, 1f));
                SetColor(m, "_BottomColor", new Color(0.08f, 0.08f, 0.13f, 1f));
                m.SetFloat("_Radius", 14);
                m.SetFloat("_Inset", 8);
                m.SetFloat("_Border", 1.2f);
                SetColor(m, "_BorderColor", new Color(0.55f, 0.58f, 0.75f, 0.9f));
                m.SetFloat("_Highlight", 0.5f);
                m.SetFloat("_Shadow", 8);
                m.SetFloat("_ShadowAlpha", 0.5f);
            });
            var variant = ColorState("StateVariant", m => m.SetFloat("_Saturation", 1.15f));
            var locked = ColorState("StateLocked", m => m.SetFloat("_Locked", 1f));
            var mystery = ColorState("StateMystery", m => m.SetFloat("_Silhouette", 1f));
            var flash = ColorState("StateFlash", m => m.SetFloat("_Flash", 0.5f));
            var potionRed = Potion("PotionHealth", new Color(0.95f, 0.15f, 0.3f, 1f), new Color(0.32f, 0.02f, 0.1f, 1f), new Color(1.6f, 0.8f, 0.9f, 1f));
            var potionBlue = Potion("PotionMana", new Color(0.2f, 0.5f, 1f, 1f), new Color(0.03f, 0.08f, 0.35f, 1f), new Color(0.8f, 1.2f, 1.7f, 1f));
            var potionGreen = Potion("PotionStamina", new Color(0.4f, 0.95f, 0.3f, 1f), new Color(0.05f, 0.3f, 0.08f, 1f), new Color(1f, 1.6f, 0.8f, 1f));
            var wipeTiles = Wipe("WipeDiamonds", 0, 22, -30, new Color(1.2f, 0.8f, 1.6f, 1f), 2.5f);
            var wipeBurn = Wipe("WipeBurn", 4, 64, 0, new Color(1.8f, 0.8f, 0.25f, 1f), 4f);

            var damage = Mat("UI/Game/Screen Damage", "DamageOverlay", m =>
            {
                m.SetFloat("_Style", 0);
                m.SetFloat("_Intensity", 0);
                m.SetFloat("_Hit", 0);
                SetColor(m, "_EdgeColor", new Color(0.6f, 0f, 0.03f, 1f));
                SetColor(m, "_DeepColor", new Color(0.14f, 0f, 0.01f, 1f));
                m.SetFloat("_Size", 0.6f);
                m.SetFloat("_Softness", 0.45f);
                m.SetFloat("_Detail", 0.7f);
                m.SetFloat("_Scale", 4);
                m.SetFloat("_Beat", 0.6f);
                m.SetFloat("_BeatRate", 1.1f);
                m.SetFloat("_DirAngle", 0);
                m.SetFloat("_DirAmount", 0);
            });

            var root = NewShowcaseScene(out var scene);
            Stretch(root, "Backdrop", white, backdrop);
            Header(root, white, header, "UI SHADERS  II", "HUD meters, loot bursts, portraits, item states and screen effects");

            // ----- combat HUD -----
            var hud = Panel(root, "CombatHud", white, panel, -610, "COMBAT HUD", "minimap  ·  ultimate  ·  shield & health");
            MakeImage(hud, "Minimap", map, radar, new Vector2(-105, 158), new Vector2(250, 250));
            MakeImage(hud, "Objective", white, objective, new Vector2(-58, 214), new Vector2(46, 46));
            var ultRing = MakeImage(hud, "UltRing", white, ult, new Vector2(125, 158), new Vector2(200, 200));
            // The bolt sits low in its padded sprite to leave room for the flames.
            var ultIcon = MakeImage(hud, "UltIcon", boltPadded, aura, new Vector2(125, 175), new Vector2(170, 170));
            Caption(hud, "MINIMAP", -105, 18);
            Caption(hud, "ULTIMATE", 125, 18);

            MakeImage(hud, "ShieldIcon", shield, null, new Vector2(-212, -52), new Vector2(34, 34));
            var shieldImg = MakeImage(hud, "Shield", white, shieldBar, new Vector2(22, -52), new Vector2(400, 20));
            MakeImage(hud, "HealthIcon", heart, null, new Vector2(-212, -88), new Vector2(38, 38));
            var healthImg = MakeImage(hud, "Health", white, healthBar, new Vector2(22, -88), new Vector2(400, 30));
            Caption(hud, "SEGMENTED BAR  ·  CHIP DAMAGE", 0, -124);
            var shieldTrail = shieldImg.gameObject.AddComponent<UIBarTrail>();
            var healthTrail = healthImg.gameObject.AddComponent<UIBarTrail>();

            var reviveImg = MakeImage(hud, "Revive", white, revive, new Vector2(-160, -238), new Vector2(130, 130));
            MakeImage(hud, "ReviveIcon", heart, null, new Vector2(-160, -238), new Vector2(62, 62));
            Drive(reviveImg, "_Fill", UIShaderAnimate.Wave.Saw, 0.3f, 0f, 1f);
            MakeImage(hud, "Spinner", white, spinner, new Vector2(0, -238), new Vector2(130, 130));
            MakeImage(hud, "Danger", white, danger, new Vector2(160, -238), new Vector2(130, 130));
            Caption(hud, "REVIVE", -160, -318);
            Caption(hud, "LOADING", 0, -318);
            Caption(hud, "PING", 160, -318);

            // ----- loot -----
            MakeImage(root, "Rays", white, rays, new Vector2(0, 70), new Vector2(660, 660));
            MakeImage(root, "Loot", chest, lootOutline, new Vector2(0, 84), new Vector2(300, 300));
            Label(root, "LootTitle", "LEGENDARY DROP", 30, Gold, new Vector2(0, -112), new Vector2(500, 40));
            Label(root, "LootSub", "sunburst  ·  outline", 14, Muted, new Vector2(0, -142), new Vector2(400, 22), FontStyle.Italic);
            MakeImage(root, "StickerSword", swordPadded, sticker, new Vector2(-140, -250), new Vector2(120, 120));
            MakeImage(root, "StickerGem", gem, sticker, new Vector2(0, -250), new Vector2(120, 120));
            MakeImage(root, "StickerHeart", heart, sticker, new Vector2(140, -250), new Vector2(120, 120));
            Caption(root, "STICKER OUTLINE", 0, -330);

            // ----- squad & shop -----
            var squad = Panel(root, "SquadShop", white, panel, 610, "SQUAD & SHOP", "portraits  ·  item states  ·  potions  ·  transitions");
            MakeImage(squad, "Nova", nova, online, new Vector2(-150, 214), new Vector2(124, 124));
            MakeImage(squad, "Vex", vex, speaking, new Vector2(0, 214), new Vector2(124, 124));
            MakeImage(squad, "Rhino", rhino, badge, new Vector2(150, 214), new Vector2(124, 124));
            MakeImage(squad, "Badge", white, badgePing, new Vector2(194, 258), new Vector2(40, 40));
            Caption(squad, "ONLINE", -150, 140);
            Caption(squad, "SPEAKING", 0, 140);
            Caption(squad, "NEW", 150, 140);

            float[] tx = { -168, -56, 56, 168 };
            string[] states = { "VARIANT", "LOCKED", "MYSTERY", "FLASH" };
            Sprite[] items = { gem, sword, chest, shield };
            Material[] stateMats = { variant, locked, mystery, flash };
            var icons = new UnityEngine.UI.Image[4];
            for (int i = 0; i < 4; i++)
            {
                MakeImage(squad, states[i] + "Tile", white, tile, new Vector2(tx[i], 52), new Vector2(104, 104));
                icons[i] = MakeImage(squad, states[i] + "Item", items[i], stateMats[i], new Vector2(tx[i], 52), new Vector2(84, 84));
                Caption(squad, states[i], tx[i], -12);
            }
            MakeImage(squad, "LockBadge", lockIcon, null, new Vector2(tx[1] + 28, 26), new Vector2(40, 40));
            Drive(icons[0], "_Hue", UIShaderAnimate.Wave.Saw, 0.2f, -180f, 180f);
            Drive(icons[3], "_Flash", UIShaderAnimate.Wave.Saw, 0.8f, 1f, 0f);

            var red = MakeImage(squad, "HealthPotion", flask, potionRed, new Vector2(-150, -98), new Vector2(112, 112));
            var blue = MakeImage(squad, "ManaPotion", flask, potionBlue, new Vector2(0, -98), new Vector2(112, 112));
            var green = MakeImage(squad, "StaminaPotion", flask, potionGreen, new Vector2(150, -98), new Vector2(112, 112));
            Drive(red, "_Fill", UIShaderAnimate.Wave.PingPong, 0.12f, 0.15f, 1f);
            Drive(blue, "_Fill", UIShaderAnimate.Wave.PingPong, 0.09f, 0.3f, 0.95f);
            Drive(green, "_Fill", UIShaderAnimate.Wave.PingPong, 0.15f, 0.05f, 0.9f);
            Caption(squad, "LIQUID FILL", 0, -166);

            var navy = new Color(0.06f, 0.05f, 0.12f, 1f);
            MakeImage(squad, "VistaA", vista, null, new Vector2(-104, -262), new Vector2(192, 96));
            var wipeA = MakeImage(squad, "WipeA", white, wipeTiles, new Vector2(-104, -262), new Vector2(192, 96));
            MakeImage(squad, "VistaB", vista, null, new Vector2(104, -262), new Vector2(192, 96));
            var wipeB = MakeImage(squad, "WipeB", white, wipeBurn, new Vector2(104, -262), new Vector2(192, 96));
            wipeA.color = navy;
            wipeB.color = navy;
            Drive(wipeA, "_Progress", UIShaderAnimate.Wave.PingPong, 0.3f, 0f, 1f);
            Drive(wipeB, "_Progress", UIShaderAnimate.Wave.PingPong, 0.22f, 0f, 1f);
            Caption(squad, "TRANSITION", 0, -330);

            Footer(root);

            var overlay = Stretch(root, "DamageOverlay", white, damage);
            var demo = new GameObject("HUD Demo").AddComponent<UIShowcaseHudDemo>();
            demo.health = healthTrail;
            demo.shield = shieldTrail;
            demo.damageOverlay = overlay;
            demo.ultRing = ultRing;
            demo.ultIcon = ultIcon;

            EditorSceneManager.SaveScene(scene, Scene2Path);
            AssetDatabase.SaveAssets();
            Debug.Log("UI shader showcase 2 built at " + Scene2Path);
        }

        // Reuses a sprite the first showcase already saved, so its PNG is not rewritten.
        static Sprite Existing(string name, Func<Texture2D> paint)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/" + name + ".png");
            return sprite != null ? sprite : SaveSprite(name, paint());
        }

        static Material Ping(string name, int shape, Color ring, Color core, int rings, float speed, float thickness, float start, float coreSize)
        {
            return Mat("UI/Game/Ping", name, m =>
            {
                m.SetFloat("_Shape", shape);
                SetColor(m, "_PingColor", ring);
                m.SetFloat("_Rings", rings);
                m.SetFloat("_Speed", speed);
                m.SetFloat("_Thickness", thickness);
                m.SetFloat("_Fill", 0.25f);
                m.SetFloat("_Start", start);
                m.SetFloat("_Core", coreSize);
                SetColor(m, "_CoreColor", core);
                m.SetFloat("_CoreBeat", 0.4f);
            });
        }

        static Material Ring(string name, int mode, float radius, float thickness, int segments, Color a, Color b, Color glow, float head)
        {
            return Mat("UI/Game/Ring Progress", name, m =>
            {
                m.SetFloat("_Mode", mode);
                m.SetFloat("_Fill", 0.7f);
                m.SetFloat("_Radius", radius);
                m.SetFloat("_Thickness", thickness);
                m.SetFloat("_StartAngle", 0);
                m.SetFloat("_CounterClockwise", 0);
                m.SetFloat("_RoundCaps", 1);
                m.SetFloat("_Segments", segments);
                m.SetFloat("_Gap", 4);
                SetColor(m, "_ColorA", a);
                SetColor(m, "_ColorB", b);
                SetColor(m, "_TrackColor", new Color(0.05f, 0.05f, 0.09f, 0.8f));
                SetColor(m, "_GlowColor", glow);
                m.SetFloat("_Glow", 0.55f);
                m.SetFloat("_GlowSize", 9);
                m.SetFloat("_Head", head);
                m.SetFloat("_ReadyPulse", 0.8f);
                m.SetFloat("_SpinSpeed", 1.1f);
                m.SetFloat("_SpinLength", 0.7f);
            });
        }

        static Material Segments(string name, int count, float gap, Color fill, Color shade, Color trail, Color heal, float low)
        {
            return Mat("UI/Game/Segmented Bar", name, m =>
            {
                m.SetFloat("_Fill", 1f);
                m.SetFloat("_Trail", 1f);
                m.SetFloat("_Flip", 0);
                m.SetFloat("_Segments", count);
                m.SetFloat("_Gap", gap);
                m.SetFloat("_Skew", 10);
                m.SetFloat("_Outline", 1.5f);
                SetColor(m, "_OutlineColor", new Color(0f, 0f, 0f, 0.7f));
                SetColor(m, "_FillColor", fill);
                SetColor(m, "_FillShade", shade);
                SetColor(m, "_TrackColor", new Color(0.04f, 0.05f, 0.08f, 0.85f));
                SetColor(m, "_TrailColor", trail);
                SetColor(m, "_HealColor", heal);
                m.SetFloat("_LowThreshold", low);
                m.SetFloat("_LowPulse", 0.6f);
                m.SetFloat("_Bevel", 0.6f);
                m.SetFloat("_Sheen", 0.3f);
            });
        }

        static Material Outline(string name, Color outline, float width, Color shadow, float sx, float sy, float blur)
        {
            return Mat("UI/Game/Outline", name, m =>
            {
                SetColor(m, "_OutlineColor", outline);
                m.SetFloat("_OutlineWidth", width);
                SetColor(m, "_ShadowColor", shadow);
                m.SetFloat("_ShadowX", sx);
                m.SetFloat("_ShadowY", sy);
                m.SetFloat("_ShadowBlur", blur);
                m.SetFloat("_Bevel", 0.35f);
                m.SetFloat("_BevelSize", 2.5f);
            });
        }

        static Material Avatar(string name, int shape, float size, Color border, Color borderB, float glow, float dot)
        {
            return Mat("UI/Game/Shape Mask", name, m =>
            {
                m.SetFloat("_Shape", shape);
                m.SetFloat("_Size", size);
                m.SetFloat("_Corner", 0.28f);
                m.SetFloat("_Rotation", 0);
                m.SetFloat("_Zoom", 1.1f);
                m.SetFloat("_OffsetX", 0);
                m.SetFloat("_OffsetY", 0.02f);
                m.SetFloat("_Border", 4);
                SetColor(m, "_BorderColor", border);
                SetColor(m, "_BorderColorB", borderB);
                m.SetFloat("_InnerShadow", 10);
                m.SetFloat("_InnerShadowAlpha", 0.45f);
                SetColor(m, "_GlowColor", new Color(0.35f, 1.4f, 0.8f, 1f));
                m.SetFloat("_Glow", glow);
                m.SetFloat("_GlowSize", 9);
                m.SetFloat("_GlowPulse", 0.7f);
                m.SetFloat("_Dot", dot);
                SetColor(m, "_DotColor", new Color(0.25f, 0.95f, 0.4f, 1f));
                m.SetFloat("_DotSize", 0.16f);
                m.SetFloat("_DotAngle", 135);
            });
        }

        static Material ColorState(string name, Action<Material> setup)
        {
            return Mat("UI/Game/Color Adjust", name, m =>
            {
                m.SetFloat("_Hue", 0);
                m.SetFloat("_Saturation", 1);
                m.SetFloat("_Brightness", 1);
                m.SetFloat("_Contrast", 1);
                m.SetFloat("_Locked", 0);
                m.SetFloat("_Silhouette", 0);
                m.SetFloat("_Flash", 0);
                setup(m);
            });
        }

        static Material Potion(string name, Color liquid, Color deep, Color surface)
        {
            return Mat("UI/Game/Liquid Fill", name, m =>
            {
                m.SetFloat("_Fill", 0.6f);
                m.SetFloat("_FillMin", 0.1f);
                m.SetFloat("_FillMax", 0.74f);
                SetColor(m, "_LiquidColor", liquid);
                SetColor(m, "_LiquidDeep", deep);
                SetColor(m, "_SurfaceColor", surface);
                m.SetFloat("_Detail", 0.6f);
                SetColor(m, "_EmptyTint", new Color(0.5f, 0.55f, 0.65f, 1f));
                m.SetFloat("_WaveHeight", 3.5f);
                m.SetFloat("_WaveLength", 60);
                m.SetFloat("_WaveSpeed", 2.2f);
                m.SetFloat("_Slosh", 0);
                m.SetFloat("_Bubbles", 0.9f);
            });
        }

        static Material Wipe(string name, int style, float cells, float angle, Color edge, float edgeWidth)
        {
            return Mat("UI/Game/Transition", name, m =>
            {
                m.SetFloat("_Progress", 0.5f);
                m.SetFloat("_Style", style);
                m.SetFloat("_Cells", cells);
                m.SetFloat("_Angle", angle);
                m.SetFloat("_Spread", 0.8f);
                m.SetFloat("_Softness", 1.2f);
                m.SetFloat("_Invert", 0);
                SetColor(m, "_EdgeColor", edge);
                m.SetFloat("_EdgeWidth", edgeWidth);
            });
        }
    }
}
