using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace Vertigo.EditorTools
{
    /// <summary>
    /// Makes the runner's clips and the Animator Controller that plays them. Running, leaping, falling, landing and
    /// stumbling are cut from recorded motion; moves nobody recorded are posed here. Both end up as ordinary humanoid
    /// clips, with FootL and FootR curves that say when a foot carries weight.
    /// </summary>
    public static class VertigoMotion
    {
        const string Root = "Assets/Vertigo", Dir = Root + "/Animation";
        public const string ControllerPath = Dir + "/Runner.controller";
        const float Fps = 60f;

        struct Pose
        {
            public Vector3 hips, footL, footR, handL, handR;    // hands are relative to the hips, in torso space
            public Vector3 spine;                               // torso pitch, yaw, roll in degrees
            public Vector3 body;                                // whole-body pitch, yaw, roll about the hips

            public static Pose Lerp(in Pose a, in Pose b, float t) => new Pose
            {
                hips = Vector3.Lerp(a.hips, b.hips, t), footL = Vector3.Lerp(a.footL, b.footL, t), footR = Vector3.Lerp(a.footR, b.footR, t),
                handL = Vector3.Lerp(a.handL, b.handL, t), handR = Vector3.Lerp(a.handR, b.handR, t),
                spine = Vector3.Lerp(a.spine, b.spine, t), body = Vector3.Lerp(a.body, b.body, t),
            };
        }

        // A smooth way through poses at given times, never stopping at one.
        static Pose Through(float t, params (float at, Pose pose)[] key)
        {
            int i = 0;
            while (i < key.Length - 2 && t > key[i + 1].at) i++;
            var (t1, p1) = key[i]; var (t2, p2) = key[i + 1];
            var (t0, p0) = key[Mathf.Max(i - 1, 0)]; var (t3, p3) = key[Mathf.Min(i + 2, key.Length - 1)];
            float d = t2 - t1, u = Mathf.Clamp01((t - t1) / d), h1 = u * (1f - u) * (1f - u) * d, h2 = u * u * (u - 1f) * d, s = u * u * (3f - 2f * u);
            Vector3 Mix(Func<Pose, Vector3> f)
            {
                Vector3 a = f(p1), b = f(p2);
                return Vector3.Lerp(a, b, s) + (t2 > t0 ? (b - f(p0)) / (t2 - t0) : Vector3.zero) * h1 + (t3 > t1 ? (f(p3) - a) / (t3 - t1) : Vector3.zero) * h2;
            }
            return new Pose { hips = Mix(p => p.hips), footL = Mix(p => p.footL), footR = Mix(p => p.footR), handL = Mix(p => p.handL), handR = Mix(p => p.handR), spine = Mix(p => p.spine), body = Mix(p => p.body) };
        }

        static RunnerSkeleton S;
        static HumanPoseHandler _handler;
        static HumanPose _human;
        static PlayableGraph _graph;
        static Animator _model;

        static Transform B(HumanBodyBones b) => S[b];
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Bakes everything for this model. The gaits tell the avatar how fast each recorded run really is.</summary>
        public static AnimatorController Build(GameObject prefab, out RunnerAvatar.Gait[] gaits)
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(Root, "Animation");
            var go = Object.Instantiate(prefab);
            _model = go.GetComponent<Animator>();
            _model.applyRootMotion = false;
            _model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            S = new RunnerSkeleton(_model);
            _handler = new HumanPoseHandler(_model.avatar, go.transform);
            _graph = PlayableGraph.Create("Vertigo Bake");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            try { return Make(out gaits); }
            finally
            {
                _graph.Destroy();
                _handler.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ recorded motion

        static AnimationClipPlayable _playing;
        static AnimationPlayableOutput _output;

        static AnimationClip Take(string file, string name)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath($"{Root}/Models/Motion/{file}.fbx").OfType<AnimationClip>().First(c => c.name == name);
            if (_playing.IsValid()) _playing.Destroy();
            _playing = AnimationClipPlayable.Create(_graph, clip);
            if (!_output.IsOutputValid()) _output = AnimationPlayableOutput.Create(_graph, "Body", _model);
            _output.SetSourcePlayable(_playing);
            return clip;
        }

        static void Show(float at, float curl = 28f)
        {
            _playing.SetTime(at);
            _graph.Evaluate(0f);
            for (int k = 0; k < 2; k++) S.Curl(k, curl);
        }

        static void HipsAt(float y) => B(HumanBodyBones.Hips).position += Vector3.up * (y - B(HumanBodyBones.Hips).position.y);

        // Each foot comes down once a stride: keeps the longest stretch of the loop and drops the others.
        static void Longest(bool[] on)
        {
            int n = on.Length, best = 0, from = 0;
            for (int i = 0; i < n; i++)
            {
                int run = 0;
                while (run < n && on[(i + run) % n]) run++;
                if (run > best) { best = run; from = i; }
            }
            for (int i = 0; i < n; i++) on[(from + i) % n] = i < best;
        }

        // Sets a recorded stride on the floor, each foot by its own lowest point.
        static void Ground(Stride m)
        {
            B(HumanBodyBones.Hips).position += Vector3.up * (S.toeHeight - (m.low[0] + m.low[1]) * 0.5f);
            for (int k = 0; k < 2; k++) S.ReachLeg(k, B(HumanBodyBones.LeftFoot + k).position + Vector3.up * ((m.low[1 - k] - m.low[k]) * 0.5f), Vector3.forward);
        }

        static Vector3 Toe(int k) => B(HumanBodyBones.LeftToes + k).position;

        /// <summary>One stride of a looping take, starting where the left foot reaches furthest ahead.</summary>
        class Stride { public float start, length, speed; public float[] low; public bool[][] down; }

        static Stride Measure(AnimationClip clip)
        {
            int n = Mathf.RoundToInt(clip.length * Fps);
            var s = new Stride { length = clip.length, low = new[] { float.MaxValue, float.MaxValue }, down = new[] { new bool[n], new bool[n] } };
            var p = new Vector3[2, n];
            var low = s.low;        // the takes hold one foot higher than the other
            float far = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                Show(clip.length * i / n);
                for (int k = 0; k < 2; k++) { p[k, i] = Toe(k); low[k] = Mathf.Min(low[k], p[k, i].y); }
                if (p[0, i].z > far) { far = p[0, i].z; s.start = clip.length * i / n; }
            }
            // a foot carries weight while it is low and goes back with the floor
            float Back(int k, int i) => (p[k, (i + n - 1) % n].z - p[k, (i + 1) % n].z) * n / clip.length * 0.5f;
            var speeds = new List<float>();
            for (int k = 0; k < 2; k++) for (int i = 0; i < n; i++) if (p[k, i].y < low[k] + 0.03f && Back(k, i) > 0.3f) speeds.Add(Back(k, i));
            speeds.Sort();
            s.speed = speeds[speeds.Count / 2];
            int first = Mathf.RoundToInt(s.start / clip.length * n);
            for (int k = 0; k < 2; k++) for (int i = 0; i < n; i++) { int j = (i + first) % n; s.down[k][i] = p[k, j].y < low[k] + 0.07f && Back(k, j) > s.speed * 0.6f; }
            foreach (var d in s.down) Longest(d);
            Debug.Log($"[Vertigo] {clip.name}: {s.speed:F2} m/s, {s.length:F2} s a stride, feet down {s.down[0].Count(d => d) * 100 / n}% and {s.down[1].Count(d => d) * 100 / n}% of it, lowest toes {low[0]:F3} {low[1]:F3} (rest {S.toeHeight:F3})");
            return s;
        }

        // ------------------------------------------------------------------ posing

        static void Apply(in Pose p, bool flat = false, bool sole = false, float curl = 28f, float see = 0.75f, Quaternion? spin = null, bool floor = false)
        {
            Vector3 pivot = Vector3.up * (floor ? 0f : p.hips.y), bend = p.spine;
            Quaternion body = Quaternion.Euler(p.body) * (spin ?? Quaternion.identity);
            Vector3 World(Vector3 q) => body * (q - pivot) + pivot;
            Quaternion torso = body * Quaternion.Euler(bend), pelvis = body * Quaternion.Euler(bend.x * 0.3f, -bend.y * 0.6f, bend.z * 0.3f);
            S.Turn(HumanBodyBones.Hips, pelvis);
            B(HumanBodyBones.Hips).position = World(p.hips) + pelvis * S.hipsOffset;
            S.Turn(HumanBodyBones.Spine, Quaternion.Slerp(pelvis, torso, 0.35f));
            S.Turn(HumanBodyBones.Chest, Quaternion.Slerp(pelvis, torso, 0.7f));
            S.Turn(HumanBodyBones.UpperChest, torso);
            S.Turn(HumanBodyBones.Neck, Quaternion.Slerp(torso, Quaternion.identity, see * 0.6f));
            S.Turn(HumanBodyBones.Head, Quaternion.Slerp(torso, Quaternion.identity, see));
            for (int k = 0; k < 2; k++)
            {
                Leg(k, World(k == 0 ? p.footL : p.footR), body, floor, sole);
                Arm(k, World(p.hips) + torso * (k == 0 ? p.handL : p.handR), torso, flat, curl);
            }
        }

        static void Leg(int k, Vector3 foot, Quaternion body, bool floor, bool sole)
        {
            HumanBodyBones thigh = HumanBodyBones.LeftUpperLeg + k, shin = HumanBodyBones.LeftLowerLeg + k;
            Vector3 hip = B(thigh).position, pole = body * V(k == 0 ? -0.12f : 0.12f, 0.2f, 1f), ahead = body * Vector3.forward;
            if (floor || sole) foot.y += 0.02f;
            Vector3 knee = RunnerSkeleton.Bend(hip, ref foot, S.thigh, S.shin, pole);
            Vector3 hinge = Vector3.Cross(foot - hip, pole);     // roll comes from the hinge: a raised thigh points along the pole itself
            S.Aim(thigh, Vector3.down, Vector3.forward, knee - hip, Vector3.Cross(hinge, knee - hip));
            S.Aim(shin, Vector3.down, Vector3.forward, foot - knee, Vector3.Cross(hinge, foot - knee));
            Vector3 down = (foot - knee).normalized;
            Quaternion flat = floor ? Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, Vector3.up), Vector3.up) : sole ? body : Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, down).normalized + down * 0.45f, -down);
            S.Turn(HumanBodyBones.LeftFoot + k, flat);
            S.Turn(HumanBodyBones.LeftToes + k, flat);
        }

        static void Arm(int k, Vector3 hand, Quaternion torso, bool flat, float curl)
        {
            float side = k == 0 ? -1f : 1f;
            HumanBodyBones upper = HumanBodyBones.LeftUpperArm + k, fore = HumanBodyBones.LeftLowerArm + k, wrist = HumanBodyBones.LeftHand + k;
            Vector3 rest = Vector3.right * side;
            // the collar bone gives a little when the arm goes up
            Vector3 reach = Quaternion.Inverse(torso) * (hand - B(upper).position);
            S.Turn(HumanBodyBones.LeftShoulder + k, torso * Quaternion.Euler(0f, 0f, side * Mathf.Clamp(reach.y * 40f, -6f, 22f)));
            Vector3 shoulder = B(upper).position;
            float raised = Mathf.InverseLerp(-0.1f, 0.4f, reach.y);
            Vector3 pole = torso * Vector3.Lerp(V(side * 0.45f, -0.5f, -1f), V(side, -0.35f, -0.35f), raised);
            Vector3 elbow = RunnerSkeleton.Bend(shoulder, ref hand, S.upperArm, S.forearm, pole);
            Vector3 hinge = Vector3.Cross(hand - shoulder, pole), fold = Vector3.Cross(hinge, hand - elbow);
            S.Aim(upper, rest, Vector3.back, elbow - shoulder, Vector3.Cross(hinge, elbow - shoulder));
            S.Aim(fore, rest, Vector3.back, hand - elbow, fold);
            if (flat) S.Aim(wrist, rest, Vector3.back, Vector3.forward - Vector3.up * 0.1f, Vector3.right * side);
            else S.Aim(wrist, rest, Vector3.back, hand - elbow + torso * Vector3.forward * (S.forearm * 0.2f), fold);
            S.Curl(k, flat ? 14f : curl);
        }

        // Lets a rolling body rest on whatever part of it is lowest.
        static void Rest()
        {
            float low = float.MaxValue;
            void Part(HumanBodyBones b, float r) { if (B(b) != null) low = Mathf.Min(low, B(b).position.y - r); }
            Part(HumanBodyBones.Hips, 0.12f); Part(HumanBodyBones.Spine, 0.13f); Part(HumanBodyBones.UpperChest, 0.15f); Part(HumanBodyBones.Neck, 0.10f); Part(HumanBodyBones.Head, 0.11f);
            for (int k = 0; k < 2; k++)
            {
                Part(HumanBodyBones.LeftUpperArm + k, 0.08f); Part(HumanBodyBones.LeftLowerLeg + k, 0.06f); Part(HumanBodyBones.LeftFoot + k, 0.08f); Part(HumanBodyBones.LeftToes + k, 0.03f);
            }
            B(HumanBodyBones.Hips).position -= Vector3.up * low;
        }

        static readonly Pose Stand = new Pose
        {
            hips = V(0f, 0.92f, 0f), footL = V(-0.12f, 0.08f, 0f), footR = V(0.12f, 0.08f, 0f),
            handL = V(-0.27f, 0.04f, 0.06f), handR = V(0.27f, 0.04f, 0.06f), spine = V(5f, 0f, 0f),
        };

        static readonly Pose Tuck = new Pose
        {
            hips = V(0f, 0.40f, 0f), footL = V(-0.11f, 0.12f, 0.16f), footR = V(0.11f, 0.09f, 0.10f),
            handL = V(-0.2f, 0.08f, 0.36f), handR = V(0.2f, 0.08f, 0.36f), spine = V(52f, 0f, 0f),
        };

        static Pose Raised(Pose p, float by) { var up = Vector3.up * by; p.hips += up; p.footL += up; p.footR += up; return p; }
        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

        // ------------------------------------------------------------------ clips

        static readonly string[] Muscle = HumanTrait.MuscleName.Select(m =>
        {
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                    if (m.StartsWith($"{side} {finger} ")) return $"{side}Hand.{finger}.{m.Substring(side.Length + finger.Length + 2)}";
            return m;
        }).ToArray();

        /// <summary>Writes what pose(t) does to the model, with t from 0 to 1, as a humanoid clip.</summary>
        static AnimationClip Bake(string name, float length, bool loop, Action<float> pose, Func<int, float, bool> down = null)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(length * Fps));
            int curves = Muscle.Length + 7;
            var value = new float[curves + 2][];
            for (int c = 0; c < value.Length; c++) value[c] = new float[n + 1];
            Quaternion last = Quaternion.identity;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                pose(loop && i == n ? 0f : t);
                _handler.GetHumanPose(ref _human);
                Quaternion q = _human.bodyRotation;
                if (i > 0 && Quaternion.Dot(q, last) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                last = q;
                for (int m = 0; m < Muscle.Length; m++) value[m][i] = _human.muscles[m];
                for (int c = 0; c < 3; c++) value[Muscle.Length + c][i] = _human.bodyPosition[c];
                for (int c = 0; c < 4; c++) value[Muscle.Length + 3 + c][i] = q[c];
                for (int k = 0; k < 2; k++) value[curves + k][i] = down != null && down(k, loop ? t % 1f : t) ? 1f : 0f;
            }

            for (int m = 0; m < Muscle.Length; m++)
                for (int i = 1; i <= n; i++)
                    if (!Muscle[m].Contains("Foot Twist") && Mathf.Abs(value[m][i] - value[m][i - 1]) > 0.6f) { Debug.LogError($"[Vertigo] {name}: {Muscle[m]} jumps from {value[m][i - 1]:F2} to {value[m][i]:F2} at {i / (float)n:F2}"); break; }

            var clip = new AnimationClip { name = name, frameRate = Fps };
            string[] root = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w", "FootL", "FootR" };
            for (int c = 0; c < value.Length; c++)
            {
                if (c >= curves && down == null) break;
                clip.SetCurve("", typeof(Animator), c < Muscle.Length ? Muscle[c] : root[c - Muscle.Length], Curve(value[c], length, c >= curves));
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlendOrientation = settings.loopBlendPositionY = settings.loopBlendPositionXZ = true;     // the motor moves the runner, the clip only poses
            settings.keepOriginalOrientation = settings.keepOriginalPositionY = settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            string path = $"{Dir}/{name}.anim";
            var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (old == null) { AssetDatabase.CreateAsset(clip, path); return clip; }
            EditorUtility.CopySerialized(clip, old);
            EditorUtility.SetDirty(old);
            return old;
        }

        // Straight lines through as few keys as stay close to the samples.
        static AnimationCurve Curve(float[] v, float length, bool exact)
        {
            var at = new List<int> { 0 };
            float slack = exact ? 0f : 0.002f;
            int n = v.Length - 1;
            for (int from = 0; from < n;)
            {
                int to = from + 1;
                for (; to < n; to++)
                {
                    bool fits = true;
                    for (int i = from + 1; i <= to && fits; i++) fits = Mathf.Abs(Mathf.Lerp(v[from], v[to + 1], (i - from) / (float)(to + 1 - from)) - v[i]) <= slack;
                    if (!fits) break;
                }
                at.Add(to);
                from = to;
            }
            var keys = new Keyframe[at.Count];
            for (int i = 0; i < keys.Length; i++)
            {
                float Slope(int a, int b) => (v[at[b]] - v[at[a]]) * n / ((at[b] - at[a]) * length);
                float into = i > 0 ? Slope(i - 1, i) : 0f, onward = i < keys.Length - 1 ? Slope(i, i + 1) : 0f;
                keys[i] = new Keyframe(at[i] * length / n, v[at[i]], into, onward);
            }
            return new AnimationCurve(keys);
        }

        static AnimationClip Still(string name, Pose p, float curl = 28f) => Bake(name, 0.1f, true, _ => Apply(p, curl: curl));

        // ------------------------------------------------------------------ controller

        static AnimatorController Make(out RunnerAvatar.Gait[] gaits)
        {
            const float tau = Mathf.PI * 2f;
            bool Both(int k, float t) => true;

            // ---- recorded: gaits
            AnimationClip Gait(string take, string name, out Stride s, float curl)
            {
                var clip = Take("Locomotion", take);
                var m = s = Measure(clip);
                return Bake(name, s.length, true, t =>
                {
                    Show(Mathf.Repeat(m.start + t * m.length, m.length), curl);
                    Ground(m);
                }, (k, t) => m.down[k][Mathf.Min((int)(t * m.down[k].Length + 0.5f), m.down[k].Length - 1)]);
            }
            var walk = Gait("Walk", "Walk", out var sWalk, 30f);
            // a crouch walks with the recorded feet under a posed back
            Pose low = new Pose
            {
                hips = V(0f, 0.58f, -0.16f), footL = V(-0.14f, 0.08f, 0.10f), footR = V(0.14f, 0.08f, -0.12f),
                handL = V(-0.24f, 0.24f, 0.34f), handR = V(0.24f, 0.24f, 0.34f), spine = V(58f, 0f, 0f),
            };
            var crouchWalk = Bake("Crouch Walk", sWalk.length, true, t =>
            {
                Show(Mathf.Repeat(sWalk.start + t * sWalk.length, sWalk.length));
                Ground(sWalk);
                float sway = Mathf.Cos(t * tau);
                Pose p = low;
                Quaternion[] foot = new Quaternion[4];
                p.footL = B(HumanBodyBones.LeftFoot).position;
                p.footR = B(HumanBodyBones.RightFoot).position;
                for (int k = 0; k < 4; k++) foot[k] = B(HumanBodyBones.LeftFoot + (k & 1) + (k > 1 ? HumanBodyBones.LeftToes - HumanBodyBones.LeftFoot : 0)).rotation;
                p.hips.y += 0.015f * Mathf.Cos(t * tau * 2f);
                p.handL.z -= 0.08f * sway; p.handR.z += 0.08f * sway;
                p.spine.y = -6f * sway;
                Apply(p);
                for (int k = 0; k < 4; k++) B(HumanBodyBones.LeftFoot + (k & 1) + (k > 1 ? HumanBodyBones.LeftToes - HumanBodyBones.LeftFoot : 0)).rotation = foot[k];
            }, (k, t) => sWalk.down[k][Mathf.Min((int)(t * sWalk.down[k].Length + 0.5f), sWalk.down[k].Length - 1)]);
            var crouch = Bake("Crouch", sWalk.length, true, t => { Pose p = low; p.hips.y += 0.006f * Mathf.Sin(t * tau); Apply(p, floor: true); }, Both);
            var jog = Gait("Jog", "Jog", out var sJog, 40f);
            var sprint = Gait("Sprint", "Sprint", out var sSprint, 50f);
            AnimationClip Along(string name, float side) => Bake(name, sSprint.length, true, t =>      // side: +1 with the wall on the right
            {
                Show(Mathf.Repeat(sSprint.start + t * sSprint.length, sSprint.length), 50f);
                Transform hips = B(HumanBodyBones.Hips);
                Quaternion lean = Quaternion.Euler(2f, 0f, side * 22f);
                Vector3 pivot = Vector3.up * 0.95f;
                hips.SetPositionAndRotation(pivot + lean * (hips.position - pivot), lean * hips.rotation);
                Quaternion torso = lean * Quaternion.Euler(14f, 0f, 0f);
                Arm(side > 0f ? 1 : 0, hips.position + torso * V(side * 0.50f, 0.56f, 0.14f), torso, false, 28f);      // trails along the wall
            }, (k, t) => sSprint.down[k][Mathf.Min((int)(t * sSprint.down[k].Length + 0.5f), sSprint.down[k].Length - 1)]);
            AnimationClip wallLeft = Along("Wall Run Left", -1f), wallRight = Along("Wall Run Right", 1f);
            gaits = new[]
            {
                new RunnerAvatar.Gait { at = 1.6f, speed = sWalk.speed, length = sWalk.length }, new RunnerAvatar.Gait { at = 3.2f, speed = sJog.speed, length = sJog.length },
                new RunnerAvatar.Gait { at = 4.5f, speed = sJog.speed, length = sJog.length }, new RunnerAvatar.Gait { at = 9f, speed = sSprint.speed, length = sSprint.length },
            };

            Take("Locomotion", "Sprint");
            var reachFoot = Bake("Reach", 0.1f, true, _ => { Show(sSprint.start, 50f); Ground(sSprint); });       // a landing foot, exactly where the run starts

            // ---- recorded: a jump off a box, cut into the moments a jump of any height needs
            Take("JumpDown", "Jmp_Dwn_Gps_Sprt_St");
            AnimationClip Moment(string name, float at) => Bake(name, 0.1f, true, _ => { Show(at); HipsAt(0.95f); });
            var air = new[] { (-12f, Moment("Fall Fast", 2.62f)), (-6.5f, Moment("Fall", 2.41f)), (-1f, Moment("Fall Start", 2.20f)), (0.5f, Moment("Leap Top", 0.80f)), (4.5f, Moment("Leap", 0.71f)), (9f, Moment("Leap Start", 0.62f)) };
            var again = Bake("Double Jump", 0.4f, false, t => { Show(0.56f + 0.24f * t); HipsAt(0.95f); });
            var idle = Bake("Idle", 7.8f, true, t => Show(4.95f + 0.5f * Mathf.Sin(t * tau)), Both);      // standing, shifting weight
            var land = Bake("Land", 0.96f, false, t => Show(2.74f + 0.96f * t), Both);
            Take("Stumble", "Psh_Stmb_Rcvr_Jog_Hv_anim1");
            var trip = Bake("Stumble", 0.81f, false, t => Show(2.5f + 1.1f * t), (k, t) => Toe(k).y < (sJog.low[0] + sJog.low[1]) * 0.5f + 0.03f);

            // ---- posed
            var slide = Bake("Slide", 1f, true, t => Apply(new Pose
            {
                hips = V(0f, 0.27f, -0.12f), footL = V(-0.13f, 0.16f, 0.76f), footR = V(0.12f, 0.08f, 0.42f),
                handL = V(-0.42f, 0.02f + 0.02f * Mathf.Sin(t * tau), -0.18f), handR = V(0.34f, 0.46f + 0.03f * Mathf.Cos(t * tau), 0.32f), spine = V(-34f, 14f, 1.5f * Mathf.Sin(t * tau)),
            }));
            var dash = Still("Dash", new Pose
            {
                hips = V(0f, 0.95f, 0f), footL = V(-0.1f, 0.12f, -0.22f), footR = V(0.1f, 0.30f, 0.02f),
                handL = V(-0.3f, 0.12f, -0.34f), handR = V(0.3f, 0.12f, -0.34f), spine = V(14f, 0f, 0f), body = V(48f, 0f, 0f),
            });
            var wallSlide = Still("Wall Slide", new Pose
            {
                hips = V(0f, 0.86f, -0.08f), footL = V(-0.14f, 0.40f, 0.30f), footR = V(0.14f, 0.12f, 0.30f),
                handL = V(-0.24f, 0.78f, 0.30f), handR = V(0.24f, 0.62f, 0.30f), spine = V(-6f, 0f, 0f),
            });
            var wallClimb = Bake("Wall Climb", tau / 21f, true, t =>       // two or three steps up it
            {
                float c = Mathf.Cos(t * tau);
                Apply(new Pose
                {
                    hips = V(0f, 0.90f, -0.16f), footL = V(-0.12f, 0.30f + 0.24f * c, 0.30f), footR = V(0.12f, 0.30f - 0.24f * c, 0.30f),
                    handL = V(-0.22f, 0.76f - 0.20f * c, 0.42f), handR = V(0.22f, 0.76f + 0.20f * c, 0.42f), spine = V(4f, 7f * c, 0f), body = V(-7f, 0f, 0f),
                });
            });
            Pose Hanging(float settle, float walkPhase, float drop) => new Pose
            {
                hips = V(0f, 0.86f - drop, -0.02f - settle * 0.4f), footL = V(-0.1f - walkPhase, 0.10f, 0.18f + settle), footR = V(0.1f - walkPhase, 0.20f, 0.24f + settle * 0.7f),
                handL = V(-0.24f, 1f, 0.3f), handR = V(0.24f, 1f, 0.3f),
            };
            var hang = Bake("Hang", 2f, false, t => { float s = t * 2f; Apply(Hanging(Mathf.Sin(s * 7f) * 0.13f * Mathf.Exp(-s * 2.2f), 0f, 0.05f * Mathf.Exp(-s * 6f))); });      // swings in and comes to rest
            var shimmy = Bake("Shimmy", 0.4f, true, t => Apply(Hanging(0f, 0.07f * Mathf.Sin(t * tau), 0.015f * Mathf.Cos(t * tau * 2f))));
            var mantle = Bake("Mantle", 1f, false, t =>        // pull, then a knee over the edge and push down, then stand
            {
                var pull = new Pose
                {
                    hips = V(0f, 0.86f, -0.05f), footL = V(-0.12f, 0.30f, 0.24f), footR = V(0.12f, 0.12f, 0.06f),
                    handL = V(-0.24f, 0.6f, 0.3f), handR = V(0.24f, 0.6f, 0.3f), spine = V(8f, 0f, 0f),
                };
                var press = new Pose
                {
                    hips = V(0f, 0.80f, -0.10f), footL = V(-0.14f, 0.50f, 0.30f), footR = V(0.12f, 0.06f, -0.16f),
                    handL = V(-0.24f, 0.05f, 0.3f), handR = V(0.24f, 0.05f, 0.3f), spine = V(48f, 0f, 0f),
                };
                var rise = new Pose
                {
                    hips = V(0f, 0.72f, -0.05f), footL = V(-0.13f, 0.08f, 0.22f), footR = V(0.12f, 0.12f, -0.22f),
                    handL = V(-0.28f, 0.05f, 0.24f), handR = V(0.28f, 0.05f, 0.20f), spine = V(32f, 0f, 0f),
                };
                Apply(Through(t, (0f, pull), (0.62f, press), (1f, rise)));
            });
            var vault = Bake("Vault", 1f, false, t =>          // up off one foot, a hand on it, legs through to the side, one foot reaches for the floor
            {
                Apply(Through(t,
                    (0f, new Pose
                    {
                        hips = V(0f, 0.90f, 0f), footL = V(-0.10f, 0.40f, 0.26f), footR = V(0.10f, 0.12f, -0.34f),
                        handL = V(-0.30f, 0.16f, -0.16f), handR = V(0.26f, 0.26f, 0.36f), spine = V(16f, 5f, 0f),
                    }),
                    (0.2f, new Pose
                    {
                        hips = V(0.02f, 0.74f, 0f), footL = V(-0.15f, 0.40f, 0.42f), footR = V(0.07f, 0.24f, -0.34f),
                        handL = V(-0.42f, 0.36f, 0.02f), handR = V(0.30f, 0.12f, 0.40f), spine = V(24f, 8f, 0f), body = V(4f, 0f, -14f),
                    }),
                    (0.42f, new Pose
                    {
                        hips = V(0.05f, 0.58f, -0.02f), footL = V(-0.16f, 0.24f, 0.52f), footR = V(0f, 0.30f, 0.06f),
                        handL = V(-0.50f, 0.46f, 0.12f), handR = V(0.32f, 0.02f, 0.12f), spine = V(24f, 6f, 0f), body = V(2f, 0f, -30f),
                    }),
                    (0.62f, new Pose
                    {
                        hips = V(0.03f, 0.66f, -0.02f), footL = V(-0.13f, 0.14f, 0.52f), footR = V(0.05f, 0.30f, 0.34f),
                        handL = V(-0.46f, 0.40f, 0.16f), handR = V(0.36f, 0.06f, -0.16f), spine = V(18f, 0f, 0f), body = V(-3f, 0f, -20f),
                    }),
                    (0.82f, new Pose
                    {
                        hips = V(0f, 0.82f, 0f), footL = V(-0.12f, 0.08f, 0.40f), footR = V(0.09f, 0.32f, 0.08f),
                        handL = V(-0.36f, 0.28f, 0.22f), handR = V(0.36f, 0.16f, -0.20f), spine = V(14f, -4f, 0f), body = V(0f, 0f, -7f),
                    }),
                    (1f, new Pose
                    {
                        hips = V(0f, 0.88f, 0f), footL = V(-0.11f, 0.06f, 0.34f), footR = V(0.10f, 0.36f, -0.22f),
                        handL = V(-0.30f, 0.20f, 0.24f), handR = V(0.32f, 0.18f, -0.20f), spine = V(14f, -5f, 0f),
                    })));
            });
            var grind = Bake("Grind", 5f, true, t =>           // side on, low, arms out for balance
            {
                float wobble = Mathf.Sin(t * tau * 5f) * 0.6f + Mathf.Sin(t * tau * 3f);
                Apply(new Pose
                {
                    hips = V(0f, 0.68f + 0.02f * wobble, 0f), footL = V(-0.30f, 0.09f, 0f), footR = V(0.27f, 0.09f, 0f),
                    handL = V(-0.62f, 0.52f + 0.07f * wobble, 0.10f), handR = V(0.60f, 0.62f - 0.07f * wobble, 0.05f),
                    spine = V(24f, -12f, 4f * wobble), body = V(0f, 78f, 2.5f * wobble),
                }, sole: true);
            });
            AnimationClip Zip(string name, float pitch) => Bake(name, tau / 3.4f, true, t =>       // both hands on the line, legs swept back by the wind
            {
                float swing = Mathf.Sin(t * tau) * 0.09f;
                Apply(new Pose
                {
                    hips = V(0f, 0.98f, 0f), footL = V(-0.09f, 0.22f, 0.04f + swing), footR = V(0.09f, 0.30f, 0.16f - swing),
                    handL = V(-0.1f, 1.1f, 0f), handR = V(0.1f, 1.1f, 0f), spine = V(4f, 0f, 0f), body = V(pitch, 0f, swing * 60f),
                }, curl: 80f);
            });
            AnimationClip Bar(string name, float whip) => Still(name, new Pose                      // the legs lag behind the swing, then whip through
            {
                hips = V(0f, 0.98f, -whip * 0.25f), footL = V(-0.09f, 0.24f, whip * 1.25f + 0.02f), footR = V(0.09f, 0.32f, whip * 1.1f - 0.12f),
                handL = V(-0.24f, 1.1f, whip * 0.25f), handR = V(0.24f, 1.1f, whip * 0.25f), spine = V(whip * 45f, 0f, 0f),
            }, 80f);
            AnimationClip Rope(string name, float kick) => Still(name, new Pose                     // hangs off the rope, legs trail or kick
            {
                hips = V(0f, 0.92f, 0f), footL = V(-0.1f, 0.22f, 0.12f + kick), footR = V(0.1f, 0.08f, -0.10f + kick),
                handL = V(-0.44f, 0.34f, -0.16f), handR = V(0.2f, 1f, 0.1f),
            }, 60f);
            AnimationClip Glide(string name, float pitch) => Bake(name, tau / 2.6f, true, t =>
            {
                float kick = Mathf.Sin(t * tau) * 0.05f;
                Apply(new Pose
                {
                    hips = V(0f, 0.95f, 0f), footL = V(-0.10f, 0.16f, -0.10f + kick), footR = V(0.10f, 0.24f, -0.20f - kick),
                    handL = V(-0.27f, 0.99f, 0.06f), handR = V(0.27f, 0.99f, 0.06f), spine = V(-6f, 0f, 0f), body = V(pitch, 0f, 0f),
                }, curl: 78f);
            });
            Pose ball = Raised(Tuck, 0.52f);
            var slam = Bake("Slam", 0.3f, false, t => Apply(Through(t, (0f, ball), (0.3f, ball), (0.55f, new Pose      // arms sweep out and up, not through the chest
            {
                hips = V(0f, 0.93f, 0f), footL = V(-0.12f, 0.58f, 0.22f), footR = V(0.11f, 0.42f, -0.02f),
                handL = V(-0.52f, 0.42f, 0.18f), handR = V(0.28f, 0.10f, 0.42f), spine = V(36f, -8f, 0f), body = V(4f, 0f, 0f),
            }), (0.85f, new Pose
            {
                hips = V(0f, 0.95f, 0f), footL = V(-0.13f, 0.50f, 0.26f), footR = V(0.11f, 0.20f, -0.16f),
                handL = V(-0.42f, 0.92f, -0.12f), handR = V(0.18f, 0.02f, 0.40f), spine = V(22f, -14f, 0f), body = V(8f, 0f, 0f),
            })), curl: 78f));
            var slamHit = Bake("Slam Hit", 0.1f, true, t => Apply(new Pose
            {
                hips = V(0f, 0.44f, -0.06f), footL = V(-0.17f, 0.08f, 0.24f), footR = V(0.15f, 0.13f, -0.32f),
                handL = V(-0.50f, 0.52f, -0.34f), handR = V(0.2f, 0f, 0.4f), spine = V(44f, 12f, 0f),
            }, floor: true), Both);
            var launch = Bake("Launch", 0.5f, false, t => Apply(Pose.Lerp(ball, Raised(Stand, 0.03f), Ease(0.8f, 1f, t)), see: 0f, spin: Quaternion.Euler(360f * Mathf.SmoothStep(0f, 1f, t), 0f, 0f)));
            var roll = Bake("Roll", 1f, false, t =>            // hands to the floor, over one shoulder, up on the feet
            {
                var reach = new Pose
                {
                    hips = V(0f, 0.62f, 0f), footL = V(-0.12f, 0.08f, 0.02f), footR = V(0.12f, 0.08f, -0.20f),
                    handL = V(-0.16f, 0.52f, 0.46f), handR = V(0.24f, 0.50f, 0.42f), spine = V(66f, 18f, 0f),
                };
                var up = new Pose
                {
                    hips = V(0f, 0.70f, 0f), footL = V(-0.12f, 0.10f, 0.16f), footR = V(0.12f, 0.12f, -0.20f),
                    handL = V(-0.26f, 0.10f, 0.28f), handR = V(0.28f, 0.10f, 0.10f), spine = V(36f, 0f, 0f),
                };
                Pose p = t < 0.7f ? Pose.Lerp(reach, Tuck, Ease(0.08f, 0.35f, t)) : Pose.Lerp(Tuck, up, Ease(0.8f, 1f, t));
                Apply(p, see: 0f, spin: Quaternion.AngleAxis(360f * Ease(0f, 0.92f, t), V(1f, 0f, 0.38f).normalized));
                Rest();
            });

            // ---- the state machine
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            else        // emptied rather than replaced, so it stays the same asset
            {
                foreach (var part in AssetDatabase.LoadAllAssetsAtPath(ControllerPath)) if (part != controller) Object.DestroyImmediate(part, true);
                controller.layers = new AnimatorControllerLayer[0];
                controller.parameters = new AnimatorControllerParameter[0];
                controller.AddLayer("Base Layer");
            }
            controller.AddParameter("Move", AnimatorControllerParameterType.Int);
            controller.AddParameter("Enter", AnimatorControllerParameterType.Trigger);
            foreach (string f in new[] { "Speed", "Stride", "Rise", "Side", "Swing", "Shimmy", "Ready", "Progress", "FootL", "FootR" }) controller.AddParameter(f, AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            int placed = 0;

            AnimatorState State(string name, Motion motion, float fade, int move, string rate = null, string time = null, string extra = null, bool above = false)
            {
                var s = machine.AddState(name, new Vector3(320f + 260f * (placed / 9), 60f * (placed % 9), 0f));
                placed++;
                s.motion = motion;
                if (rate != null) { s.speedParameterActive = true; s.speedParameter = rate; }
                if (time != null) { s.timeParameterActive = true; s.timeParameter = time; }
                if (move < 0) return s;
                var t = machine.AddAnyStateTransition(s);
                Fade(t, fade);
                t.canTransitionToSelf = move == (int)Move.Air ? false : move != (int)Move.Ground;
                t.AddCondition(AnimatorConditionMode.If, 0f, "Enter");
                t.AddCondition(AnimatorConditionMode.Equals, move, "Move");
                if (extra != null) t.AddCondition(above ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, 0.4f, extra);
                return s;
            }
            void Fade(AnimatorStateTransition t, float seconds)
            {
                t.hasFixedDuration = true;
                t.duration = seconds;
                t.hasExitTime = false;
                t.interruptionSource = TransitionInterruptionSource.Destination;        // never by what the state being left wants
                t.orderedInterruption = false;
            }
            void Go(AnimatorState from, AnimatorState to, float fade, float exit = -1f, string when = null, bool above = false, float limit = 0.4f)
            {
                var t = from.AddTransition(to);
                Fade(t, fade);
                if (exit >= 0f) { t.hasExitTime = true; t.exitTime = exit; }
                if (when != null) t.AddCondition(above ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, limit, when);
            }
            BlendTree Tree(string name, string by, params (float at, AnimationClip clip)[] of)
            {
                var tree = new BlendTree { name = name, blendParameter = by, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                foreach (var (at, clip) in of) tree.AddChild(clip, at);
                return tree;
            }

            var run = State("Run", Tree("Run", "Speed", (1.6f, walk), (3.2f, jog), (4.5f, jog), (9f, sprint)), 0.13f, (int)Move.Ground, "Stride", extra: "Speed", above: true);
            var stand = State("Idle", idle, 0.16f, (int)Move.Ground, extra: "Speed");
            machine.defaultState = stand;
            Go(stand, run, 0.14f, when: "Speed", above: true, limit: 0.5f);
            Go(run, stand, 0.2f, when: "Speed", limit: 0.35f);
            var landed = State("Land", land, 0.08f, RunnerAvatar.Land);
            var landing = State("Reach", reachFoot, 0f, -1);
            Go(landed, run, 0.2f, when: "Speed", above: true, limit: 1f);
            Go(landed, stand, 0.3f, 0.7f);
            var tripped = State("Stumble", trip, 0.08f, RunnerAvatar.Trip);
            Go(tripped, run, 0.25f, 0.7f);
            State("Crouch", Tree("Crouch", "Speed", (0f, crouch), (0.8f, crouchWalk)), 0.15f, (int)Move.Crouch, "Stride");
            var fly = State("Air", Tree("Air", "Rise", air), 0.13f, (int)Move.Air);
            var flip = State("Launch", launch, 0.05f, RunnerAvatar.Launch);
            Go(flip, fly, 0.15f, 0.85f);
            var second = State("Double Jump", again, 0.12f, RunnerAvatar.Again);
            Go(second, fly, 0.18f, 0.6f);
            State("Slide", slide, 0.16f, (int)Move.Slide);
            State("Dash", dash, 0.08f, (int)Move.Dash);
            State("Roll", roll, 0.1f, (int)Move.Roll, time: "Progress");
            var vaulted = State("Vault", vault, 0.1f, (int)Move.Vault, time: "Progress");
            Go(vaulted, landing, 0.12f, when: "Ready", above: true, limit: 0.5f);
            Go(vaulted, fly, 0.25f, when: "Progress", above: true, limit: 0.99f);
            Go(fly, landing, 0.14f, when: "Ready", above: true, limit: 0.5f);
            Go(landing, fly, 0.14f, when: "Ready", limit: 0.5f);
            State("Wall Run", Tree("Wall Run", "Side", (-1f, wallLeft), (1f, wallRight)), 0.13f, (int)Move.WallRun, "Stride");
            State("Wall Slide", wallSlide, 0.12f, (int)Move.WallSlide);
            State("Wall Climb", wallClimb, 0.11f, (int)Move.WallClimb);
            var hung = State("Hang", hang, 0.13f, (int)Move.Hang);
            var along = State("Shimmy", shimmy, 0f, -1);
            Go(hung, along, 0.12f, when: "Shimmy", above: true, limit: 0.25f);
            Go(along, hung, 0.2f, when: "Shimmy", limit: 0.2f);
            State("Mantle", mantle, 0.12f, (int)Move.Mantle, time: "Progress");
            State("Rope", Tree("Rope", "Swing", (-1f, Rope("Rope Back", -0.21f)), (1f, Rope("Rope Front", 0.21f))), 0.12f, (int)Move.Swing);
            State("Bar", Tree("Bar", "Swing", (-1f, Bar("Bar Back", -0.32f)), (1f, Bar("Bar Front", 0.32f))), 0.13f, (int)Move.Bar);
            State("Zipline", Tree("Zipline", "Speed", (5f, Zip("Zip Slow", 12f)), (16f, Zip("Zip Fast", 34f))), 0.14f, (int)Move.Zip);
            State("Grind", grind, 0.12f, (int)Move.Grind);
            State("Glide", Tree("Glide", "Speed", (0f, Glide("Glide Slow", 0f)), (12f, Glide("Glide Fast", 20f))), 0.15f, (int)Move.Glide);
            State("Slam", slam, 0.08f, (int)Move.Slam);
            State("Slam Hit", slamHit, 0.06f, RunnerAvatar.SlamHit);
            machine.anyStatePosition = new Vector3(0f, 240f, 0f);
            machine.entryPosition = new Vector3(0f, 0f, 0f);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
