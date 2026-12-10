using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "Bardo Thodol" scene: six realms following the Tibetan Book of the Dead from the
    /// moment of death to rebirth (the dissolution, the clear light, the five wisdom lights, the
    /// wrathful blaze, the mirror of karma and the six lights of rebirth). The deities are shown
    /// only as light, mandala and fire, never as figures. It reuses the Afterlife rig, HUD, veil,
    /// souls and post-processing, so all the same controls work.
    /// Menu: Tools > Afterlife > Build Bardo Thodol Scene
    /// </summary>
    public static class BardoBuilder
    {
        public const string ScenePath = "Assets/Scenes/BardoThodol.unity";

        public static readonly AfterlifeBuilder.RealmDef[] Realms =
        {
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Dissolution", material = "BardoDissolution",
                title = "The Dissolution", subtitle = "The eight signs of dying",
                notes = "The elements dissolve one into the next, six seconds each: earth into water (a mirage), water into fire (smoke), fire into air (sparks like fireflies), air into consciousness (a sputtering butter lamp). Then the white appearance descends, the red increase rises, the black near-attainment falls, and the clear light dawns. Eight lamps mark the stages.",
                soul = new Color(2.2f, 1.6f, 0.9f), flash = new Color(2.6f, 2.6f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Clear Light", material = "BardoClearLight",
                title = "The Clear Light", subtitle = "The ground luminosity dawns",
                notes = "At the moment of death the clear light dawns, empty and radiant like a cloudless dawn sky. Thigle, spheres of rainbow light in the five wisdom colours, drift through it; each is drawn in log-polar space so its rings repeat inward forever, a sphere within a sphere.",
                soul = new Color(2.4f, 2.3f, 2.1f), flash = new Color(2.8f, 2.8f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Wisdom Lights", material = "BardoWisdomLights",
                title = "The Five Wisdom Lights", subtitle = "The peaceful days",
                notes = "Each day the dazzling light of one wisdom family streams from its quarter of the mandala (blue centre, white east, yellow south, red west, green north) while a soft dull light of one of the six realms beckons beside it; on the sixth day all five blaze together. The mandala's centre holds the whole mandala again, four levels deep.",
                soul = new Color(1.4f, 1.8f, 2.6f), flash = new Color(2.4f, 2.4f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Wrathful Blaze", material = "BardoWrathful",
                title = "The Wrathful Blaze", subtitle = "Recognise it as your own mind",
                notes = "The same energies return as a roaring wheel of five-coloured fire around a dark palace, with embers and lightning on every thunderclap. The blaze builds for 22 seconds; then comes recognition, and the flames turn to calm rainbow light before slowly rekindling.",
                soul = new Color(2.6f, 1.0f, 0.4f), flash = new Color(2.8f, 2.4f, 2.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Mirror of Karma", material = "BardoMirror",
                title = "The Mirror of Karma", subtitle = "Every deed, reflected",
                notes = "A great round mirror hangs in a storm, its surface an endless reflection of mirror inside mirror, each ring a drifting memory, falling toward a white point. Around it white and black pebbles, good deeds and bad, spiral in opposite directions as they are counted.",
                soul = new Color(1.8f, 1.9f, 2.3f), flash = new Color(2.4f, 2.4f, 2.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Bardo/Six Lights", material = "BardoSixLights",
                title = "The Six Lights of Rebirth", subtitle = "Choose the door with care",
                notes = "Driven by the wind of karma across a twilight plain, you see six doorways of dull light on the horizon (hells, hungry ghosts, animals, humans, jealous gods, gods), each holding smaller doorways forever. Then the blue door of a precious human birth grows, a lotus opens around it and warm womb light fills everything.",
                soul = new Color(2.2f, 1.6f, 1.0f), flash = new Color(2.6f, 2.2f, 1.6f),
            },
        };

        static readonly AfterlifeCapture.Pose[] Poses =
        {
            new AfterlifeCapture.Pose(12f, 0.3f, 0f, 0f, 0f, 20.5f),
            new AfterlifeCapture.Pose(12f, 0.3f),
            new AfterlifeCapture.Pose(12f, 0.3f, 0f, 0f, 0f, 55f),
            new AfterlifeCapture.Pose(12f, 0.3f, 0f, 0f, 0f, 18f),
            new AfterlifeCapture.Pose(12f, 0.3f),
            new AfterlifeCapture.Pose(12f, 0.3f, 0f, 2f, 0f, 25f),
        };

        [MenuItem("Tools/Afterlife/Build Bardo Thodol Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open Bardo Thodol Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Afterlife/Capture Bardo Thodol Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture(null);
        }

        public static void Build() => AfterlifeBuilder.BuildScene(ScenePath, Realms, "BARDO THODOL", "BardoPostFX", 60f);

        public static void Capture(int? only) => AfterlifeCapture.CaptureScene(ScenePath, "bardo", Poses, only, 3, 2);
    }
}
