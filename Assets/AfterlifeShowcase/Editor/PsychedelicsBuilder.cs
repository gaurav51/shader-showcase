using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Psychedelics" scene: six trips, each a fractal or ray-marched shader inspired by the
    /// visuals people commonly describe for a substance. It reuses the Afterlife rig, HUD, veil, souls
    /// and post-processing (with its own profile asset), so all the same controls work.
    /// Menu: Tools > Afterlife > Build Psychedelics Scene
    /// </summary>
    public static class PsychedelicsBuilder
    {
        public const string ScenePath = "Assets/Scenes/Psychedelics.unity";

        public static readonly AfterlifeBuilder.RealmDef[] Trips =
        {
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/LSD", material = "TripLSD",
                title = "LSD", subtitle = "The breathing world",
                notes = "Rolling hills swell in waves that ripple out from you. Every surface carries a living tapestry: domain-warped space folded by abs, rotate and scale five times, whose fold lines crawl with rainbow colour. Orbs on Lissajous paths drag tracers behind them.",
                soul = new Color(2.4f, 1.2f, 2.2f), flash = new Color(2.4f, 2.0f, 2.6f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/DMT", material = "TripDMT",
                title = "DMT", subtitle = "Breakthrough into hyperspace",
                notes = "First the chrysanthemum: layered petals streaming out of the centre. Then, eight seconds in, a breakthrough flash into a hyperspace dome cut through an octahedral KIFS fractal, every wall a jewel-coloured kaleidoscope, with a self-transforming jewel turning at its heart.",
                soul = new Color(2.4f, 0.9f, 2.6f), flash = new Color(2.8f, 2.6f, 3.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/Psilocybin", material = "TripPsilocybin",
                title = "Psilocybin", subtitle = "The mycelium grove",
                notes = "A grove of giant mushrooms (domain repetition with a hash per cell for size, sway and colour) breathes around you, gills glowing. Underfoot the mycelium network is the edges of a Voronoi pattern, with pulses of light passing through it like messages.",
                soul = new Color(0.6f, 2.2f, 1.9f), flash = new Color(1.6f, 2.6f, 2.2f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/Mescaline", material = "TripMescaline",
                title = "Mescaline", subtitle = "The desert sun mandala",
                notes = "You skim over sharp-crested dunes in shifting desert colour. The low sun has become a vast mandala: rings of zigzags, diamonds, dots and petals, each turning its own way, with rays fanning across the sky and heat shimmer bending the horizon.",
                soul = new Color(2.6f, 1.5f, 0.6f), flash = new Color(3.0f, 2.2f, 1.2f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/Ketamine", material = "TripKetamine",
                title = "Ketamine", subtitle = "The K-hole",
                notes = "Detached and slowed, you drift backward through a cold void of wireframe cubes. Ahead a tesseract, a 4D hypercube, turns in the xw, yw and zw planes and is projected into 3D, its 32 edges drawn as glowing lines, and you see it double.",
                soul = new Color(1.0f, 1.5f, 2.4f), flash = new Color(1.8f, 2.2f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Psychedelics/Ayahuasca", material = "TripAyahuasca",
                title = "Ayahuasca", subtitle = "The serpent jungle",
                notes = "Night in the rainforest. The sky is woven with maze-like geometric line patterns that light up as if sung. Great serpents with shimmering hex scales coil between glowing vines while fireflies drift through the dark.",
                soul = new Color(0.8f, 2.4f, 1.2f), flash = new Color(2.2f, 2.6f, 1.4f),
            },
        };

        static readonly AfterlifeCapture.Pose[] Poses =
        {
            new AfterlifeCapture.Pose(14f, 0.45f, 0f, 8f),
            new AfterlifeCapture.Pose(12f, 0.4f, 0f, 0f, 0f, 14f),
            new AfterlifeCapture.Pose(10f, 0.4f, 0f, -4f),
            new AfterlifeCapture.Pose(14f, 0.4f, 0f, -2f),
            new AfterlifeCapture.Pose(12f, 0.4f),
            new AfterlifeCapture.Pose(10f, 0.4f, 0f, 6f),
        };

        [MenuItem("Tools/Afterlife/Build Psychedelics Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open Psychedelics Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Afterlife/Capture Psychedelics Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture(null);
        }

        public static void Build() => AfterlifeBuilder.BuildScene(ScenePath, Trips, "PSYCHEDELICS", "PsychedelicsPostFX", 30f);

        public static void Capture(int? only) => AfterlifeCapture.CaptureScene(ScenePath, "trip", Poses, only, 3, 2);
    }
}
