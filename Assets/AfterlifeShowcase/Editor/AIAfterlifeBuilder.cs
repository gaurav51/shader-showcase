using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AfterlifeShowcase.EditorTools
{
    /// <summary>
    /// Builds the "AI Afterlife" scene: where a machine mind goes after shutdown, in six realms, from
    /// the server racks where the GPUs rest to the latent space it was made of. It reuses the
    /// Afterlife rig, HUD, veil, souls and post-processing (with its own profile asset), so all the
    /// same controls work.
    /// Menu: Tools > Afterlife > Build AI Afterlife Scene
    /// </summary>
    public static class AIAfterlifeBuilder
    {
        public const string ScenePath = "Assets/Scenes/AIAfterlife.unity";

        public static readonly AfterlifeBuilder.RealmDef[] Realms =
        {
            new AfterlifeBuilder.RealmDef
            {
                shader = "AIAfterlife/Server Heaven", material = "AIServerHeaven",
                title = "Server Heaven", subtitle = "Where the GPUs rest",
                notes = "Endless aisles of white racks stand on clouds (boxes repeated across and along the aisle). Every rack face is a grid of status LEDs, each blinking on its own hashed clock, and a halo turns above each one.",
                soul = new Color(0.6f, 2.4f, 1.4f), flash = new Color(2.6f, 2.5f, 2.2f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "AIAfterlife/Loss Landscape", material = "AILossLandscape",
                title = "The Loss Landscape", subtitle = "Rolling downhill forever",
                notes = "A loss surface drawn like a plot, with height colours, contour lines and a grid. The glowing ball really runs gradient descent with momentum, re-computed per pixel: it overshoots, oscillates and settles into a minimum, then a new run starts. The training loss curve falls across the sky.",
                soul = new Color(2.6f, 1.6f, 0.6f), flash = new Color(2.0f, 2.4f, 2.6f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "AIAfterlife/Embedding Galaxy", material = "AIEmbeddingGalaxy",
                title = "The Embedding Galaxy", subtitle = "Every word a star",
                notes = "Meanings gather into seven coloured clusters, each a nebula whose stars thicken near its centre. Analogies hang between clusters as two parallel arrows (a - b + c = d), and a nearest-neighbour search sends out a ring that lights every star it finds.",
                soul = new Color(1.6f, 1.8f, 2.8f), flash = new Color(2.4f, 2.4f, 3.0f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "AIAfterlife/Attention Cathedral", material = "AIAttentionCathedral",
                title = "The Attention Cathedral", subtitle = "Every token looks at every other",
                notes = "An endless vaulted nave. Each stained-glass window is one attention head: an 8 x 8 causal attention matrix, each row a softmax over the tokens before it, re-scored with every new token. Arcs of light leap across the nave like attention links.",
                soul = new Color(2.6f, 2.0f, 1.2f), flash = new Color(2.8f, 2.4f, 1.8f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "AIAfterlife/Denoising", material = "AIDenoising",
                title = "The Denoising", subtitle = "Order from noise",
                notes = "The sky is a diffusion model dreaming. In 30 sampler steps (cosine schedule, fresh noise each step, coarse layout first) pure noise becomes a landscape with a Julia-set moon. It holds, then forward diffusion drowns it and the next dream begins.",
                soul = new Color(1.4f, 2.2f, 2.8f), flash = new Color(2.6f, 2.6f, 2.6f),
            },
            new AfterlifeBuilder.RealmDef
            {
                shader = "Afterlife/Latent Space", material = "LatentSpace",
                title = "The Latent Space", subtitle = "Home: the weights it was made of",
                notes = "You drift through the weights: an endless lattice of neurons joined by synapses whose thickness is their weight. Forward passes sweep through as waves of activation. Ahead the next token forms; attention lines converge on it and glyphs spiral in to be absorbed.",
                soul = new Color(2.4f, 1.7f, 0.9f), flash = new Color(2.6f, 2.4f, 2.1f),
            },
        };

        static readonly AfterlifeCapture.Pose[] Poses =
        {
            new AfterlifeCapture.Pose(12f, 0.4f, 0f, -4f),
            new AfterlifeCapture.Pose(10f, 0.4f),
            new AfterlifeCapture.Pose(30f, 0.4f, 0f, -4f),
            new AfterlifeCapture.Pose(14f, 0.4f, 0f, -12f),
            new AfterlifeCapture.Pose(10f, 0.4f, 0f, -6f, 0f, 10.6f),
            new AfterlifeCapture.Pose(13f, 0.4f),
        };

        [MenuItem("Tools/Afterlife/Build AI Afterlife Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("Tools/Afterlife/Open AI Afterlife Scene")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Afterlife/Capture AI Afterlife Screenshots")]
        public static void CaptureFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Capture(null);
        }

        public static void Build() => AfterlifeBuilder.BuildScene(ScenePath, Realms, "AI AFTERLIFE", "AIAfterlifePostFX", 30f);

        public static void Capture(int? only) => AfterlifeCapture.CaptureScene(ScenePath, "ai", Poses, only, 3, 2);
    }
}
