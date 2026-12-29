using UnityEditor;
using UnityEngine;

namespace UIShaders.EditorTools
{
    /// <summary>Inspector for the UI/Game pack. Hides stencil bookkeeping and says how to use each shader.</summary>
    public class UIGameShaderGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            var mat = materialEditor.target as Material;
            string shader = mat != null ? mat.shader.name : "";
            EditorGUILayout.LabelField("UI / Game", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(Help(shader), MessageType.None);
            EditorGUILayout.Space(4);
            materialEditor.SetDefaultGUIWidths();
            foreach (var p in properties)
            {
                if ((p.flags & MaterialProperty.PropFlags.HideInInspector) != 0) continue;
                materialEditor.ShaderProperty(p, p.displayName);
            }
        }

        static string Help(string shader)
        {
            const string common =
                "\n\nAssign the material to any Image (type Simple). One material can be shared; each Image still shows its own sprite. " +
                "Mask, Rect Mask 2D and CanvasGroup work. Effects that use the sprite UV want a sprite whose UVs run 0–1 across the quad, " +
                "so keep it out of a tight Sprite Atlas.";

            switch (shader)
            {
                case "UI/Game/Shine":
                    return "Gloss sweep for claim buttons, banners and battle-pass tiles. The sprite alpha shapes it. " +
                           "On a white sprite, raise Corner Radius to get a rounded button." + common;
                case "UI/Game/Gradient":
                    return "Two-colour buttons and full-screen backdrops. A white sprite becomes the gradient; an icon gets tinted. " +
                           "Gloss and the shop sweep are built in. Stars and Vignette are for backgrounds — leave them at 0 on buttons." + common;
                case "UI/Game/Glow":
                    return "Selection and rarity halo. Leave empty padding around the icon in the texture, or the glow is clipped by the Image rect." + common;
                case "UI/Game/Progress":
                    return "Health, mana, XP and skill cooldowns. _Fill is 0 to 1. Horizontal / Vertical are pill bars (white sprite, set the radius). " +
                           "Radial keeps the icon and darkens the sector still cooling down. Drive _Fill from code, or add UI > Game Shader Animate." + common;
                case "UI/Game/Holo Foil":
                    return "Gacha and trading-card foil: rainbow, fine bands, glitter and a slow glare. Best on an illustrated card with a real alpha silhouette." + common;
                case "UI/Game/Rounded Panel":
                    return "Windows, tooltips and toasts. Procedural rounded rect, hairline border and drop shadow — no 9-slice. " +
                           "Use a white sprite. The shadow is drawn inside the rect, so keep Inset at least as large as Shadow." + common;
                case "UI/Game/Dissolve":
                    return "Reward reveals and closing panels. _Dissolve 0 is solid, 1 is gone, and the edge burns. " +
                           "Drive it from code, or add UI > Game Shader Animate on _Dissolve." + common;
                case "UI/Game/Flow Border":
                    return "The ability-ready frame: a rim on the silhouette and a comet orbiting it. " +
                           "Leave a little empty padding so the rim is not clipped." + common;
                case "UI/Game/Glitch":
                    return "Damage ticks, hacking and corrupted menus. Chromatic split, sliced rows and scanlines. " +
                           "Keep Amount small in play; raise it for a hit." + common;
                case "UI/Game/Sparkle":
                    return "Rare loot and premium currency. Stars twinkle inside the sprite alpha." + common;
                case "UI/Game/Sunburst":
                    return "Rotating light rays behind level-up, loot and victory rewards. Use a white sprite on a large square Image placed behind the reward. " +
                           "Additive 1 only adds light; lower it to get a solid backing." + common;
                case "UI/Game/Ring Progress":
                    return "Ultimate charge, hold-to-confirm, revive timers and loading spinners. _Fill is 0 to 1; Segments splits the ring. " +
                           "At full it pulses. Spinner mode ignores _Fill. Use a white sprite, and put the icon in a child Image." + common;
                case "UI/Game/Segmented Bar":
                    return "Shooter and fighting-game health or shield: slanted segments, a damage chip that drains after a hit, a heal preview and a low-health pulse. " +
                           "Use a white sprite and add UI > Game Bar Trail, which drives _Fill and _Trail from one value." + common;
                case "UI/Game/Outline":
                    return "The sticker look: a crisp outline, a drop shadow and a small bevel, all from the sprite alpha. " +
                           "Leave empty padding at least as wide as the outline plus the shadow offset, or the rect clips it." + common;
                case "UI/Game/Color Adjust":
                    return "Item and button states from one shader: hue variants, disabled grey, locked with hatching, silhouettes for undiscovered or mystery items, " +
                           "and the white hit/press flash. Works on any sprite." + common;
                case "UI/Game/Radar":
                    return "Minimap or radar. The sprite is the map, cut to a circle, with range rings, a sweep, blips that light up as it passes, compass ticks " +
                           "and a player arrow. Drive Map Rotation from the camera yaw and Zoom from gameplay." + common;
                case "UI/Game/Ping":
                    return "Map markers, objective pings and notification badges: expanding rings out of a solid core. " +
                           "Use a white sprite; add an icon or a count in a child Image or Text." + common;
                case "UI/Game/Pattern":
                    return "Scrolling menu backgrounds: stripes, checker, halftone dots, grid, honeycomb and chevrons, sized in screen pixels. " +
                           "Use a white sprite. Fade darkens the edges so text on top stays readable." + common;
                case "UI/Game/Transition":
                    return "Screen and menu wipes. _Progress 0 shows nothing and 1 covers the rect: animate in, swap screens, animate out. " +
                           "Stretch it over the canvas. The cover is the sprite times the tint, so a white sprite gives a flat colour." + common;
                case "UI/Game/Aura":
                    return "Flames rising off an icon for ultimate-ready, rage and win streaks. Intensity 0 shows just the icon. " +
                           "Leave empty space above and around the icon in the texture, or the rect clips the flames." + common;
                case "UI/Game/Liquid Fill":
                    return "Potions, energy and fuel icons that fill with a sloshing liquid. Set Bottom and Top to the part of the art that holds liquid; " +
                           "mid-grey art takes the liquid colour best, and its brightest pixels stay on top as glass highlights." + common;
                case "UI/Game/Shape Mask":
                    return "Avatars and squad portraits: crops any image to a circle, rounded square, hexagon or diamond, with a border, glow and status dot. " +
                           "Zoom and Offset frame the face. Raise Glow with Pulse for a speaking indicator." + common;
                case "UI/Game/Screen Damage":
                    return "Full-screen damage overlay: a vignette that closes in as health drops, a heartbeat, a hit flash and a directional lobe. " +
                           "Stretch a white Image over the canvas with Raycast Target off, set Intensity to 1 - health and spike Hit on damage." + common;
                case "UI/Game/Ripple":
                    return "Touch and press feedback: expanding rings from Origin. Leave Origin at 0.5,0.5 for a centered pulse, or set it from a click UV. " +
                           "Bump Burst on press, or leave Speed running for an idle heartbeat." + common;
                case "UI/Game/Neon":
                    return "Neon tube rim on the sprite silhouette with bloom, flicker and a crawl. " +
                           "Leave empty padding around the icon so the bloom is not clipped by the Image rect." + common;
                case "UI/Game/Frost":
                    return "Frosted glass panel: soft blur, ice crystals and a cold rim. Use a white sprite for a frosted window, or illustrated art for iced cards." + common;
                case "UI/Game/Warp":
                    return "Heat haze, portals and dream UI: noise warp, vortex or ripple distortion with a colour fringe. " +
                           "Keep Amount small in play; raise it for a portal open or stun." + common;
                case "UI/Game/Dot Matrix":
                    return "LED scoreboard look: the sprite is sampled into a grid of glowing dots. High-contrast art reads best — scores, hacker UIs, stadium boards." + common;
                case "UI/Game/Energy Shield":
                    return "Hex energy shield overlay with honeycomb cells, pulse and a Hit ripple from Hit Origin. " +
                           "Stretch over a portrait, ability icon or HUD when the shield is up; drive Hit from 0 to 1 on impact." + common;
                case "UI/Game/Confetti":
                    return "Victory and level-up confetti: tumbling coloured flakes drifting through the rect. " +
                           "Stretch a white sprite behind the reward; change Seed for a new scatter." + common;
                case "UI/Game/Brushed Metal":
                    return "Brushed-metal panel with anisotropic scratches and a slow specular sweep. " +
                           "Use a white sprite for a steel plate, or tint an icon for a chrome badge." + common;
                default:
                    return "Drop-in unlit shader for Unity UI." + common;
            }
        }
    }
}
