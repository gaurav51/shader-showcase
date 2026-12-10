using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Infinite Cinema" scene: six original fractal realms inspired by the feel of famous
    /// film and game moments (bent light around a black hole, a folding city, a fractal planet core, an
    /// iridescent membrane, endlessly repeating architecture, a slit-scan light corridor). It reuses
    /// the Afterlife rig, HUD, veil, souls and post-processing, so all the same controls work.
    /// Menu: Tools > Afterlife > Build Infinite Cinema Scene
    /// </summary>
    public static class InfiniteCinemaBuilder
    {
        public const string ScenePath = "Assets/Scenes/InfiniteCinema.unity";

        public static readonly AfterlifeBuilder.RealmDef[] Realms =
        {
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Black Hole", material = "CinemaBlackHole",
                title = "The Black Hole", subtitle = "Light bent around the dark",
                notes = "Every ray is bent step by step as it passes the hole (a Schwarzschild photon pulled in by -1.5 h^2 r / |r|^5), so the far side of the glowing disk is lifted over the top and under the bottom, a photon ring hugs the shadow and the stars behind are smeared into arcs. The side of the disk spinning toward you is brighter and bluer.",
                soul = new Color(2.6f, 1.6f, 0.8f), flash = new Color(3.0f, 2.6f, 2.2f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Folding City", material = "CinemaFoldingCity",
                title = "The Folding City", subtitle = "Reality bends at night",
                notes = "A night city of lit windows, with a second city hanging upside down from the sky. On a slow cycle the world folds: the streets ahead curl up around you into a tube, and kaleidoscopic mirrors split the avenues into crossing copies of themselves, then it all unfolds flat again.",
                soul = new Color(2.4f, 1.6f, 0.8f), flash = new Color(2.0f, 2.2f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Mandelbox World", material = "CinemaMandelbox",
                title = "The Mandelbox World", subtitle = "Inside a living planet's core",
                notes = "You fly through the inside of a Mandelbox: each iteration box-folds space, sphere-folds it, then scales and adds the starting point, carving endless caverns and filigree. The flight path was found by searching for a circle with clearance; colours come from orbit traps, and the scale breathes so the world keeps reshaping.",
                soul = new Color(1.0f, 2.0f, 2.6f), flash = new Color(2.2f, 2.6f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Iridescent Veil", material = "CinemaIridescentVeil",
                title = "The Iridescent Veil", subtitle = "Beyond the rainbow membrane",
                notes = "A vast oily membrane ripples across a misty marsh, coloured by real thin-film interference (650, 530 and 450 nm reinforced or cancelled by a flowing thickness). Through it, light is refracted and warped onto a mutated garden of folded-fractal crystals. Soap-film bubbles drift in front.",
                soul = new Color(1.8f, 2.2f, 2.4f), flash = new Color(2.4f, 2.4f, 2.6f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Infinite Architecture", material = "CinemaInfiniteArchitecture",
                title = "Infinite Architecture", subtitle = "The room that never ends",
                notes = "One pastel room (slab, staircase, doorway, column, floating cube, a frame of beams) repeats forever in every direction, so copies of where you are stretch away above, below and around. Every few seconds gravity shifts a quarter turn about a new axis and settles.",
                soul = new Color(2.2f, 1.8f, 1.6f), flash = new Color(2.6f, 2.5f, 2.6f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "InfiniteCinema/Light Corridor", material = "CinemaLightCorridor",
                title = "The Light Corridor", subtitle = "Beyond the infinite, at full speed",
                notes = "You hurtle between two infinite planes of fractal light, a 2D kaleidoscopic IFS whose pattern and palette change every few hundred metres. Each plane is sampled several times along the direction of travel, smearing the patterns into speed streaks that converge on a blazing vanishing point.",
                soul = new Color(2.4f, 2.0f, 2.6f), flash = new Color(3.0f, 2.8f, 2.6f),
            },
        };

        static readonly AfterlifeCapture.Pose[] Poses =
        {
            new AfterlifeCapture.Pose(20f, 0.4f),
            new AfterlifeCapture.Pose(11f, 0.4f, 0f, -6f),
            new AfterlifeCapture.Pose(12f, 0.4f),
            new AfterlifeCapture.Pose(12f, 0.4f, 0f, -4f),
            new AfterlifeCapture.Pose(6f, 0.4f, 0f, 8f),
            new AfterlifeCapture.Pose(12f, 0.4f),
        };

        [MenuItem("Tools/Afterlife/Build Infinite Cinema Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open Infinite Cinema Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Afterlife/Capture Infinite Cinema Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture(null);
        }

        public static void Build() => AfterlifeBuilder.BuildScene(ScenePath, Realms, "INFINITE CINEMA", "InfiniteCinemaPostFX", 30f);

        public static void Capture(int? only) => AfterlifeCapture.CaptureScene(ScenePath, "cinema", Poses, only, 3, 2);
    }
}
