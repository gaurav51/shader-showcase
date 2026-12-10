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
                default:
                    return "Drop-in unlit shader for Unity UI." + common;
            }
        }
    }
}
