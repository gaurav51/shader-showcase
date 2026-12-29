using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Strange Worlds" scene: six natural spectacles instead of fractals (a supercell
    /// storm, a ringed gas giant, a pulsar, a glowing ocean, a crystal cave, a star-forming nebula).
    /// It reuses the Afterlife rig, HUD, veil, souls and post-processing, so all the same controls work.
    /// Menu: Tools > Afterlife > Build Strange Worlds Scene
    /// </summary>
    public static class StrangeWorldsBuilder
    {
        public const string ScenePath = "Assets/Scenes/StrangeWorlds.unity";

        public static readonly AfterlifeBuilder.RealmDef[] Realms =
        {
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Supercell", material = "WorldSupercell",
                title = "The Supercell", subtitle = "The sky turns",
                notes = "A rotating thunderstorm marched as a volume: a striated tower flaring into an anvil, and a funnel wandering down to a skirt of dust. The noise lives in a frame turned by time plus log(radius), so its spiral bands rotate forever without winding up. Click for lightning.",
                soul = new Color(1.8f, 1.3f, 0.7f), flash = new Color(2.2f, 2.4f, 3.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Ringed Giant", material = "WorldRingedGiant",
                title = "The Ringed Giant", subtitle = "In orbit, at dusk",
                notes = "Solved exactly rather than marched: ray-sphere hits for the planet and moons, a ray-plane hit for the rings. Cloud bands are latitude pushed around by layered noise, with one great storm twisted into a spiral. The rings shade the planet and the planet's shadow cuts the rings.",
                soul = new Color(1.8f, 1.6f, 1.3f), flash = new Color(2.8f, 2.4f, 1.9f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Pulsar", material = "WorldPulsar",
                title = "The Pulsar", subtitle = "A lighthouse for nobody",
                notes = "A neutron star whose magnetic axis is tilted from its spin axis, so two beams sweep the sky. The magnetosphere is a true dipole: L = r / sin^2(theta) is constant along a field line, so light is added wherever L is near one of four shells. Supernova filaments hang behind.",
                soul = new Color(0.9f, 1.5f, 2.6f), flash = new Color(2.2f, 2.5f, 3.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Luminous Ocean", material = "WorldLuminousOcean",
                title = "The Luminous Ocean", subtitle = "Two moons, no shore",
                notes = "Waves are a sum of exp(sin(x) - 1), each octave dragged along the slope of the ones before it so small waves bunch on big crests. The surface is traced as a height field and reflects the sky by Fresnel. Plankton glow where the water is stirred: click to send out a ring.",
                soul = new Color(0.6f, 2.0f, 2.2f), flash = new Color(1.8f, 2.6f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Crystal Geode", material = "WorldCrystalGeode",
                title = "The Crystal Geode", subtitle = "Grown in the dark",
                notes = "A winding cave unrolled into a grid of angle and depth. Each cell grows one hexagonal crystal from its own hash, and the nearest six are tested so they overlap. Facets reflect a soft light, light scatters toward the tips and a wave of light runs down the cave.",
                soul = new Color(2.0f, 1.0f, 2.6f), flash = new Color(2.6f, 2.0f, 3.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "StrangeWorlds/Stellar Nursery", material = "WorldStellarNursery",
                title = "The Stellar Nursery", subtitle = "Where suns begin",
                notes = "Pillars of cold dust marched as a volume. Short shadow marches toward a young star cluster leave the far sides black, while gas facing it is ionised into a bright skin. Newborn stars burn through the dust at the tips. Click to send a light echo down the pillars.",
                soul = new Color(2.2f, 1.5f, 0.9f), flash = new Color(2.2f, 2.7f, 2.9f),
            },
        };

        static readonly AfterlifeCapture.Pose[] Poses =
        {
            new AfterlifeCapture.Pose(11.4f, 0.4f, 0f, -14f),
            new AfterlifeCapture.Pose(12f, 0.4f),
            new AfterlifeCapture.Pose(12f, 0.4f),
            new AfterlifeCapture.Pose(12f, 0.4f, 0f, -2f),
            new AfterlifeCapture.Pose(12f, 0.4f),
            new AfterlifeCapture.Pose(12f, 0.4f),
        };

        [MenuItem("Tools/Afterlife/Build Strange Worlds Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open Strange Worlds Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Afterlife/Capture Strange Worlds Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture(null);
        }

        public static void Build() => AfterlifeBuilder.BuildScene(ScenePath, Realms, "STRANGE WORLDS", "StrangeWorldsPostFX", 30f);

        public static void Capture(int? only) => AfterlifeCapture.CaptureScene(ScenePath, "strange", Poses, only, 3, 2);

        /// <summary>Build and capture in one go, for -batchmode -executeMethod.</summary>
        public static void BuildAndCapture() { Build(); Capture(null); }
    }
}
