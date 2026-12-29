using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Vertigo.EditorTools
{
    /// <summary>
    /// Plays the scene with simulated input and asserts what happens. Moves are checked one at a time in a bare
    /// arena, then a bot runs the whole course, then random input tries to break the collision.
    /// Menu: Tools > Vertigo. Under -batchmode each entry point quits with exit code 1 if anything failed.
    /// </summary>
    public static class VertigoCheck
    {
        const string Key = "Vertigo.Check", OutDir = "Recordings/Vertigo";
        const float Dt = RunnerMotor.Tick;

        [MenuItem("Tools/Vertigo/Check Moves")]
        static void MovesFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Moves(); }

        [MenuItem("Tools/Vertigo/Record Run")]
        static void RecordFromMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Record(); }

        public static void Moves() => Enter("moves");
        public static void BuildAndCheck() { VertigoBuilder.Build(); Enter("moves"); }
        public static void Preview() => Enter("record:10:640");
        public static void BuildAndPreview() { VertigoBuilder.Build(); Preview(); }
        public static void BuildAndRecord() { VertigoBuilder.Build(); Record(); }
        public static void Record() => Enter("record:30:1280");

        static void Enter(string what)
        {
            EditorSceneManager.OpenScene(VertigoBuilder.ScenePath);
            SessionState.SetString(Key, what);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            string what = SessionState.GetString(Key, "");
            SessionState.EraseString(Key);
            if (what == "") return;
            var parts = what.Split(':');
            var host = new GameObject("Vertigo Check").AddComponent<Host>();
            host.StartCoroutine(Guard(parts[0] == "moves" ? RunMoves() : RunRecord(int.Parse(parts[1]), int.Parse(parts[2]))));
        }

        class Host : MonoBehaviour { }

        // An exception inside a coroutine would otherwise leave a batch run hanging.
        static IEnumerator Guard(IEnumerator run)
        {
            _failed = 0;
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (Exception e) { Debug.LogException(e); _failed++; more = false; }
                if (!more) break;
                yield return run.Current;
            }
            Time.captureFramerate = 0;
            Debug.Log($"[Vertigo] Done, {_failed} failed");
            if (Application.isBatchMode) EditorApplication.Exit(_failed == 0 ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        static int _failed;
        static void Check(bool ok, string what)
        {
            if (!ok) _failed++;
            Debug.Log($"[Vertigo] {(ok ? "ok    " : "FAILED")} {what}");
        }

        // ------------------------------------------------------------------ moves, one at a time

        static RunnerMotor _m;
        static readonly List<GameObject> _props = new List<GameObject>();
        static List<string> _trace;
        static Func<string> _where;
        static readonly List<Beat> _beats = new List<Beat>();
        static readonly Vector3 Arena = new Vector3(3000f, 0f, 0f), F = Vector3.forward, R = Vector3.right;

        static GameObject Box(Vector3 center, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject("Prop");
            go.transform.SetPositionAndRotation(Arena + center, rot ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            _props.Add(go);
            return go;
        }

        static void Fresh(Vector3 start, bool floor = true)
        {
            foreach (var p in _props) Object.DestroyImmediate(p);
            _props.Clear();
            if (floor) Box(new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f));
            _m.Teleport(Arena + start, F);
            _beats.Clear();
        }

        static Vector3 At => _m.Position - Arena;

        /// <summary>Steps the motor for a while, or until the condition holds. Returns the seconds it took.</summary>
        static float Go(float seconds, Func<float, Intent> input, Func<bool> until = null)
        {
            Physics.SyncTransforms();
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int k = 0; k < n; k++)
            {
                _m.Step(input(k * Dt));
                if (until != null && until()) return (k + 1) * Dt;
            }
            return seconds;
        }

        static Intent Do(Vector3 move, bool jump = false, bool hold = false, bool dash = false, bool slide = false, bool slam = false) =>
            new Intent { move = move, look = F, jump = jump, jumpHeld = hold || jump, dash = dash, slideHeld = slide, slam = slam };

        static int Count(Beat b) => _beats.FindAll(x => x == b).Count;

        static IEnumerator RunMoves()
        {
            _m = Object.FindFirstObjectByType<RunnerMotor>();
            var game = Object.FindFirstObjectByType<VertigoGame>();
            yield return null;
            game.enabled = false;           // no respawns while testing
            _m.manual = true;
            _m.On += (b, p, k) => { _beats.Add(b); if (_trace != null) _trace.Add($"{b}{_where()}"); };

            Ground(); Jumps(); DashAndSlide(); Walls(); Ledges(); Grapple(); Vaults(); Slams(); Glides(); Rails(); Rolls(); Crouches(); Climbs(); Bars(); Zips(); Solid();
            foreach (var p in _props) Object.DestroyImmediate(p);
            _props.Clear();
            yield return null;
            Fuzz(game);
            yield return null;
            CourseDry(game);
            yield return Body(game);
            yield return Shown(game);
            yield return Devices(game);
        }

        static void Ground()
        {
            Fresh(Vector3.up * 0.1f);
            Go(0.3f, t => Do(Vector3.zero));
            Check(_m.State == Move.Ground, "settles on the ground");
            float run = Go(1f, t => Do(F), () => _m.FlatSpeed >= _m.runSpeed * 0.98f);
            Check(run > 0.3f && run < 0.6f, $"takes {run:F2} s to reach run speed");
            float sprint = Go(3f, t => Do(F), () => _m.FlatSpeed >= _m.sprintSpeed * 0.99f);
            Check(sprint > 0.8f && sprint < 2.6f, $"builds to a sprint in {sprint:F2} s more");
            float before = _m.FlatSpeed;
            float pull = 0f;
            Vector3 last = _m.Velocity;
            float turn = Go(1f, t => { if (t > 0f) pull = Mathf.Max(pull, Vector3.ProjectOnPlane(_m.Velocity - last, _m.Velocity).magnitude / Dt); last = _m.Velocity; return Do(R); }, () => Vector3.Angle(_m.Velocity, R) < 5f);
            Check(turn > 0.2f && turn < 0.5f && _m.FlatSpeed < before * 0.95f && _m.FlatSpeed > before * 0.6f && pull < _m.grip * 1.1f, $"turns 90 degrees in {turn:F2} s, never pulling more than {pull / 9.81f:F1} g, and keeps {_m.FlatSpeed / before:P0} of its speed");
            float back = Go(1f, t => Do(-R), () => Vector3.Dot(_m.Velocity, -R) > 4f);
            Check(back > 0.25f && back < 0.6f, $"reverses in {back:F2} s");
            Go(1f, t => Do(F));
            float stop = Go(1f, t => Do(Vector3.zero), () => _m.FlatSpeed < 0.05f);
            Check(stop > 0.2f && stop < 0.45f, $"stops in {stop:F2} s");

            // up a ramp, over the top and down the other side without leaving the ground
            Fresh(new Vector3(0f, 0.1f, 0f));
            Box(new Vector3(0f, 1.5f, 16f), new Vector3(8f, 1f, 14f), Quaternion.Euler(-20f, 0f, 0f));
            Box(new Vector3(0f, 1.5f, 29f), new Vector3(8f, 1f, 14f), Quaternion.Euler(20f, 0f, 0f));
            int air = 0;
            float top = 0f;
            Go(4.5f, t => { if (t > 0.2f && _m.State == Move.Air) { if (air++ == 0) Debug.Log($"[Vertigo]        left the ramp at {At}, {_m.Velocity}"); } top = Mathf.Max(top, At.y); return Do(F); });
            Check(top > 3f && At.z > 36f && air < 30, $"runs over a ramp {top:F1} m high, {air * Dt:F2} s in the air");
        }

        static float Hop(bool hold, bool twice)
        {
            Fresh(Vector3.up * 0.05f);
            Go(0.2f, t => Do(Vector3.zero));
            float top = 0f;
            Go(1.8f, t =>
            {
                top = Mathf.Max(top, At.y);
                bool second = twice && Mathf.Abs(t - 0.36f) < Dt * 0.5f;
                return Do(Vector3.zero, t < Dt * 0.5f || second, hold || t < 0.04f);
            });
            return top;
        }

        static void Jumps()
        {
            float full = Hop(true, false), tap = Hop(false, false), twice = Hop(true, true);
            Check(full > 1.7f && full < 2.1f, $"full jump rises {full:F2} m");
            Check(tap < full * 0.65f && tap > 0.5f, $"tapped jump rises {tap:F2} m");
            Check(twice > full + 1.4f, $"double jump rises {twice:F2} m");
            Check(Count(Beat.DoubleJump) == 1, "one double jump per airtime");

            foreach (float late in new[] { 0.08f, 0.25f })
            {
                Fresh(new Vector3(0f, 0.1f, -10f), false);
                Box(new Vector3(0f, -0.5f, -10f), new Vector3(8f, 1f, 20f));
                Go(3f, t => Do(F), () => _m.State == Move.Air && At.z > -0.5f);
                Go(late, t => Do(F));
                Go(0.05f, t => Do(F, t < Dt * 0.5f, true));
                if (late < 0.1f) Check(Count(Beat.Jump) == 1 && _m.AirJumps == 1, $"coyote: a jump {late:F2} s after the ledge is a ground jump, air jump kept");
                else Check(Count(Beat.Jump) == 0 && Count(Beat.DoubleJump) == 1, $"no coyote {late:F2} s after the ledge: it spends the air jump");
            }

            Fresh(new Vector3(0f, 3f, 0f));
            Go(2f, t => Do(Vector3.zero), () => At.y < 0.9f);
            Go(0.4f, t => Do(Vector3.zero, t < Dt * 0.5f, true));
            Check(Count(Beat.Land) == 1 && Count(Beat.Jump) == 1 && Count(Beat.DoubleJump) == 0, "buffer: a press just before landing jumps on touchdown");

            // reach at a full sprint, on the flat
            float single = Leap(false, false), dbl = Leap(true, false), dashed = Leap(true, true);
            Check(single > 7f && dbl > single + 4f && dashed > dbl + 2f, $"sprint reach: jump {single:F1} m, double {dbl:F1} m, double and dash {dashed:F1} m");
        }

        static float Leap(bool twice, bool dash)
        {
            Fresh(Vector3.up * 0.05f);
            Go(2.2f, t => Do(F));
            float z = At.z;
            bool second = false, dashed = false;
            Go(4f, t =>
            {
                var i = Do(F, t < Dt * 0.5f, true);
                if (twice && !second && t > 0.1f && _m.Velocity.y < -7f) { i.jump = second = true; }
                else if (dash && second && !dashed && _m.Velocity.y < -7f) i.dash = dashed = true;
                return i;
            }, () => Count(Beat.Land) > 0 && _m.State == Move.Ground && At.z > z + 3f);
            return At.z - z;
        }

        static void DashAndSlide()
        {
            Fresh(new Vector3(0f, 6f, 0f));
            Go(0.1f, t => Do(Vector3.zero));
            Vector3 a = At;
            Go(1f, t => Do(R, false, false, t < Dt * 0.5f), () => _m.State != Move.Dash);
            Check(At.x - a.x > 3.8f && At.x - a.x < 5.2f && Mathf.Abs(At.y - a.y) < 0.1f, $"air dash covers {At.x - a.x:F2} m, drops {a.y - At.y:F2} m");
            Go(0.35f, t => Do(R, false, false, t < Dt * 0.5f));
            Check(Count(Beat.Dash) == 1, "one dash per airtime");

            // a bar 1.15 m off the floor
            for (int k = 0; k < 3; k++)
            {
                Fresh(new Vector3(0f, 0.05f, 0f));
                Box(new Vector3(0f, 4.15f, 18f), new Vector3(20f, 6f, 8f));
                Go(1.2f, t => Do(F));
                float clear = 0f;
                int kk = k;
                Go(3f, t =>
                {
                    bool inside = At.z > 14.5f && At.z < 21.5f;
                    if (inside && !_m.Low) clear = 1f;
                    return Do(kk == 2 && inside ? F : F, inside && t % 0.1f < Dt, false, false, kk == 1 || kk == 2 && At.z < 17f);
                });
                if (k == 0) Check(At.z < 14f, "running does not fit under the bar");
                if (k == 1) Check(At.z > 24f && clear == 0f && !_m.Low == (_m.State != Move.Slide), "sliding does, and jumping inside is refused");
                if (k == 2) Check(At.z > 21.5f && _m.State == Move.Ground, "letting go halfway still comes out the far side, standing");
            }

            Fresh(new Vector3(0f, 0.05f, 0f));
            Go(1.8f, t => Do(F));
            float run = _m.FlatSpeed;
            Go(0.05f, t => Do(F, false, false, false, true));
            float slide = _m.FlatSpeed;
            Go(0.4f, t => Do(F, t < Dt * 0.5f, true, false, true));
            Check(slide > run + 2f && _m.FlatSpeed > slide, $"slide adds speed, {run:F1} to {slide:F1}, and a jump out carries {_m.FlatSpeed:F1} m/s");
        }

        static void Walls()
        {
            Fresh(new Vector3(-1.2f, 0.05f, 0f), false);
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(6f, 1f, 16f));
            Box(new Vector3(-3.5f, 2f, 32f), new Vector3(1f, 12f, 44f));
            Box(new Vector3(3.5f, 2f, 48f), new Vector3(1f, 12f, 44f));
            Vector3 left = (F * 3f - R).normalized;
            Go(1f, t => Do(F), () => At.z > 6f);
            Go(1f, t => Do(left, t < Dt * 0.5f, true), () => _m.State == Move.WallRun);
            bool on = _m.State == Move.WallRun;
            Vector3 a = At;
            float lo = 0f, hi = 0f;
            Go(1.1f, t => { lo = Mathf.Min(lo, At.y - a.y); hi = Mathf.Max(hi, At.y - a.y); return Do(F, false, true); });
            Check(on && _m.State == Move.WallRun && lo > -0.5f && hi < 1.3f && At.z - a.z > 11f, $"wall run holds height within {lo:F2}..{hi:F2} m over {At.z - a.z:F1} m");
            float y = At.y;
            Go(2f, t => Do((F + R).normalized, t < Dt * 0.5f, true), () => _m.State == Move.WallRun && _m.WallNormal.x < -0.5f);
            Check(Count(Beat.WallJump) == 1 && _m.State == Move.WallRun && At.x > 2f, $"wall jump crosses to the other wall, arriving {At.y - y:F2} m higher");
            Go(4f, t => Do(F), () => _m.State != Move.WallRun);
            Check(_m.State == Move.Air, "wall run ends by itself");
            int runs = Count(Beat.WallRun);
            Go(0.5f, t => Do((F * 3f + R).normalized));
            Check(Count(Beat.WallRun) == runs, "the same wall cannot be run twice in a row");

            // chimney
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(-2.75f, 15f, 0f), new Vector3(1f, 30f, 6f));
            Box(new Vector3(2.75f, 15f, 0f), new Vector3(1f, 30f, 6f));
            float side = 1f, best = 0f;
            Go(4f, t =>
            {
                best = Mathf.Max(best, At.y);
                bool kick = _m.State == Move.WallSlide && _m.StateTime > 0.03f;
                if (kick) side = Mathf.Sign(_m.WallNormal.x);
                return Do(R * side, kick || t < Dt * 0.5f, true);
            });
            Check(best > 10f, $"wall jumps climb {best:F1} m of shaft in 4 s");

            // one wall alone must not be climbable
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(2.75f, 15f, 0f), new Vector3(1f, 30f, 6f));
            best = 0f;
            Go(6f, t => { best = Mathf.Max(best, At.y); return Do(R, t % 0.2f < Dt, true); });
            Check(best < 9f, $"mashing jump at a single wall tops out at {best:F1} m");

            Fresh(new Vector3(1.8f, 12f, 0f));
            Box(new Vector3(2.75f, 15f, 0f), new Vector3(1f, 40f, 6f));
            Go(1f, t => Do(R));
            Check(_m.State == Move.WallSlide && Mathf.Abs(_m.Velocity.y + _m.wallSlideSpeed) < 0.1f, $"wall slide falls at {-_m.Velocity.y:F1} m/s");
        }

        static void Ledges()
        {
            foreach (float h in new[] { 0.9f, 2f, 3.6f, 5.6f })
            {
                Fresh(new Vector3(0f, 0.05f, 0f));
                Box(new Vector3(0f, h * 0.5f, 8f), new Vector3(10f, h, 8f));
                bool second = false;
                float time = Go(4f, t =>
                {
                    var i = Do(F, At.z > 1.6f && _m.State == Move.Ground && At.y < 0.2f, true);
                    if (h > 4f && !second && _m.State == Move.Air && _m.Velocity.y < 1f && At.y > 1f) i.jump = second = true;
                    return i;
                }, () => _m.State == Move.Ground && At.y > h - 0.1f && At.z > 4f);
                Check(At.y > h - 0.1f && At.y < h + 0.15f && _m.State == Move.Ground, $"gets on top of a {h:F1} m block in {time:F2} s{(Count(Beat.Grab) > 0 ? ", hanging first" : "")}");
            }
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 3.75f, 8f), new Vector3(10f, 7.5f, 8f));
            Go(3f, t => Do(F, _m.State == Move.Ground && t > 0.3f || Mathf.Abs(t - 0.75f) < Dt * 0.5f, true));
            Check(At.y < 7f, "a 7.5 m wall is out of reach");

            Fresh(new Vector3(0f, 0.05f, 2f));
            Box(new Vector3(0f, 1.8f, 8f), new Vector3(10f, 3.6f, 8f));
            Go(2f, t => Do(F, t < Dt * 0.5f, true), () => _m.State == Move.Hang);
            Go(0.5f, t => Do(Vector3.zero));
            bool hung = _m.State == Move.Hang && Mathf.Abs(At.y - (3.6f - 1.85f)) < 0.05f;
            Go(1f, t => Do(-F));
            Check(hung && At.y < 0.1f, "hangs while nothing is pressed, drops when pulled away");
        }

        static void Grapple()
        {
            Fresh(new Vector3(0f, 0.05f, 0f), false);
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(8f, 1f, 12f));
            var go = new GameObject("Hook");
            go.transform.position = Arena + new Vector3(0f, 11f, 18f);
            go.AddComponent<HookPoint>();
            _props.Add(go);
            Go(1f, t => Do(F), () => At.z > 5f);
            float reach = 0f, stretch = 0f, low = 99f;
            bool pressed = false;
            Go(3f, t =>
            {
                var i = Do(F, t < Dt * 0.5f, true);
                if (t > 0.25f) { i.hook = !pressed; pressed = true; i.hookHeld = !(_m.State == Move.Swing && At.z > 24f && _m.Velocity.y > 3f); }
                if (_m.State == Move.Swing) { low = Mathf.Min(low, At.y); if (_m.StateTime > 0.4f) stretch = Mathf.Max(stretch, Vector3.Distance(_m.Chest, _m.Hook.transform.position) - _m.Rope); }
                return i;
            }, () => Count(Beat.Unhook) > 0);
            float speed = _m.Velocity.magnitude;
            Go(3f, t => { reach = Mathf.Max(reach, At.z); return Do(F, false, true); }, () => At.y < 0f);
            Check(Count(Beat.Hook) == 1 && Count(Beat.Unhook) == 1 && reach > 34f, $"grapple swings to {low:F1} m, lets go at {speed:F1} m/s and lands {reach - 6f:F1} m past the edge");
            // catch it again while still flying up at the ring: it must carry on forwards, not loop back
            _m.Teleport(Arena + new Vector3(0f, 2f, 0f), F);
            Go(0.05f, t => Do(F, t < Dt * 0.5f, true));
            float z = At.z, back = 0f, rising = _m.Velocity.y;
            Go(1.2f, t => { back = Mathf.Min(back, At.z - z); return new Intent { move = F, look = F, hook = t < Dt * 0.5f, hookHeld = true }; });
            Check(rising > 5f && back > -0.1f && At.z > z + 10f, $"a catch on the way up still swings forwards, {At.z - z:F1} m");
            Check(stretch < 0.05f, $"rope never stretches ({stretch:F3} m)");
        }

        static void Vaults()
        {
            Fresh(new Vector3(0f, 0.05f, 0f));
            for (int k = 0; k < 3; k++) Box(new Vector3(0f, 0.45f, 12f + k * 7f), new Vector3(12f, 0.9f, 0.6f));
            Go(1f, t => Do(F));
            float slowest = 99f, high = 0f;
            int inside = 0;
            Go(4f, t => { slowest = Mathf.Min(slowest, _m.FlatSpeed); high = Mathf.Max(high, At.y); if (Inside()) inside++; return Do(F); }, () => At.z > 30f);
            Check(Count(Beat.Vault) == 3 && At.z > 30f && slowest > 8f && inside == 0, $"vaults three walls 0.9 m high without a button, never below {slowest:F1} m/s, {high:F2} m up, {inside} ticks inside");
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 0.5f, 14f), new Vector3(12f, 1f, 10f));
            Go(3f, t => Do(F), () => _m.State == Move.Ground && At.y > 0.9f);
            Check(At.y > 0.9f && Count(Beat.Vault) == 0 && Count(Beat.Mantle) == 1, "a deep 1 m block is climbed onto, not vaulted");
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 0.9f, 10f), new Vector3(12f, 1.8f, 0.6f));
            Go(2f, t => Do(F));
            Check(At.z < 10f && Count(Beat.Vault) == 0, "a 1.8 m wall is not vaulted");
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 0.45f, 10f), new Vector3(12f, 0.9f, 0.6f));
            Box(new Vector3(0f, 3.2f, 10f), new Vector3(12f, 2f, 4f));
            Go(2f, t => Do(F));
            Check(At.z < 10f && Count(Beat.Vault) == 0, "nor one with no room above it");
        }

        static void Slams()
        {
            float Launch(float wait)
            {
                Fresh(new Vector3(0f, 0.05f, 0f));
                Go(0.1f, t => Do(Vector3.zero));
                Go(0.3f, t => Do(Vector3.zero, t < Dt * 0.5f, true));
                float down = Go(1f, t => Do(Vector3.zero, false, false, false, false, t < Dt * 0.5f), () => _m.State == Move.Ground);
                Check(Count(Beat.SlamHit) == 1 && down < 0.35f, $"slam reaches the floor in {down:F2} s");
                Go(wait, t => Do(Vector3.zero));
                float top = 0f;
                Go(1.6f, t => { top = Mathf.Max(top, At.y); return Do(Vector3.zero, t < Dt * 0.5f, true); });
                return top;
            }
            float quick = Launch(0.1f), late = Launch(0.5f);
            Check(quick > 4.5f && quick < 6.5f && late < 3f, $"a jump right after the impact rises {quick:F2} m, a late one {late:F2} m");

            Fresh(new Vector3(0f, 8f, 0f));
            var pane = Box(new Vector3(0f, 4f, 0f), new Vector3(8f, 8f, 0.2f), Quaternion.Euler(90f, 0f, 0f));
            pane.AddComponent<MeshRenderer>();
            pane.AddComponent<GlassGate>();
            Go(1.5f, t => Do(Vector3.zero));
            bool held = At.y > 3.9f;
            Go(0.3f, t => Do(Vector3.zero, t < Dt * 0.5f, true));
            Go(1f, t => Do(Vector3.zero, false, false, false, false, t < Dt * 0.5f), () => _m.State == Move.Ground);
            Check(held && At.y < 0.1f && Count(Beat.Shatter) == 1, "a glass floor holds a fall and breaks under a slam");
        }

        static void Glides()
        {
            float From(bool glide)
            {
                Fresh(new Vector3(0f, 20f, 0f));
                Go(0.1f, t => Do(F));
                Go(0.1f, t => Do(F, t < Dt * 0.5f, true));      // spends the air jump
                Go(1f, t => Do(F, false, true), () => _m.Velocity.y < 0f);
                Go(14f, t => Do(F, glide && t < Dt * 0.5f, true), () => _m.State == Move.Ground);
                return At.z;
            }
            float far = From(true), plain = From(false);
            Check(far > plain * 2.5f && far < 95f, $"from 20 m up a glide covers {far:F0} m, a fall {plain:F0} m");

            Fresh(new Vector3(0f, 10f, 0f));
            var go = new GameObject("Updraft");
            go.transform.position = Arena + Vector3.down;
            go.AddComponent<Updraft>().height = 26f;
            _props.Add(go);
            Go(0.05f, t => Do(Vector3.zero, t < Dt * 0.5f, true));
            Go(0.6f, t => Do(Vector3.zero, false, true));
            float y = At.y;
            Go(1f, t => Do(Vector3.zero, t < Dt * 0.5f, true));
            float up = At.y - y;
            Go(0.5f, t => Do(Vector3.zero));
            Check(up > 4f && _m.State != Move.Glide && _m.Velocity.y < -5f, $"rising air lifts an open glider {up:F1} m in the first second, letting go drops it");
        }

        static void Rails()
        {
            RailPath Lay(params Vector3[] points)
            {
                var go = new GameObject("Rail");
                go.SetActive(false);
                go.transform.position = Arena;
                var rail = go.AddComponent<RailPath>();
                rail.points = points;
                go.SetActive(true);
                _props.Add(go);
                return rail;
            }
            Fresh(new Vector3(0.3f, 0.05f, 0f), false);
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(8f, 1f, 8f));
            Lay(new Vector3(0f, 0.5f, 6f), new Vector3(0f, 0.5f, 12f), new Vector3(0f, -4f, 30f), new Vector3(0f, -4f, 40f));
            Lay(new Vector3(5f, -4.4f, 36f), new Vector3(5f, -4.4f, 60f));
            Go(1f, t => Do(F), () => At.z > 3f);
            Go(1.5f, t => Do(F, t < Dt * 0.5f, false), () => _m.State == Move.Grind);
            float start = _m.Velocity.magnitude, off = 0f;
            Go(4f, t => { if (_m.StateTime > 0.4f) off = Mathf.Max(off, Mathf.Abs(At.x)); return Do(F); }, () => At.z > 34f || _m.State != Move.Grind);
            Check(_m.State == Move.Grind && off < 0.02f && _m.Velocity.magnitude > start + 2f, $"catches a rail and gains speed downhill, {start:F1} to {_m.Velocity.magnitude:F1} m/s");
            Go(1.5f, t => Do((F + R).normalized, t < Dt * 0.5f, true), () => _m.State == Move.Grind && At.x > 3f);
            Check(_m.State == Move.Grind && Count(Beat.Rail) == 2, "hops sideways to the next rail");
            Go(4f, t => Do(F), () => _m.State != Move.Grind);
            Check(_m.State == Move.Air && At.z > 59f, "runs off the end into the air");
        }

        static void Rolls()
        {
            float Drop(float h, bool duck, out float speed)
            {
                Fresh(new Vector3(0f, h, 0f));
                Go(0.4f, t => Do(F));
                Go(4f, t => Do(F, false, false, false, duck), () => Count(Beat.Land) + Count(Beat.Stumble) + Count(Beat.Roll) > 0);
                float z = At.z;
                Go(0.6f, t => Do(F));
                speed = (At.z - z) / 0.6f;
                return z;
            }
            Drop(2f, false, out _);
            Check(Count(Beat.Land) == 1, "a 2 m drop is landed on the feet");
            Drop(10f, false, out float hurt);
            bool tripped = Count(Beat.Stumble) == 1;
            Drop(10f, true, out float rolled);
            Check(tripped && Count(Beat.Roll) == 1 && rolled > hurt * 1.8f, $"a 10 m drop costs a stumble, {hurt:F1} m/s after it; rolled out of, {rolled:F1} m/s");
            Go(0.4f, t => Do(F));
            Check(_m.State == Move.Ground && !_m.Low, "and ends up running, at full height");
        }

        static void Crouches()
        {
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 4.15f, 6f), new Vector3(20f, 6f, 8f));       // 1.15 m of room from z 2 to 10
            Go(0.2f, t => Do(Vector3.zero));
            Go(1.2f, t => Do(F, false, false, false, true));
            float speed = _m.FlatSpeed;
            bool under = _m.State == Move.Crouch && At.z > 2.3f;
            Go(1f, t => Do(Vector3.zero, t % 0.2f < Dt, true));
            Check(under && speed > 2.3f && speed < 3.2f && _m.State == Move.Crouch && _m.FlatSpeed < 0.1f, $"crouch walks under a low roof at {speed:F1} m/s and stays down there");
            float time = Go(6f, t => Do(F), () => _m.State == Move.Ground);
            Check(_m.State == Move.Ground && At.z > 9.5f, "and stands up once it is out");
        }

        static void Climbs()
        {
            Fresh(new Vector3(0f, 0.05f, 0f));
            Box(new Vector3(0f, 10f, 5f), new Vector3(12f, 20f, 2f));
            float top = 0f;
            Go(3f, t => { top = Mathf.Max(top, At.y); return Do(F, t > 0.2f && Count(Beat.Jump) == 0, true); });
            Check(Count(Beat.WallClimb) == 1 && top > 2.3f && top < 3.4f, $"steps up a wall, once, to {top:F2} m");

            // hang from a lip with no room above it, go sideways to where there is
            Fresh(new Vector3(0f, 0.05f, 1f));
            Box(new Vector3(0f, 1.8f, 7f), new Vector3(10f, 3.6f, 8f));
            Box(new Vector3(-1.5f, 5.6f, 7.2f), new Vector3(7f, 4f, 7.7f));
            Go(2f, t => Do(F, t < Dt * 0.5f, true), () => _m.State == Move.Hang);
            Go(1f, t => Do(F));
            bool held = _m.State == Move.Hang;
            float x = At.x, off = 0f;
            Go(4f, t => { off = Mathf.Max(off, Mathf.Abs(At.y - 1.75f)); return Do(R); }, () => At.x > 2.8f);
            float far = At.x - x;
            Go(1.5f, t => Do(F), () => _m.State == Move.Ground);
            Check(held && far > 2.5f && off < 0.08f && _m.State == Move.Ground && At.y > 3.5f, $"hangs where there is no room to climb, goes {far:F1} m along the edge and climbs there");
            Fresh(new Vector3(0f, 0.05f, 1f));
            Box(new Vector3(0f, 1.8f, 7f), new Vector3(4f, 3.6f, 8f));
            Go(2f, t => Do(F, t < Dt * 0.5f, true), () => _m.State == Move.Hang);
            Go(3f, t => Do(R));
            Check(_m.State == Move.Hang && At.x > 1.2f && At.x < 2f, $"stops at the end of the edge, {At.x:F2} m along one that ends at 2 m");
        }

        static void Bars()
        {
            Fresh(new Vector3(0f, 0.05f, 0f), false);
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(8f, 1f, 8f));
            var go = new GameObject("Bar");
            go.transform.position = Arena + new Vector3(0f, 3.7f, 7f);
            go.AddComponent<SwingBar>();
            _props.Add(go);
            Go(1f, t => Do(F), () => At.z > 3.3f);
            Go(1.5f, t => Do(F, t < Dt * 0.5f, true), () => _m.State == Move.Bar);
            bool on = _m.State == Move.Bar;
            float stretch = 0f, high = 0f;
            Go(6f, t =>
            {
                if (_m.StateTime > 0.3f) stretch = Mathf.Max(stretch, Mathf.Abs(Vector3.Distance(_m.Position + Vector3.up * 0.95f, go.transform.position) - 1.13f));
                high = Mathf.Max(high, Mathf.Abs(_m.BarAngle));
                return Do(Vector3.zero);
            });
            Check(on && stretch < 0.05f && high < 101f && Mathf.Abs(_m.BarAngle) < 45f, $"swings on a bar up to {high:F0} degrees, arms {stretch:F2} m off, and settles");
            Go(8f, t => Do(F), () => _m.BarAngle > 50f && _m.Velocity.y > 3f);
            float z = At.z;
            Go(2.5f, t => Do(F, t < Dt * 0.5f, true), () => At.y < 0f);
            Check(Count(Beat.Unhook) == 1 && At.z - z > 5f, $"leaning builds it up again; let go on the way up, it flies {At.z - z:F1} m");
        }

        static void Zips()
        {
            Fresh(new Vector3(0f, 0.05f, 0f), false);
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(8f, 1f, 8f));
            var go = new GameObject("Line");
            go.SetActive(false);
            go.transform.position = Arena;
            var line = go.AddComponent<RailPath>();
            line.points = new[] { new Vector3(0f, 3.8f, 5f), new Vector3(0f, -4f, 45f) };
            line.hang = true;
            go.SetActive(true);
            _props.Add(go);
            Go(1f, t => Do(F), () => At.z > 2.6f);
            Go(1.5f, t => Do(F, t < Dt * 0.5f, true), () => _m.State == Move.Zip);
            float off = 0f, fast = 0f;
            Go(6f, t => { if (_m.StateTime > 0.4f && _m.State == Move.Zip) { off = Mathf.Max(off, Vector3.Distance(line.Nearest(_m.Position + Vector3.up * RunnerMotor.HandReach, out _), _m.Position + Vector3.up * RunnerMotor.HandReach)); fast = Mathf.Max(fast, _m.Velocity.magnitude); } return Do(F); }, () => Count(Beat.Zip) > 0 && _m.State != Move.Zip);
            Check(Count(Beat.Zip) == 1 && Count(Beat.Rail) == 0 && off < 0.03f && fast < 16f && At.z > 44f, $"hangs from a line all the way down, {fast:F1} m/s at most");
        }

        // The drawn body, frame by frame: planted feet must not skate, limbs must not come apart, nothing may pop.
        static IEnumerator Body(VertigoGame game)
        {
            Time.captureFramerate = 60;
            game.enabled = false;
            _m.manual = false;
            var avatar = Object.FindFirstObjectByType<RunnerAvatar>();
            Transform B(HumanBodyBones b) => avatar.model.GetBoneTransform(b);
            foreach (float want in new[] { 0.16f, 0.45f, 1f })
            {
                Fresh(Vector3.up * 0.05f);
                yield return null;
                _m.brain = () => Do(F * want);
                for (int k = 0; k < 200; k++) yield return null;
                float skate = 0f, slid = 0f, high = 0f; int planted = 0, steps = 0, frames = 180;
                var was = new Vector3[2]; var low = new bool[2];
                float speed = _m.FlatSpeed;
                for (int k = 0; k < frames; k++)
                {
                    yield return null;       // the bones still stand as the last LateUpdate left them
                    if (avatar.FootDown) steps++;
                    for (int f = 0; f < 2; f++)
                    {
                        Vector3 p = B(HumanBodyBones.LeftToes + f).position;
                        bool down = avatar.model.GetFloat(f == 0 ? "FootL" : "FootR") > 0.5f;
                        if (down && low[f]) { float d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(was[f].x, 0f, was[f].z)); slid += d; skate = Mathf.Max(skate, d * 60f); high += p.y - Arena.y; planted++; }
                        low[f] = down; was[f] = p;
                    }
                }
                float mean = slid * 60f / Mathf.Max(1, planted);
                Check(planted > 20 && mean < speed * 0.08f + 0.05f && high / planted < 0.07f, $"at {speed:F1} m/s planted feet drift {mean:F2} m/s on average ({skate:F1} at worst), {high * 100f / Mathf.Max(1, planted):F1} cm above the floor, {steps * 60f / frames:F1} steps a second, {planted * 100 / (frames * 2)}% of the time on the floor");
            }
            _m.brain = null;
            Time.captureFramerate = 0;
            game.enabled = true;
        }

        // The whole course in real frames: the controller must show what the motor does, and hands must hold what they hold.
        static IEnumerator Shown(VertigoGame game)
        {
            Time.captureFramerate = 60;
            game.enabled = true;
            _m.manual = false;
            var bot = new VertigoBot(_m, game);
            _m.brain = bot.Think;
            bot.Reset();
            game.Restart();
            var avatar = Object.FindFirstObjectByType<RunnerAvatar>();
            var names = new Dictionary<Move, string[]>
            {
                { Move.Ground, new[] { "Run", "Idle", "Land", "Stumble", "Slam Hit" } }, { Move.Air, new[] { "Air", "Launch", "Double Jump", "Reach", "Vault" } }, { Move.Swing, new[] { "Rope" } }, { Move.Zip, new[] { "Zipline" } },
                { Move.WallRun, new[] { "Wall Run" } }, { Move.WallSlide, new[] { "Wall Slide" } }, { Move.WallClimb, new[] { "Wall Climb" } }, { Move.Hang, new[] { "Hang", "Shimmy" } },
            };
            int late = 0, worst = 0, frames = 0, held = 0;
            float off = 0f;
            string where = "", wide = "";
            var seen = new HashSet<Move>();
            // nothing on the body may change its speed by more than this in one frame: that is a pop, not a movement
            const float pop = 40f;
            var limbs = new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var at = new Vector3[limbs.Length]; var pace = new Vector3[limbs.Length];
            Vector3 rootAt = _m.RenderPosition, rootPace = Vector3.zero;
            float jerk = 0f, hop = 0f;
            string popped = "";
            while (!game.Finished && frames < 60 * 110 && game.Falls == 0)
            {
                yield return null;
                frames++;
                var s = _m.State;
                seen.Add(s);
                var a = avatar.model;
                Vector3 hips = a.GetBoneTransform(HumanBodyBones.Hips).position;
                for (int i = 0; i < limbs.Length; i++)
                {
                    Vector3 p = a.GetBoneTransform(limbs[i]).position - hips, v = (p - at[i]) * 60f;
                    if (frames > 10 && (v - pace[i]).magnitude > jerk) { jerk = (v - pace[i]).magnitude; popped = $", {limbs[i]} in {s} at {game.Clock:F1} s"; }
                    at[i] = p; pace[i] = v;
                }
                Vector3 go = (_m.RenderPosition - rootAt) * 60f;
                if (s == Move.Vault || s == Move.Mantle && _m.StateTime > 0.05f) hop = Mathf.Max(hop, (go - rootPace).magnitude);
                rootAt = _m.RenderPosition; rootPace = go;
                var state = a.IsInTransition(0) ? a.GetNextAnimatorStateInfo(0) : a.GetCurrentAnimatorStateInfo(0);
                late = Array.Exists(names.TryGetValue(s, out var n) ? n : new[] { s.ToString() }, x => state.IsName(x)) ? 0 : late + 1;
                if (late > worst) { worst = late; where = $" in {s} at {game.Clock:F1} s"; }
                if (_m.StateTime < 0.2f || s != Move.Bar && s != Move.Zip && s != Move.Hang) continue;
                held++;
                Vector3 hand = a.GetBoneTransform(HumanBodyBones.RightHand).position;
                Vector3 hold = s == Move.Bar ? _m.Bar.Nearest(hand) : s == Move.Zip ? _m.Rail.Nearest(hand, out _) : new Vector3(hand.x, _m.LedgePoint.y, hand.z);
                if (Vector3.Distance(hand, hold) > off) { off = Vector3.Distance(hand, hold); wide = $" in {s}"; }
            }
            Check(game.Finished, $"runs the course in real frames, {game.Clock:F1} s{(game.Finished ? "" : ", stopped on " + game.Here.name + " doing " + bot.Doing)}");
            Check(worst <= 3, $"the Animator Controller shows every one of {seen.Count} moves at most {worst} frames late{where}");
            Check(jerk < pop, $"no limb pops from one frame to the next, {jerk:F0} m/s at worst{popped}");
            Check(hop < 8f, $"vaults and climbs lift the body smoothly, {hop:F1} m/s a frame at worst");
            Check(held > 30 && off < 0.16f, $"hands stay on what they hold, {off * 100f:F0} cm off at worst{wide}");
            _m.brain = null;
            Time.captureFramerate = 0;
        }

        static void Solid()
        {
            // the fastest things the runner can do, into the thinnest things it might meet
            var rnd = new Random(5);
            int through = 0, n = 0;
            for (int k = 0; k < 60; k++)
            {
                Fresh(new Vector3(0f, 0.05f, 0f));
                Box(new Vector3(0f, 5f, 8f), new Vector3(60f, 10f, 0.15f));
                float yaw = (float)rnd.NextDouble() * 120f - 60f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * F;
                int kk = k;
                Go(1.5f, t => Do(dir, t % 0.5f < Dt, true, t % 0.3f < Dt, kk % 3 == 0));
                n++;
                if (At.z > 8f && At.y < 9.5f) through++;
                Fresh(new Vector3(0f, 60f, 0f), false);
                Box(new Vector3(0f, 0f, 0f), new Vector3(120f, 0.1f, 120f), Quaternion.Euler((float)rnd.NextDouble() * 40f - 20f, 0f, 0f));
                Go(4f, t => Do(Vector3.zero), () => _m.State == Move.Ground);
                n++;
                if (_m.State != Move.Ground) through++;
            }
            Check(through == 0, $"no tunnelling in {n} fast hits on thin walls and floors");

            Fresh(new Vector3(0f, 0.05f, 0f));
            var pane = Box(new Vector3(0f, 3f, 10f), new Vector3(20f, 8f, 0.2f));
            pane.AddComponent<MeshRenderer>();
            pane.AddComponent<GlassGate>();
            Go(2f, t => Do(F, t > 0.8f && t < 0.8f + Dt * 0.5f, true, false, t > 1.2f));
            Check(At.z < 10f, "a pane stops running, jumping and sliding");
            Go(0.3f, t => Do(F, false, false, t < Dt * 0.5f));
            Check(At.z > 10.5f && Count(Beat.Shatter) == 1, "a dash goes through it");
        }

        // ------------------------------------------------------------------ random input

        static bool Inside()
        {
            float r = 0.35f, h = _m.Low ? RunnerMotor.LowHeight : RunnerMotor.Height;
            return Physics.CheckCapsule(_m.Position + Vector3.up * (r + 0.06f), _m.Position + Vector3.up * (h - r - 0.02f), r - 0.09f, RunnerMotor.Solid, QueryTriggerInteraction.Ignore);
        }

        static void Fuzz(VertigoGame game)
        {
            var rnd = new Random(9);
            float N() => (float)rnd.NextDouble();
            int inside = 0, broken = 0, stuck = 0, falls = 0;
            float fastest = 0f;
            var seen = new HashSet<Move>();
            for (int leg = 0; leg < game.stages.Length; leg++)
            {
                var s = game.stages[leg];
                for (int round = 0; round < 12; round++)
                {
                    _m.Teleport(s.pad.position + Vector3.up * 0.1f, s.pad.forward);
                    Vector3 dir = s.pad.forward;
                    bool hold = false, slide = false, hook = false;
                    for (int k = 0; k < 120 * 12; k++)
                    {
                        if (k % 30 == 0)
                        {
                            dir = Quaternion.Euler(0f, (N() - 0.5f) * (N() < 0.3f ? 360f : 80f), 0f) * s.pad.forward * (N() < 0.1f ? 0f : 1f);
                            hold = N() < 0.7f; slide = N() < 0.25f; hook = N() < 0.5f;
                        }
                        _m.Step(new Intent { move = dir, look = s.pad.forward, jump = N() < 0.03f, jumpHeld = hold, dash = N() < 0.012f, slideHeld = slide, hook = hook && k % 30 == 0, hookHeld = hook, slam = N() < 0.006f });
                        seen.Add(_m.State);
                        Vector3 p = _m.Position, v = _m.Velocity;
                        if (float.IsNaN(p.x + p.y + p.z + v.x + v.y + v.z)) { broken++; break; }
                        fastest = Mathf.Max(fastest, v.magnitude);
                        if (Inside()) inside++;
                        if (p.y < s.floor - 20f) { falls++; break; }
                    }
                    // wherever that ended, letting go must settle it and running must get it moving
                    if (_m.Position.y < s.floor - 20f) continue;
                    for (int k = 0; k < 360; k++) _m.Step(default);
                    if (_m.Position.y < s.floor - 20f) continue;
                    if (_m.State != Move.Ground) { if (_m.State == Move.Hang || _m.State == Move.Air || _m.State == Move.Grind || _m.State == Move.Bar || _m.State == Move.Zip || _m.State == Move.Crouch) continue; stuck++; Debug.Log($"[Vertigo] stuck in {_m.State} on {s.name} at {s.pad.InverseTransformPoint(_m.Position)}"); continue; }
                    float best = 0f;
                    foreach (var way in new[] { F, R, -F, -R })
                    {
                        Vector3 from = _m.Position;
                        for (int k = 0; k < 60; k++) _m.Step(Do(way, k == 0, true));
                        best = Mathf.Max(best, Vector3.Distance(from, _m.Position));
                    }
                    if (best < 1f) { stuck++; Debug.Log($"[Vertigo] cannot move on {s.name} at {s.pad.InverseTransformPoint(_m.Position)}"); }
                }
            }
            Check(inside == 0 && broken == 0, $"random input on the course: {inside} ticks inside geometry, {broken} broken numbers");
            Check(stuck == 0, $"never stuck ({falls} falls, fastest {fastest:F1} m/s)");
            Check(seen.Count == Enum.GetValues(typeof(Move)).Length, $"random input reached {seen.Count} of {Enum.GetValues(typeof(Move)).Length} states{string.Concat(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where((Move[])Enum.GetValues(typeof(Move)), m => !seen.Contains(m)), m => ", not " + m))}");
        }

        // ------------------------------------------------------------------ the course

        static void CourseDry(VertigoGame game)
        {
            foreach (var g in Object.FindObjectsByType<GlassGate>(FindObjectsSortMode.None)) g.Restore();
            _beats.Clear();
            var bot = new VertigoBot(_m, game);
            _trace = new List<string>();
            _where = () => $"{bot.Local(_m.Position):F1}@{_m.Velocity.magnitude:F0}";
            bot.Reset();
            int ticks = 0, at = 0;
            bool fell = false;
            for (; ticks < 120 * 150 && !bot.Done; ticks++)
            {
                _m.Step(bot.Think());
                if (bot.Leg != at) { at = bot.Leg; Debug.Log($"[Vertigo]        leg {at + 1} reached at {ticks * Dt:F1} s"); }
                if (_m.Position.y < game.stages[bot.Leg].floor)
                {
                    fell = true;
                    Debug.Log($"[Vertigo] bot fell on {game.stages[bot.Leg].name} at {bot.Local(_m.Position)}, doing: {bot.Doing}, recent {string.Join(" ", _trace.GetRange(Mathf.Max(0, _trace.Count - 8), Mathf.Min(8, _trace.Count)))}");
                    break;
                }
            }
            if (!bot.Done && !fell) Debug.Log($"[Vertigo] bot stalled on {game.stages[bot.Leg].name} at {bot.Local(_m.Position)} in {_m.State}, doing: {bot.Doing}");
            Check(bot.Done && ticks < 120 * 125, $"the bot runs the whole course in {ticks * Dt:F1} s");
            foreach (var b in new[] { Beat.Jump, Beat.DoubleJump, Beat.SlideJump, Beat.WallJump, Beat.Dash, Beat.Slide, Beat.WallRun, Beat.Grab, Beat.Mantle, Beat.Hook, Beat.Shatter, Beat.Vault, Beat.Slam, Beat.SlamHit, Beat.SlamJump, Beat.Glide, Beat.Rail, Beat.Roll, Beat.WallClimb, Beat.Bar, Beat.Zip })
                if (Count(b) == 0) Check(false, $"the course run never used {b}");
            _trace = null;
        }

        // ------------------------------------------------------------------ real devices, through the input system

        static IEnumerator Devices(VertigoGame game)
        {
            _m.manual = false;
            game.enabled = true;
            game.Restart();
            _beats.Clear();
            Time.captureFramerate = 60;
            var before = InputSystem.settings.backgroundBehavior;
            var editor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;     // nothing has focus in batch mode
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keys = InputSystem.AddDevice<Keyboard>("Check Keyboard");
            var pad = InputSystem.AddDevice<Gamepad>("Check Pad");
            for (int k = 0; k < 20; k++) yield return null;

            Vector3 from = _m.Position;
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.W));
            for (int k = 0; k < 20; k++) yield return null;
            Check(Vector3.Dot(_m.Position - from, game.stages[0].pad.forward) > 0.5f, "keyboard: W runs forward");
            InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.Space));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Jump) == 1, "keyboard: Space jumps once");
            InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.LeftShift));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Dash) == 1, "keyboard: Shift dashes");
            InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.Space));
            for (int k = 0; k < 24; k++) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState(UnityEngine.InputSystem.Key.Q));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Slam) == 1, "keyboard: Q slams");
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            game.Restart();
            _beats.Clear();
            for (int k = 0; k < 20; k++) yield return null;

            from = _m.Position;
            pad.MakeCurrent();
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up });
            for (int k = 0; k < 12; k++) yield return null;
            Check(Vector3.Dot(_m.Position - from, game.stages[0].pad.forward) > 0.5f && _m.input.Pad, "gamepad: stick runs forward and the HUD switches");
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.East));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Slide) == 1, "gamepad: B slides");
            InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up }.WithButton(GamepadButton.South));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Jump) + Count(Beat.SlideJump) == 1, "gamepad: A jumps");
            for (int k = 0; k < 14; k++) yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
            for (int k = 0; k < 4; k++) yield return null;
            Check(Count(Beat.Slam) == 1, "gamepad: Y slams");
            InputSystem.QueueStateEvent(pad, new GamepadState());

            // checkpoints: standing on a later pad moves the respawn there, and a fall brings the runner back to it
            var third = game.stages[2];
            _m.Teleport(third.pad.position + Vector3.up * 0.1f, third.pad.forward);
            for (int k = 0; k < 20; k++) yield return null;
            Check(game.Current == 2, "standing on a pad makes it the checkpoint");
            _m.Teleport(new Vector3(third.pad.position.x, third.floor - 1f, third.pad.position.z), F);
            for (int k = 0; k < 20; k++) yield return null;
            Check(game.Falls == 1 && Vector3.Distance(_m.Position, third.pad.position) < 0.5f && _m.State == Move.Ground, "a fall is counted and returns to the checkpoint");
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = before;
            InputSystem.settings.editorInputBehaviorInPlayMode = editor;
        }

        // ------------------------------------------------------------------ recording

        static IEnumerator RunRecord(int fps, int width)
        {
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            Time.captureFramerate = fps;
            _m = Object.FindFirstObjectByType<RunnerMotor>();
            var game = Object.FindFirstObjectByType<VertigoGame>();
            var bot = new VertigoBot(_m, game);
            _m.brain = bot.Think;
            yield return null;
            bot.Reset();
            game.Restart();
            var cam = Camera.main;
            cam.aspect = 16f / 9f;
            int frame = 0, after = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double ms = 0;
            var log = new List<string>();
            var hooked = Object.FindFirstObjectByType<VertigoHUD>().gameObject.AddComponent<Late>();
            hooked.Frame = () =>
            {
                ms += clock.Elapsed.TotalMilliseconds;
                var tex = Capture(cam, width, width * 9 / 16);
                File.WriteAllBytes($"{OutDir}/frame_{frame:D5}.jpg", tex.EncodeToJPG(92));
                Object.Destroy(tex);
                log.Add($"{frame} {game.Here.name} {_m.State} {bot.Local(_m.Position)}");
                frame++;
                clock.Restart();
            };
            string doing = "";
            int since = 0;
            while (frame - since < fps * 14 && after < fps * 3 && game.Falls == 0)      // a stall ends it
            {
                if (doing != bot.Doing || game.Finished) { doing = bot.Doing; since = frame; }
                if (game.Finished) after++;
                yield return null;
            }
            hooked.Frame = null;
            File.WriteAllLines(OutDir + "/frames.txt", log);
            Check(game.Finished, $"recorded a clean run of {game.Clock:F1} s in {frame} frames, {ms / Mathf.Max(1, frame):F1} ms a frame; {(game.Finished ? "" : "stopped on " + game.Here.name + " doing " + bot.Doing)}");
        }

        /// <summary>Runs after the camera, avatar and HUD have settled.</summary>
        [DefaultExecutionOrder(1000)]
        class Late : MonoBehaviour
        {
            public Action Frame;
            void LateUpdate() => Frame?.Invoke();
        }

        // URP renders in the target's own format, so the target must be HDR for the glow to bloom. The HUD is an
        // overlay, which only a real screen shows, so it is drawn over black and over white and laid on top from that.
        static Texture2D Capture(Camera cam, int w, int h)
        {
            RenderTexture Rt() => RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            RenderTexture scene = Rt(), black = Rt(), white = Rt(), ldr = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = scene;
            cam.Render();
            cam.targetTexture = null;

            var canvas = Object.FindFirstObjectByType<VertigoHUD>().canvas;
            if (_hudCam == null)
            {
                _hudCam = new GameObject("HUD Capture").AddComponent<Camera>();
                _hudCam.enabled = false;
                _hudCam.cullingMask = 1 << 5;
                _hudCam.clearFlags = CameraClearFlags.SolidColor;
                _hudCam.transform.position = Vector3.down * 500f;
                _over = new Material(Shader.Find("Hidden/Vertigo/Over"));
            }
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _hudCam;
            canvas.planeDistance = 1f;
            foreach (var (rt, c) in new[] { (black, Color.clear), (white, Color.white) })
            {
                _hudCam.backgroundColor = c;
                _hudCam.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                _hudCam.Render();
            }
            _hudCam.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _over.SetTexture("_Black", black);
            _over.SetTexture("_White", white);
            Graphics.Blit(scene, ldr, _over);

            var active = RenderTexture.active;
            RenderTexture.active = ldr;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            foreach (var rt in new[] { scene, black, white, ldr }) RenderTexture.ReleaseTemporary(rt);
            return tex;
        }
        static Camera _hudCam;
        static Material _over;
    }
}
