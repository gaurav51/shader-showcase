using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Vertigo.EditorTools
{
    /// <summary>
    /// Builds the "Vertigo" scene: the course, the runner, effects, HUD and sky, all from code.
    /// Menu: Tools > Vertigo > Build Scene. The scripted checks are in VertigoCheck.
    /// </summary>
    public static class VertigoBuilder
    {
        const string Root = "Assets/Vertigo", Gen = Root + "/Generated";
        public const string ScenePath = "Assets/Scenes/Vertigo.unity";

        const int Plain = 0, RunWall = 1, SlideFloor = 2, KickWall = 3, Ledge = 4, Tower = 5;
        static readonly Color Ivory = new Color(0.80f, 0.77f, 0.73f), Stone = new Color(0.62f, 0.62f, 0.66f), Slate = new Color(0.30f, 0.33f, 0.42f);

        [MenuItem("Tools/Vertigo/Build Scene")]
        static void BuildFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Gen)) AssetDatabase.CreateFolder(Root, "Generated");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = Mat("Vertigo/Sky", "Sky");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;      // the shaders carry their own ambient

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.80f, 0.60f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(31f, 62f, 0f);
            RenderSettings.sun = sun;

            var clouds = Quad("Cloud Sea", null, Mat("Vertigo/Clouds", "Clouds"));
            clouds.transform.SetPositionAndRotation(new Vector3(0f, -34f, 0f), Quaternion.Euler(90f, 0f, 0f));
            clouds.transform.localScale = Vector3.one * 7000f;

            // ---- player
            var sparks = Particles("Sparks", SparkSetup);
            var shards = Particles("Shards", ShardSetup);
            var motorGo = new GameObject("Runner") { layer = 2 };
            var cc = motorGo.AddComponent<CharacterController>();
            cc.radius = 0.35f; cc.height = RunnerMotor.Height; cc.center = Vector3.up * 0.9f;
            cc.skinWidth = 0.03f; cc.slopeLimit = 50f; cc.minMoveDistance = 0f;
            var motor = motorGo.AddComponent<RunnerMotor>();
            var input = motorGo.AddComponent<RunnerInput>();
            motor.input = input;
            var avatar = Avatar(motor);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.15f;
            cam.farClipPlane = 4000f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rig = camGo.AddComponent<RunnerCamera>();
            rig.motor = motor; rig.avatar = avatar;
            input.cam = rig;

            var game = new GameObject("Game").AddComponent<VertigoGame>();
            var sound = game.gameObject.AddComponent<VertigoAudio>();
            game.motor = motor; game.cam = rig; game.sound = sound;
            game.stages = Course(motorGo.transform, shards);
            game.confetti = Particles("Confetti", ConfettiSetup);
            motorGo.transform.position = game.stages[0].pad.position + Vector3.up * 0.05f;
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 3f, -6f), Quaternion.Euler(13f, 0f, 0f));

            var fx = motorGo.AddComponent<RunnerFX>();
            fx.motor = motor; fx.avatar = avatar; fx.cam = rig; fx.sound = sound;
            fx.dust = Particles("Dust", DustSetup);
            fx.sparks = sparks;
            fx.rings = Particles("Rings", RingSetup);
            fx.streaks = Particles("Air Streaks", StreakSetup);
            fx.trails = Trails(avatar);
            fx.rope = Line("Rope", null, 0.045f, 0.045f, LineMat("Rope", new Color(1.2f, 3.6f, 3.4f)));
            fx.marker = Quad("Landing Marker", null, Mat("Vertigo/Glow", "Marker", m => { m.SetFloat("_Shape", 3f); m.SetColor("_Color", new Color(0.03f, 0.04f, 0.10f)); })).GetComponent<Renderer>();

            Hud(cam, motor, input, game);
            var volume = new GameObject("Post FX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Profile();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Vertigo] Built " + ScenePath);
        }

        // ------------------------------------------------------------------ course

        /// <summary>One leg of the course. Everything is placed in its own frame: +z is the way to go, the pad top is the origin.</summary>
        class Leg
        {
            public Transform at;
            public BoxMesh mesh = new BoxMesh();

            public GameObject Box(Vector3 center, Vector3 size, Color tint, int pattern = Plain, float pitch = 0f, bool solid = true)
            {
                var rot = Quaternion.Euler(pitch, 0f, 0f);
                mesh.Add(center, size, rot, tint, pattern);
                if (!solid) return null;
                var go = new GameObject(pattern == RunWall ? "Run Wall" : pattern == KickWall ? "Kick Wall" : pattern == Ledge ? "Ledge" : "Block");
                go.transform.SetParent(at, false);
                go.transform.localPosition = center;
                go.transform.localRotation = rot;
                go.AddComponent<BoxCollider>().size = size;
                return go;
            }

            /// <summary>A walkable slab with its top at y, on a leg that goes down into the clouds.</summary>
            public void Deck(float x, float y, float z, float w, float d, int pattern = Plain, Color? tint = null)
            {
                Box(new Vector3(x, y - 0.6f, z), new Vector3(w, 1.2f, d), tint ?? Ivory, pattern);
                Pillar(x, y - 1.2f, z, Mathf.Min(w, d) * 0.5f, Mathf.Min(w, d) * 0.5f);
            }

            public void Pillar(float x, float top, float z, float w, float d)
            {
                float bottom = -70f - at.position.y;
                Box(new Vector3(x, (top + bottom) * 0.5f, z), new Vector3(w, top - bottom, d), Stone);
                Box(new Vector3(x, top - 1f, z), new Vector3(w + 0.4f, 0.5f, d + 0.4f), Slate, solid: false);     // nothing to get stranded on
            }

            public Vector3 Out(float x, float y, float z) => at.TransformPoint(new Vector3(x, y, z));
        }

        static Stage[] Course(Transform player, ParticleSystem shards)
        {
            var course = new GameObject("Course").transform;
            var stages = new List<Stage>();
            var legs = new List<Leg>();

            Leg Begin(string name, string hint, Vector3 at, float yaw, float drop, float size = 8f)
            {
                var leg = new Leg { at = new GameObject(name).transform };
                leg.at.SetParent(course, false);
                leg.at.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                leg.Deck(0f, 0f, 0f, size, size);
                var ring = Quad("Checkpoint", leg.at, Mat("Vertigo/Glow", "Pad", m => { m.SetFloat("_Shape", 1f); m.SetColor("_Color", new Color(0.4f, 2.4f, 2.2f)); }));
                ring.transform.localPosition = Vector3.up * 0.03f;
                ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ring.transform.localScale = Vector3.one * (size * 0.7f);
                stages.Add(new Stage { name = name, hint = hint, pad = leg.at, floor = at.y - drop, light = ring.GetComponent<Renderer>() });
                legs.Add(leg);
                return leg;
            }

            // 1. gaps that grow until one jump is not enough
            var s = Begin("JUMP", "{jump} to jump, hold it to go higher. Press it again in the air for a second jump.", Vector3.zero, 0f, 14f);
            s.Deck(0f, 0f, 12.5f, 5f, 7f);
            s.Deck(0f, 1.2f, 23f, 5f, 5f);
            var end = s.Out(0f, 1.2f, 43.5f);

            // 2. down a ramp and under a block too wide and tall to go over
            s = Begin("SLIDE", "Hold {slide} while running. Slopes add speed, and {jump} out of a slide flies far.", end, 48f, 19f);
            float run = 17f, drop = 5f, pitch = Mathf.Atan2(drop, run) * Mathf.Rad2Deg, len = Mathf.Sqrt(run * run + drop * drop);
            s.Box(new Vector3(0f, -drop * 0.5f - 0.6f * Mathf.Cos(pitch * Mathf.Deg2Rad), 4f + run * 0.5f - 0.6f * Mathf.Sin(pitch * Mathf.Deg2Rad)), new Vector3(6f, 1.2f, len), Ivory, SlideFloor, pitch);
            s.Pillar(0f, -5.5f, 10f, 2.5f, 2.5f);
            s.Deck(0f, -5f, 28f, 6f, 15f, SlideFloor);
            s.Box(new Vector3(0f, 2.05f, 28f), new Vector3(12f, 11.8f, 7f), Ivory);         // clearance 1.15 m
            s.Box(new Vector3(-4.5f, -8f, 28f), new Vector3(3f, 8.5f, 7f), Stone);
            s.Box(new Vector3(4.5f, -8f, 28f), new Vector3(3f, 8.5f, 7f), Stone);
            end = s.Out(0f, -5f, 49.5f);

            // 3. a corridor closed by panes, the second one over a drop
            s = Begin("DASH", "{dash} to dash. It works in the air, and it is the only thing that breaks the panes.", end, 96f, 14f);
            s.Deck(0f, 0f, 12.5f, 7f, 17f);
            s.Deck(0f, 0f, 37f, 7f, 8f);
            foreach (float x in new[] { -3.5f, 3.5f }) s.Box(new Vector3(x, 3f, 23.5f), new Vector3(1f, 8.4f, 31f), Ivory);
            for (int k = 0; k < 6; k++) s.Box(new Vector3(0f, 7.6f, 10f + k * 5.6f), new Vector3(8.4f, 0.8f, 1.2f), Slate);
            s.Box(new Vector3(0f, 7.5f, 23.5f), new Vector3(6.4f, 0.3f, 31f), Stone);
            Pane(s, 0f, 3.6f, 14f, 6f, 7.4f);
            Pane(s, 0f, 3.6f, 26.5f, 6f, 7.4f);
            end = s.Out(0f, 0f, 47f);

            // 4. two walls over nothing, on opposite sides
            s = Begin("WALL RUN", "Jump at a wall while running along it. {jump} again to leap across to the next one.", end, 40f, 16f);
            s.Deck(0f, 0f, 6f, 6f, 5f);
            WallSlab(s, -3f, 1.6f, 21f, 9f, 24f);
            WallSlab(s, 3f, 1.6f, 42f, 9f, 24f);
            end = s.Out(0f, 0f, 61f);

            // 5. up a shaft, off one wall and the other
            s = Begin("WALL JUMP", "Press into a wall to slow your fall, {jump} to kick off it. Bounce between the two.", end, -12f, 14f);
            s.Deck(0f, 0f, 8f, 8f, 9f);
            s.Box(new Vector3(-2.75f, 5.5f, 9f), new Vector3(1f, 15f, 5f), Ivory, KickWall);
            s.Box(new Vector3(2.75f, 5.5f, 9f), new Vector3(1f, 15f, 5f), Ivory, KickWall);
            s.Box(new Vector3(0f, 5.5f, 12f), new Vector3(6.5f, 13f, 1f), Ivory, Ledge);     // the way out is over this
            s.Box(new Vector3(0f, 11.4f, 14.5f), new Vector3(6.5f, 1.2f, 4f), Ivory);
            end = s.Out(0f, 12.03f, 17.6f);

            // 6. too high to jump: catch the edge
            s = Begin("LEDGE", "Jump at a yellow edge and hold towards it to pull yourself up.", end, -64f, 12f);
            s.Box(new Vector3(0f, 2.3f, 9f), new Vector3(7f, 6.6f, 6f), Ivory, Ledge);
            s.Pillar(0f, -1f, 9f, 3.5f, 3.5f);
            s.Box(new Vector3(0f, 6.6f, 20f), new Vector3(7f, 6.6f, 6f), Ivory, Ledge);
            s.Pillar(0f, 3.3f, 20f, 3.5f, 3.5f);
            end = s.Out(0f, 9.93f, 27f);

            // 7. three rings and a long way down
            s = Begin("GRAPPLE", "Hold {hook} to swing from a ring, let go on the way up. Chain the next one in the air.", end, -122f, 24f);
            Hook(s, 0f, 11f, 17f);
            Hook(s, 0f, 11f, 40f);
            Hook(s, 0f, 11f, 63f);
            end = s.Out(0f, 0f, 84f);

            // 8. hurdles taken at a run, with a bar to duck in the middle
            s = Begin("VAULT", "Run straight at the low walls, no buttons needed. Hold {slide} to get under the bar.", end, -95f, 14f);
            s.Deck(0f, 0f, 30f, 6f, 52f);
            foreach (float z in new[] { 11f, 20f, 29f, 48f }) s.Box(new Vector3(0f, 0.4f, z), new Vector3(5.6f, 1.1f, 0.6f), Slate, Ledge);     // 0.95 m
            s.Box(new Vector3(0f, 2.85f, 38f), new Vector3(7.4f, 3.4f, 3f), Ivory);         // clearance 1.15 m
            foreach (float x in new[] { -3.4f, 3.4f }) s.Box(new Vector3(x, 0.4f, 38f), new Vector3(0.6f, 1.6f, 3f), Slate);
            end = s.Out(0f, 0f, 69f);

            // 9. down through a glass floor, then off the floor below and up the far wall
            s = Begin("SLAM", "Press {slam} in the air to slam down, even through glass. Press {jump} the moment you hit to be launched.", end, -60f, 20f);
            s.Deck(0f, 0f, 7.5f, 7f, 8f);
            var glass = Pane(s, 0f, -0.1f, 15.5f, 7f, 8f);
            glass.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (float x in new[] { -4f, 4f }) s.Box(new Vector3(x, -1f, 15.5f), new Vector3(1f, 12f, 8f), Ivory);
            s.Box(new Vector3(0f, 1.25f, 20f), new Vector3(9f, 7.5f, 1f), Ivory);
            for (int k = 0; k < 3; k++) s.Box(new Vector3(0f, 5.4f, 13f + k * 2.6f), new Vector3(9f, 0.7f, 0.9f), Slate);
            s.Deck(0f, -7f, 22f, 9f, 21f);
            s.Box(new Vector3(0f, -3.2f, 35.5f), new Vector3(9f, 8.8f, 6f), Ivory, Ledge);       // 8.2 m up from the floor
            s.Pillar(0f, -7.6f, 35.5f, 4f, 4f);
            end = s.Out(0f, 1.23f, 42.4f);

            // 10. a long way over nothing, from one column of rising air to the next
            s = Begin("GLIDE", "After the second jump, press {jump} again and hold it to glide. Rising air carries you up.", end, -130f, 18f);
            foreach (float z in new[] { 22f, 49f, 76f }) Rise(s, z);
            end = s.Out(0f, 0f, 98f);

            // 11. three rails, the gaps between them jumped sideways
            s = Begin("RAIL", "Land on a rail to grind it. Steer towards the next one and press {jump} to hop across.", end, 172f, 18f);
            Rail(s, 1, new Vector3(0f, 0.7f, 7f), new Vector3(0f, 0.2f, 14f), new Vector3(2f, -2.2f, 24f), new Vector3(3f, -3.6f, 33f), new Vector3(3f, -3.4f, 40f));
            Rail(s, 2, new Vector3(-2.5f, -3.4f, 40f), new Vector3(-2.5f, -4.4f, 47f), new Vector3(-4f, -6.6f, 57f), new Vector3(-3.5f, -6.8f, 66f), new Vector3(-3f, -6f, 72f));
            Rail(s, 3, new Vector3(2.5f, -6f, 71f), new Vector3(2.5f, -6.4f, 78f), new Vector3(1f, -5.2f, 88f), new Vector3(0f, -4.2f, 96f));
            end = s.Out(0f, -5f, 107f);

            // 12. two long drops, too far to land on your feet
            s = Begin("ROLL", "Hold {slide} as you land to roll out of a long fall. Land on your feet and it will hurt.", end, 100f, 26f);
            s.Deck(0f, -9f, 17f, 7f, 22f);
            s.Deck(0f, -17f, 43f, 7f, 22f);
            end = s.Out(0f, -17f, 65f);

            // 13. a wall higher than two jumps, with a lip and no room to stand on most of it
            s = Begin("CLIMB", "Run up a wall by jumping straight at it. Hang from the edge and steer sideways to where you can climb.", end, 140f, 14f);
            s.Box(new Vector3(0f, 2.9f, 9f), new Vector3(9f, 7f, 6f), Ivory, Ledge);
            s.Pillar(0f, -0.6f, 9f, 4f, 4f);
            s.Box(new Vector3(-1.5f, 8.4f, 9.175f), new Vector3(6f, 4f, 5.65f), Slate);     // leaves a 0.35 m lip
            end = s.Out(0f, 6.4f, 20.5f);

            // 14. bars over nothing
            s = Begin("BARS", "Jump to catch a bar. Steer forward to build the swing, {jump} on the way up to let go.", end, 90f, 16f);
            foreach (float z in new[] { 7f, 12.5f, 18f }) Bar(s, 3.7f, z);
            end = s.Out(0f, 0f, 30.5f);

            // 15. one long line down
            s = Begin("ZIPLINE", "Jump to the line and hang on. {jump} or {slide} lets go.", end, 130f, 26f);
            Rail(s, 4, true, new Vector3(0f, 3.8f, 5f), new Vector3(0f, 0.8f, 20f), new Vector3(0f, -3.8f, 38f), new Vector3(0f, -7.2f, 54f), new Vector3(0f, -9.4f, 68f));
            foreach (var (y, z) in new[] { (3.8f, 5f), (-9.4f, 68f) })
                foreach (float x in new[] { -1.6f, 1.6f }) Post(s, x, y + 0.6f, z, 0.24f);
            end = s.Out(0f, -12.2f, 74f);

            // 16. everything, without stopping
            s = Begin("FLOW", "Everything at once. Do not touch the brakes.", end, 80f, 26f);
            run = 24f; drop = 8f; pitch = Mathf.Atan2(drop, run) * Mathf.Rad2Deg; len = Mathf.Sqrt(run * run + drop * drop);
            s.Box(new Vector3(0f, -drop * 0.5f - 0.6f * Mathf.Cos(pitch * Mathf.Deg2Rad), 4f + run * 0.5f - 0.6f * Mathf.Sin(pitch * Mathf.Deg2Rad)), new Vector3(6f, 1.2f, len), Ivory, SlideFloor, pitch);
            s.Pillar(0f, -8.5f, 14f, 2.5f, 2.5f);
            s.Deck(0f, -8f, 31f, 6f, 6f, SlideFloor);
            WallSlab(s, 3f, -6f, 53f, 9f, 24f);
            WallSlab(s, -3f, -5f, 74f, 9f, 20f);
            s.Deck(0f, -8f, 93f, 6f, 8f);
            s.Box(new Vector3(-3.5f, -4f, 99.5f), new Vector3(1f, 10f, 5f), Slate);
            s.Box(new Vector3(3.5f, -4f, 99.5f), new Vector3(1f, 10f, 5f), Slate);
            s.Box(new Vector3(0f, 1.4f, 99.5f), new Vector3(8f, 0.8f, 5f), Slate);
            Pane(s, 0f, -4f, 99.5f, 6f, 10f);
            Hook(s, 0f, 5f, 113f);
            s.Box(new Vector3(0f, -5.4f, 130f), new Vector3(9f, 6.8f, 6f), Ivory, Ledge);
            s.Pillar(0f, -8.8f, 130f, 5f, 5f);
            end = s.Out(0f, -1.97f, 139.5f);      // a hair higher than what it overlaps, so the tops do not flicker

            s = Begin("SUMMIT", "", end, 80f, 20f, 14f);
            var beam = new GameObject("Beacon");
            beam.transform.SetParent(s.at, false);
            beam.AddComponent<MeshFilter>().sharedMesh = Save("Beam", Cross(7f, 160f));
            beam.AddComponent<MeshRenderer>().sharedMaterial = Mat("Vertigo/Glow", "Beam", m => { m.SetFloat("_Shape", 2f); m.SetColor("_Color", new Color(1.6f, 1.0f, 0.5f)); });

            foreach (var g in Object.FindObjectsByType<GlassGate>(FindObjectsSortMode.None)) { g.player = player; g.shards = shards; }
            for (int i = 0; i < legs.Count; i++) Show(legs[i].at, legs[i].mesh, "Leg" + (i + 1));
            City(course, stages);
            return stages.ToArray();
        }

        static void WallSlab(Leg s, float x, float y, float z, float h, float len)
        {
            s.Box(new Vector3(x + Mathf.Sign(x) * 0.5f, y, z), new Vector3(1f, h, len), Ivory, RunWall);
            foreach (float k in new[] { -0.35f, 0.35f })
            {
                float top = y - h * 0.5f, bottom = -70f - s.at.position.y;
                s.Box(new Vector3(x + Mathf.Sign(x) * 0.6f, (top + bottom) * 0.5f, z + len * k), new Vector3(0.8f, top - bottom, 1.6f), Stone);
            }
        }

        static void Rise(Leg s, float z)
        {
            var go = new GameObject("Updraft");
            go.transform.SetParent(s.at, false);
            go.transform.localPosition = new Vector3(0f, -28f, z);
            var u = go.AddComponent<Updraft>();
            var glow = Part("Column", go.transform, Save("Updraft", Cross(u.radius * 2f, u.height + 6f)), Mat("Vertigo/Glow", "Updraft", m => { m.SetFloat("_Shape", 2f); m.SetColor("_Color", new Color(0.10f, 0.42f, 0.44f)); }));
            glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var ps = Particles("Wind", (p, main, r) =>
            {
                StreakSetup(p, main, r);
                main.startLifetime = 2.6f;
                main.startSpeed = new ParticleSystem.MinMaxCurve(13f, 18f);
                main.startSize = 0.07f;
                main.startColor = new Color(0.75f, 1f, 1f, 0.7f);
                main.prewarm = true;
                var emission = p.emission; emission.enabled = true; emission.rateOverTime = 34f;
                var shape = p.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 0f;
                shape.radius = u.radius * 0.9f;
                shape.rotation = new Vector3(-90f, 0f, 0f);
            });
            ps.transform.SetParent(go.transform, false);
        }

        // Only for show, nothing to snag on.
        static void Post(Leg s, float x, float top, float z, float w)
        {
            float bottom = -70f - s.at.position.y;
            s.Box(new Vector3(x, (top + bottom) * 0.5f, z), new Vector3(w, top - bottom, w), Slate, solid: false);
        }

        static void Bar(Leg s, float y, float z)
        {
            var bar = Part("Swing Bar", s.at, Save("Bar", Tube(new[] { Vector3.left * 1.9f, Vector3.right * 1.9f }, 0.035f, 10)), Paint("Rail", new Color(0.92f, 0.30f, 0.14f), new Color(0.9f, 0.20f, 0.06f), 0.8f));
            bar.localPosition = new Vector3(0f, y, z);
            bar.gameObject.AddComponent<SwingBar>();
            foreach (float x in new[] { -1.9f, 1.9f }) Post(s, x, y + 0.2f, z, 0.2f);
        }

        static void Rail(Leg s, int id, params Vector3[] knots) => Rail(s, id, false, knots);

        static void Rail(Leg s, int id, bool hang, params Vector3[] knots)
        {
            var path = new List<Vector3>();
            for (int i = 0; i + 1 < knots.Length; i++)      // Catmull-Rom
            {
                Vector3 a = knots[Mathf.Max(i - 1, 0)], b = knots[i], c = knots[i + 1], d = knots[Mathf.Min(i + 2, knots.Length - 1)];
                int n = Mathf.CeilToInt(Vector3.Distance(b, c) / 0.5f);
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n;
                    path.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }
            path.Add(knots[^1]);
            var line = path.ToArray();
            float thick = hang ? 0.028f : 0.07f;
            var under = line.Select(p => p + Vector3.down * (hang ? 0f : thick)).ToArray();       // feet ride on top of the tube
            var rail = Part(hang ? "Zipline" : "Rail", s.at, Save("Rail" + id, Tube(under, thick, 10)), Paint("Rail", new Color(0.92f, 0.30f, 0.14f), new Color(0.9f, 0.20f, 0.06f), 0.8f));
            var ride = rail.gameObject.AddComponent<RailPath>();
            ride.points = line; ride.hang = hang;
            for (int i = 6; i < line.Length && !hang; i += 14) Post(s, under[i].x, under[i].y - 0.05f, under[i].z, 0.22f);
        }

        static GameObject Pane(Leg s, float x, float y, float z, float w, float h)
        {
            var go = Quad("Pane", s.at, Mat("Vertigo/Glass", "Glass"));
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = new Vector3(w, h, 1f);
            go.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.2f);
            go.AddComponent<GlassGate>();
            return go;
        }

        static void Hook(Leg s, float x, float y, float z)
        {
            var go = new GameObject("Grapple Ring");
            go.transform.SetParent(s.at, false);
            go.transform.localPosition = new Vector3(x, y, z);
            var ring = Quad("Ring", go.transform, Mat("Vertigo/Glow", "Hook", m => m.SetColor("_Color", new Color(0.35f, 2.6f, 2.4f))));
            ring.GetComponent<MeshFilter>().sharedMesh = Save("RingQuad", Quad(2.6f));
            var core = Part("Core", go.transform, Save("Core", Lathe(Ball(0.34f, 0.34f), 20, false)), Paint("Core", new Color(0.12f, 0.16f, 0.24f), new Color(0.1f, 1.2f, 1.1f), 1f));
            core.localPosition = Vector3.zero;
            go.AddComponent<HookPoint>().ring = ring.GetComponent<Renderer>();
        }

        // Towers standing in the clouds, kept clear of the course.
        static void City(Transform course, List<Stage> stages)
        {
            var path = new List<Vector2>();
            for (int i = 0; i + 1 < stages.Count; i++)
                for (float t = 0f; t <= 1f; t += 0.05f)
                {
                    Vector3 p = Vector3.Lerp(stages[i].pad.position, stages[i + 1].pad.position, t);
                    path.Add(new Vector2(p.x, p.z));
                }
            Vector2 middle = Vector2.zero;
            foreach (var p in path) middle += p / path.Count;

            var rnd = new System.Random(11);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rnd.NextDouble());
            var mesh = new BoxMesh();
            var placed = new List<Vector3>();
            for (int tries = 0; tries < 4000 && placed.Count < 110; tries++)
            {
                float a = R(0f, Mathf.PI * 2f), r = 30f + 420f * Mathf.Pow(R(0f, 1f), 1.2f), w = R(9f, 26f);
                Vector2 at = middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float clear = float.MaxValue;
                foreach (var p in path) clear = Mathf.Min(clear, Vector2.Distance(p, at));
                if (clear < 26f + w * 0.8f || placed.Any(q => Vector2.Distance(new Vector2(q.x, q.y), at) < q.z + w + 6f)) continue;
                placed.Add(new Vector3(at.x, at.y, w));
                float top = R(-14f, 14f) + Mathf.Max(0f, R(-40f, 85f)) * Mathf.InverseLerp(30f, 160f, clear);
                Color tint = Color.Lerp(Ivory, Stone, R(0f, 1f)) * R(0.82f, 1f);
                var spin = Quaternion.Euler(0f, R(0f, 90f), 0f);
                float y = -75f, width = w;
                int tiers = 1 + rnd.Next(3);
                for (int t = 0; t < tiers; t++)     // stepped towers, each tier narrower than the last
                {
                    float to = Mathf.Lerp(y, top, t == tiers - 1 ? 1f : R(0.55f, 0.8f));
                    mesh.Add(new Vector3(at.x, (y + to) * 0.5f, at.y), new Vector3(width, to - y, width * R(0.7f, 1f)), spin, tint, Tower);
                    mesh.Add(new Vector3(at.x, to + 0.3f, at.y), new Vector3(width * 1.05f, 0.9f, width * 1.05f), spin, Slate, Plain);
                    y = to;
                    width *= R(0.55f, 0.8f);
                }
                if (R(0f, 1f) < 0.4f) mesh.Add(new Vector3(at.x, top + 7f, at.y), new Vector3(0.5f, 14f, 0.5f), spin, Slate, Plain);
            }
            var go = new GameObject("City").transform;
            go.SetParent(course, false);
            Show(go, mesh, "City");
        }

        static void Show(Transform at, BoxMesh mesh, string name)
        {
            at.gameObject.AddComponent<MeshFilter>().sharedMesh = Save(name, mesh.Bake());
            at.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat("Vertigo/Block", "Block");
        }

        // ------------------------------------------------------------------ runner

        static RunnerAvatar Avatar(RunnerMotor motor)
        {
            var go = new GameObject("Runner Body");
            var a = go.AddComponent<RunnerAvatar>();
            a.motor = motor;

            string path = Root + "/Models/Runner.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), go.transform);
            model.name = "Model";
            a.model = model.GetComponent<Animator>();
            a.model.applyRootMotion = false;
            a.model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.model.runtimeAnimatorController = VertigoMotion.Build(AssetDatabase.LoadAssetAtPath<GameObject>(path), out a.gaits);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMesh = Save("RunnerSkin", Painted(skin));
            skin.sharedMaterial = Mat("Vertigo/Suit", "Outfit");
            skin.updateWhenOffscreen = true;

            Material suit = Paint("Pack", new Color(0.085f, 0.10f, 0.19f), Color.black, 0.7f), pale = Paint("Pale", new Color(0.86f, 0.84f, 0.82f), Color.black, 0.5f);
            var cloth = Paint("Scarf", new Color(0.95f, 0.19f, 0.08f), new Color(0.20f, 0.03f, 0.01f), 0.2f, CullMode.Off);

            Transform On(HumanBodyBones bone, string name, Vector3 at, Mesh mesh, Material m)     // at is in the T pose, model space
            {
                var part = Part(name, model.transform, Save(name, mesh), m);
                part.localPosition = at;
                part.SetParent(a.model.GetBoneTransform(bone), true);
                return part;
            }
            Vector2[] P(params float[] v) { var p = new Vector2[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return p; }     // radius, height
            On(HumanBodyBones.UpperChest, "Pack", new Vector3(0f, 1.30f, -0.155f), Lathe(Ball(0.115f, 0.17f), 20, false, 1.15f, 0.55f), suit);
            On(HumanBodyBones.UpperChest, "Pack Light", new Vector3(0f, 1.38f, -0.215f), Lathe(Ball(0.05f, 0.012f), 14, false, 1f, 0.4f), Paint("Pack Light", new Color(0.05f, 0.3f, 0.32f), new Color(0.25f, 2.1f, 2f), 1f));
            On(HumanBodyBones.Neck, "Scarf Wrap", new Vector3(0f, 1.475f, -0.012f), Lathe(P(0.060f, -0.045f, 0.098f, -0.04f, 0.112f, -0.012f, 0.100f, 0.014f, 0.106f, 0.034f, 0.088f, 0.058f, 0.056f, 0.056f), 24, false, 1.05f, 1f), cloth);

            a.canopy = Part("Glider", go.transform, Save("Glider", Canopy()), Paint("Canopy", new Color(0.95f, 0.24f, 0.10f), new Color(0.12f, 0.02f, 0.01f), 0.4f, CullMode.Off));
            Part("Glider Lines", a.canopy, Save("Glider Lines", CanopyLines()), pale);
            a.canopy.gameObject.SetActive(false);

            var cape = new GameObject("Cape", typeof(MeshFilter), typeof(MeshRenderer));
            cape.transform.SetParent(go.transform, false);
            cape.GetComponent<MeshRenderer>().sharedMaterial = cloth;
            a.cape = cape.AddComponent<RunnerCape>();
            cape.SetActive(false);      // there to be worn, off by default
            return a;
        }

        // The skin with every vertex's T pose position in a second UV set, for the suit shader to paint by.
        static Mesh Painted(SkinnedMeshRenderer skin)
        {
            var mesh = Object.Instantiate(skin.sharedMesh);
            Matrix4x4 toRoot = skin.transform.root.worldToLocalMatrix * skin.bones[0].localToWorldMatrix * mesh.bindposes[0];
            mesh.SetUVs(1, mesh.vertices.Select(v => toRoot.MultiplyPoint3x4(v)).ToList());
            return mesh;
        }

        const float CanopySpan = 1.45f, CanopyRise = 1.35f;
        static Vector3 CanopyAt(float x, float z) =>       // x and z in -1..1; the fists are at the origin
            new Vector3(Mathf.Sin(x * 1.15f) / Mathf.Sin(1.15f) * CanopySpan, CanopyRise - 0.62f * x * x - 0.10f * z * z - 0.05f * Mathf.Abs(Mathf.Sin(x * Mathf.PI * 3f)), z * 0.52f * (1f - 0.35f * x * x) + 0.05f);

        static Mesh Canopy()
        {
            const int nx = 36, nz = 8;
            var pos = new List<Vector3>(); var tri = new List<int>();
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++) pos.Add(CanopyAt(i * 2f / nx - 1f, j * 2f / nz - 1f));
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++) { int k = j * (nx + 1) + i; tri.AddRange(new[] { k, k + nx + 1, k + 1, k + 1, k + nx + 1, k + nx + 2 }); }
            var m = new Mesh();
            m.SetVertices(pos); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static Mesh CanopyLines()
        {
            var parts = new List<CombineInstance>();
            foreach (float side in new[] { -1f, 1f })
                foreach (float x in new[] { 0.36f, 0.7f, 1f })
                    foreach (float z in new[] { -0.9f, 0.9f })
                    {
                        Vector3 from = new Vector3(side * 0.27f, 0f, 0f), to = CanopyAt(side * x, z);
                        parts.Add(new CombineInstance { mesh = Tube(new[] { from, to }, 0.006f, 5), transform = Matrix4x4.identity });
                    }
            var m = new Mesh();
            m.CombineMeshes(parts.ToArray());
            return m;
        }

        static TrailRenderer[] Trails(RunnerAvatar avatar)
        {
            var mat = LineMat("Trail", new Color(2.6f, 0.8f, 0.4f));
            var list = new List<TrailRenderer>();
            foreach (var (bone, w) in new[] { (HumanBodyBones.UpperChest, 0.42f), (HumanBodyBones.LeftFoot, 0.12f), (HumanBodyBones.RightFoot, 0.12f), (HumanBodyBones.LeftHand, 0.09f), (HumanBodyBones.RightHand, 0.09f) })
            {
                var go = new GameObject("Trail");
                go.transform.SetParent(avatar.model.GetBoneTransform(bone), false);
                var t = go.AddComponent<TrailRenderer>();
                t.sharedMaterial = mat;
                t.time = 0.28f;
                t.minVertexDistance = 0.08f;
                t.widthCurve = AnimationCurve.EaseInOut(0f, w, 1f, 0f);
                t.colorGradient = Fade(new Color(1f, 1f, 1f), w > 0.3f ? 0.28f : 0.8f);
                t.emitting = false;
                t.shadowCastingMode = ShadowCastingMode.Off;
                list.Add(t);
            }
            return list.ToArray();
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>Bevelled boxes merged into one mesh. Face coordinates and the pattern go to the shader in metres.</summary>
        class BoxMesh
        {
            readonly List<Vector3> _pos = new List<Vector3>(), _normal = new List<Vector3>();
            readonly List<Color> _color = new List<Color>();
            readonly List<Vector4> _face = new List<Vector4>(), _info = new List<Vector4>();
            readonly List<int> _tri = new List<int>();

            public void Add(Vector3 center, Vector3 size, Quaternion rot, Color tint, int pattern)
            {
                Vector3 half = size * 0.5f;
                float bevel = Mathf.Min(0.06f, Mathf.Min(half.x, half.y, half.z) * 0.4f), seed = _pos.Count % 977 * 0.37f;
                for (int f = 0; f < 6; f++)
                {
                    int axis = f / 2;
                    Vector3 up = Vector3.zero, right = Vector3.zero;
                    up[axis] = f % 2 == 0 ? 1f : -1f;
                    right[(axis + 1) % 3] = 1f;
                    Vector3 fwd = Vector3.Cross(up, right);
                    int start = _pos.Count;
                    for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        float A(int i) => i == 0 ? -1f : i == 3 ? 1f : 0f;
                        Vector3 corner = up + right * (x < 2 ? -1f : 1f) + fwd * (y < 2 ? -1f : 1f), n = (up + right * A(x) + fwd * A(y)).normalized;
                        Vector3 p = Vector3.Scale(corner, half - Vector3.one * bevel) + n * bevel;
                        _pos.Add(center + rot * p);
                        _normal.Add(rot * n);
                        _color.Add(tint);
                        // u runs along z on x faces, so running walls flow forwards
                        _face.Add(axis == 0 ? new Vector4(p.z, p.y, half.z, half.y) : axis == 1 ? new Vector4(p.x, p.z, half.x, half.z) : new Vector4(p.x, p.y, half.x, half.y));
                        _info.Add(new Vector4(pattern, seed, axis == 1 ? up.y : 0f, 0f));
                    }
                    for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++)
                    {
                        int i = start + y * 4 + x;
                        _tri.AddRange(new[] { i, i + 5, i + 4, i, i + 1, i + 5 });
                    }
                }
            }

            public Mesh Bake()
            {
                var m = new Mesh { indexFormat = _pos.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(_pos); m.SetNormals(_normal); m.SetColors(_color); m.SetUVs(0, _face); m.SetUVs(1, _info); m.SetTriangles(_tri, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static Vector2[] Ball(float r, float h, float lift = 0f) =>
            Enumerable.Range(0, 13).Select(i => { float a = Mathf.PI * i / 12f; return new Vector2(Mathf.Sin(a) * r, lift - Mathf.Cos(a) * h); }).ToArray();

        // Spin a (radius, height) profile. Along +y, or along +z for bones.
        static Mesh Lathe(Vector2[] profile, int around, bool alongZ, float wide = 1f, float deep = 1f)
        {
            var pos = new List<Vector3>(); var tri = new List<int>();
            int ring = around + 1;
            foreach (var p in profile)
                for (int i = 0; i <= around; i++)
                {
                    float a = Mathf.PI * 2f * i / around;
                    var v = new Vector3(Mathf.Cos(a) * p.x * wide, p.y, Mathf.Sin(a) * p.x * deep);
                    pos.Add(alongZ ? new Vector3(v.x, -v.z, v.y) : v);
                }
            for (int j = 0; j < profile.Length - 1; j++)
                for (int i = 0; i < around; i++)
                {
                    int k = j * ring + i;
                    tri.AddRange(new[] { k, k + ring, k + ring + 1, k, k + ring + 1, k + 1 });
                }
            var m = new Mesh();
            m.SetVertices(pos);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            var n = m.normals;
            for (int j = 0; j < profile.Length; j++)      // weld the seam
            {
                int a = j * ring, b = a + around;
                n[a] = n[b] = (n[a] + n[b]).normalized;
            }
            for (int i = 0; i < ring; i++)               // and the poles
            {
                if (profile[0].x < 1e-4f) n[i] = alongZ ? Vector3.back : Vector3.down;
                if (profile[^1].x < 1e-4f) n[n.Length - 1 - i] = alongZ ? Vector3.forward : Vector3.up;
            }
            m.normals = n;
            m.RecalculateBounds();
            return m;
        }

        static Mesh Tube(Vector3[] path, float radius, int around)
        {
            var pos = new List<Vector3>(); var normal = new List<Vector3>(); var tri = new List<int>();
            for (int j = 0; j < path.Length; j++)
            {
                Vector3 dir = (path[Mathf.Min(j + 1, path.Length - 1)] - path[Mathf.Max(j - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up, dir).normalized, up = Vector3.Cross(dir, side);
                for (int i = 0; i <= around; i++)
                {
                    float a = Mathf.PI * 2f * i / around;
                    Vector3 n = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    pos.Add(path[j] + n * radius);
                    normal.Add(n);
                    if (j == 0 || i == around) continue;
                    int k = j * (around + 1) + i, b = k - around - 1;
                    tri.AddRange(new[] { b, b + 1, k, b + 1, k + 1, k });
                }
            }
            var m = new Mesh();
            m.SetVertices(pos); m.SetNormals(normal); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Quad(float size)
        {
            float h = size * 0.5f;
            var m = new Mesh();
            m.SetVertices(new[] { new Vector3(-h, -h), new Vector3(h, -h), new Vector3(-h, h), new Vector3(h, h) });
            m.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToArray());
            m.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one });
            m.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
            return m;
        }

        static Mesh Cross(float w, float h)
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int k = 0; k < 3; k++)
            {
                Vector3 side = Quaternion.Euler(0f, k * 60f, 0f) * Vector3.right * (w * 0.5f);
                int s = pos.Count;
                pos.AddRange(new[] { -side, side, -side + Vector3.up * h, side + Vector3.up * h });
                uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one });
                tri.AddRange(new[] { s, s + 2, s + 1, s + 2, s + 3, s + 1 });
            }
            var m = new Mesh();
            m.SetVertices(pos); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh Shard()
        {
            var m = new Mesh();
            Vector3 a = new Vector3(-0.5f, -0.4f, 0f), b = new Vector3(0.45f, -0.25f, 0f), c = new Vector3(-0.05f, 0.6f, 0f);
            m.SetVertices(new[] { a, b, c });
            m.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back });
            m.SetUVs(0, new[] { Vector2.zero, Vector2.right, Vector2.up });
            m.SetTriangles(new[] { 0, 2, 1 }, 0);
            return m;
        }

        // ------------------------------------------------------------------ assets

        // Overwrites in place, so ids in the scene and in version control stay put.
        static Mesh Save(string name, Mesh mesh)
        {
            string path = $"{Gen}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            EditorUtility.SetDirty(old);
            return old;
        }

        static Material Mat(string shader, string name, System.Action<Material> setup = null)
        {
            string path = $"{Gen}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            setup?.Invoke(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Paint(string name, Color color, Color glow, float rim, CullMode cull = CullMode.Back) => Mat("Vertigo/Runner", name, m =>
        {
            m.SetColor("_Color", color); m.SetColor("_Glow", glow); m.SetFloat("_Rim", rim); m.SetFloat("_Cull", (float)cull);
        });

        static Material LineMat(string name, Color color) => Mat("Vertigo/Glow", name, m => { m.SetFloat("_Shape", 4f); m.SetColor("_Color", color); });

        static Transform Part(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        static GameObject Quad(string name, Transform parent, Material mat)
        {
            var go = Part(name, parent, Save("Quad", Quad(1f)), mat).gameObject;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static LineRenderer Line(string name, Transform parent, float w0, float w1, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = mat;
            l.widthCurve = AnimationCurve.Linear(0f, w0, 1f, w1);
            l.positionCount = 0;
            l.shadowCastingMode = ShadowCastingMode.Off;
            return l;
        }

        static Gradient Fade(Color c, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) }, new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static ParticleSystem Particles(string name, System.Action<ParticleSystem, ParticleSystem.MainModule, ParticleSystemRenderer> setup)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.playOnAwake = true;        // emission is off; it has to be running for Emit to simulate
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            setup(ps, main, r);
            return ps;
        }

        static Material Speck(string name, int shape, float add) => Mat("Vertigo/Particle", name, m => { m.SetFloat("_Shape", shape); m.SetFloat("_Add", add); });

        static void Grow(ParticleSystem ps, AnimationCurve c) { var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, c); }
        static void Out(ParticleSystem ps, float hold = 0f)
        {
            var c = ps.colorOverLifetime; c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            c.color = g;
        }
        static void Drag(ParticleSystem ps, float k) { var d = ps.limitVelocityOverLifetime; d.enabled = true; d.drag = k; d.limit = 200f; }

        static void DustSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.maxParticles = 600;
            Drag(ps, 4f);
            Grow(ps, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.7f));
            Out(ps);
            r.sharedMaterial = Speck("Dust", 0, 0f);
        }

        static void SparkSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.gravityModifier = 1.4f;
            main.maxParticles = 800;
            Grow(ps, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 1.2f;
            r.sharedMaterial = Speck("Spark", 0, 1f);
        }

        static void RingSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            main.startLifetime = 0.38f;
            main.startRotation3D = true;
            main.maxParticles = 40;
            Grow(ps, new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 3.5f), new Keyframe(1f, 1f, 0f, 0f)));
            Out(ps);
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Save("Quad", Quad(1f));
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = Speck("Ring", 1, 0.7f);
        }

        static void StreakSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            main.startLifetime = 0.28f;
            main.startSize = 0.035f;
            main.maxParticles = 200;
            Out(ps);
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.16f;
            r.lengthScale = 1f;
            r.sharedMaterial = Speck("Streak", 0, 0.5f);
        }

        static void ShardSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
            main.startRotation3D = true;
            main.gravityModifier = 1.6f;
            main.startColor = new Color(0.45f, 1.1f, 1.2f, 0.75f);
            main.maxParticles = 600;
            var spin = ps.rotationOverLifetime;
            spin.enabled = spin.separateAxes = true;
            spin.x = spin.y = spin.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            Grow(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Save("Shard", Shard());
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = Speck("Shard", 2, 0f);
        }

        static void ConfettiSetup(ParticleSystem ps, ParticleSystem.MainModule main, ParticleSystemRenderer r)
        {
            ShardSetup(ps, main, r);
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 17f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 0.5f;
            var g = new Gradient { mode = GradientMode.Fixed };
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.25f, 0.1f), 0.3f), new GradientColorKey(new Color(0.1f, 0.85f, 0.8f), 0.6f), new GradientColorKey(new Color(1f, 0.7f, 0.1f), 1f) }, new[] { new GradientAlphaKey(1f, 0f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 3f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            Drag(ps, 1.2f);
        }

        static VolumeProfile Profile()
        {
            string path = Gen + "/VertigoPostFX.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.66f);
            bloom.highQualityFiltering.Override(true);
            p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var color = p.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f);
            color.contrast.Override(8f);
            color.saturation.Override(12f);
            var vignette = p.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            return p;
        }

        // ------------------------------------------------------------------ HUD

        static void Hud(Camera cam, RunnerMotor motor, RunnerInput input, VertigoGame game)
        {
            var root = new GameObject("HUD");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;      // drawn after tone mapping, so the text stays crisp
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var white = new Color(0.96f, 0.96f, 0.98f);
            Vector2 bl = Vector2.zero, tl = Vector2.up, tr = Vector2.one, br = Vector2.right, mid = Vector2.one * 0.5f;

            Text T(Transform parent, string name, int size, TextAnchor anchor, Vector2 corner, Vector2 at, FontStyle style = FontStyle.Normal)
            {
                var t = new GameObject(name).AddComponent<Text>();
                t.transform.SetParent(parent, false);
                t.font = font; t.fontSize = size; t.fontStyle = style; t.color = white; t.alignment = anchor;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = corner;
                t.rectTransform.anchoredPosition = at;
                t.rectTransform.sizeDelta = new Vector2(400f, size * 1.3f);
                var s = t.gameObject.AddComponent<Outline>();
                s.effectColor = new Color(0.03f, 0.05f, 0.13f, 0.75f);
                s.effectDistance = Vector2.one * Mathf.Max(1.4f, size / 45f);
                return t;
            }
            Image Panel(Transform parent, string name, Vector2 corner, Vector2 at, Vector2 size, Color c)
            {
                var img = new GameObject(name).AddComponent<Image>();
                img.transform.SetParent(parent, false);
                img.color = c;
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = corner;
                img.rectTransform.anchoredPosition = at;
                img.rectTransform.sizeDelta = size;
                return img;
            }

            var hud = root.AddComponent<VertigoHUD>();
            hud.motor = motor; hud.input = input; hud.game = game; hud.canvas = canvas; hud.view = cam;
            var top = root.transform;
            var shade = new Color(0.03f, 0.045f, 0.11f, 0.72f);
            hud.title = T(top, "Stage", 64, TextAnchor.UpperLeft, tl, new Vector2(64f, -48f), FontStyle.Bold);
            hud.hint = T(top, "Hint", 25, TextAnchor.UpperLeft, tl, new Vector2(67f, -126f));
            hud.clock = T(top, "Clock", 52, TextAnchor.UpperRight, tr, new Vector2(-64f, -48f), FontStyle.Bold);
            hud.best = T(top, "Best", 22, TextAnchor.UpperRight, tr, new Vector2(-66f, -112f));

            hud.speed = T(top, "Speed", 84, TextAnchor.LowerLeft, bl, new Vector2(64f, 76f), FontStyle.Bold);
            hud.state = T(top, "State", 25, TextAnchor.LowerLeft, bl, new Vector2(68f, 172f), FontStyle.Bold);
            var track = Panel(top, "Speed track", bl, new Vector2(68f, 60f), new Vector2(300f, 7f), shade);
            var fill = Panel(track.transform, "Speed fill", bl, Vector2.zero, Vector2.zero, new Color(1f, 0.45f, 0.25f));
            hud.bar = fill.rectTransform;
            hud.bar.anchorMin = hud.bar.offsetMin = hud.bar.offsetMax = Vector2.zero;

            var list = new (string action, string what)[] { ("move", "Run"), ("jump", "Jump"), ("jump", "Double jump"), ("dash", "Dash"), ("slide", "Slide"), ("move", "Wall run"), ("jump", "Wall jump"), ("move", "Ledge"), ("hook", "Grapple"), ("move", "Vault"), ("slam", "Slam"), ("jump", "Glide"), ("move", "Rail grind"), ("slide", "Landing roll"), ("move", "Wall climb"), ("move", "Swing bar"), ("move", "Zipline") };
            const float row = 33f, width = 330f;
            var box = Panel(top, "Controls", br, new Vector2(-64f, 60f), new Vector2(width, list.Length * row + 60f), shade).transform;
            hud.rows = list.Select((l, i) =>
            {
                float y = -12f - i * row;
                var r = new VertigoHUD.Row { action = l.action, what = l.what };
                r.glow = Panel(box, "Glow", tl, new Vector2(0f, y), new Vector2(width, row), Color.clear);
                r.label = T(box, l.what, 21, TextAnchor.MiddleLeft, tl, new Vector2(20f, y - 4f));
                r.label.text = l.what;
                r.key = T(box, "Key", 19, TextAnchor.MiddleRight, tr, new Vector2(-20f, y - 5f), FontStyle.Bold);
                return r;
            }).ToArray();
            var foot = T(box, "Other keys", 14, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0f, 12f));
            foot.text = "R checkpoint    BACKSPACE restart    H hide";
            foot.color = new Color(1f, 1f, 1f, 0.65f);

            hud.prompt = T(top, "Prompt", 24, TextAnchor.MiddleCenter, mid, Vector2.zero, FontStyle.Bold);
            hud.finish = T(top, "Finish", 120, TextAnchor.MiddleCenter, mid, new Vector2(0f, 130f), FontStyle.Bold);
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 5;
        }
    }
}
