using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Vertigo.EditorTools
{
    /// <summary>
    /// Plays the course through the same Intent a person's hands would produce. One script per leg; every yield
    /// is one 120 Hz tick. Positions are in the leg's own frame, +z is the way to go.
    /// </summary>
    public class VertigoBot
    {
        readonly RunnerMotor _m;
        readonly VertigoGame _game;
        readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        Intent _i;

        public int Leg { get; private set; }
        public bool Done { get; private set; }
        public string Doing { get; private set; } = "";

        public VertigoBot(RunnerMotor m, VertigoGame game) { _m = m; _game = game; }

        Transform Pad => _game.stages[Leg].pad;
        public Vector3 Local(Vector3 world) => Pad.InverseTransformPoint(world);
        Vector3 At => Local(_m.Position);
        Vector3 Vel => Pad.InverseTransformDirection(_m.Velocity);

        public void Reset()
        {
            Leg = 0;
            Done = false;
            _i = default;
            _stack.Clear();
            _stack.Push(Course());
            _m.Teleport(Pad.position + Vector3.up * 0.05f, Pad.forward);
        }

        public Intent Think()
        {
            _i.jump = _i.dash = _i.hook = _i.slam = false;
            if (_hold > 0f && (_hold -= RunnerMotor.Tick) <= 0f) _i.jumpHeld = false;
            while (_stack.Count > 0)
            {
                var top = _stack.Peek();
                if (!top.MoveNext()) { _stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { _stack.Push(inner); continue; }
                return _i;
            }
            Done = true;
            return default;
        }

        // ---- hands

        void Steer(Vector3 local) { Vector3 d = local; d.y = 0f; _i.move = Pad.TransformDirection(d.normalized); _i.look = Pad.TransformDirection(new Vector3(0f, 0.35f, 1f).normalized); }
        void Toward(float x, float z) => Steer(new Vector3(x - At.x, 0f, z - At.z));

        IEnumerator Until(string doing, Func<bool> done, Action tick, float patience = 6f)
        {
            Doing = doing;
            for (float t = 0f; !done() && t < patience; t += RunnerMotor.Tick) { tick(); yield return null; }
        }

        IEnumerator RunTo(float x, float z) => Until($"run to {x},{z}", () => At.z >= z, () => Toward(x, Mathf.Max(z, At.z) + 2f));
        IEnumerator LineUp() => Until("line up", () => Mathf.Abs(At.x) < 0.4f && At.z > -1f, () => Toward(0f, 0f), 2f);
        IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += RunnerMotor.Tick) yield return null; }
        IEnumerator Jump(float hold = 0.5f) { _i.jump = _i.jumpHeld = true; _hold = hold; yield return null; }
        IEnumerator Dash() { _i.dash = true; yield return null; }
        // Where the hands come down to this height if the bar is let go now.
        float LetGo(float height)
        {
            float up = Vel.y * 1.25f + 3.2f, ahead = Vel.z * 1.25f + 1.5f, left = up * up - 2f * _m.gravity * (height - At.y - RunnerMotor.HandReach);
            return Vel.y < 1f || left < 0f ? -1f : At.z + ahead * (up + Mathf.Sqrt(left)) / _m.gravity;
        }

        IEnumerator Slam() { _i.slam = true; yield return null; }
        IEnumerator Land(float x, float z) => Until($"land by {x},{z}", () => _m.State == Move.Ground, () => Toward(x, z + 3f));
        IEnumerator Fall(float vy, float x, float z) => Until($"fall to {vy}", () => _m.State != Move.Air || _m.Velocity.y < vy, () => Toward(x, z));
        float _hold;

        IEnumerator Next()
        {
            // hand over to the next leg once standing on its pad
            Leg++;
            yield return Until("next pad", () => _m.State == Move.Ground && new Vector2(At.x, At.z).magnitude < 5.4f && Mathf.Abs(At.y) < 0.5f, () => Toward(0f, 0f));
        }

        IEnumerator Course()
        {
            yield return Wait(0.6f);

            // 1 JUMP
            yield return RunTo(0f, 3.4f);
            yield return Jump();
            yield return Land(0f, 13f);
            yield return RunTo(0f, 15.3f);
            yield return Jump();
            yield return Land(0f, 23f);
            yield return RunTo(0f, 25f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(-7f, 0f, 43f);
            yield return Jump();
            yield return Next();

            // 2 SLIDE
            yield return LineUp();
            yield return RunTo(0f, 4.5f);
            _i.slideHeld = true;
            yield return Until("slide", () => At.z > 34.6f, () => Toward(0f, At.z + 6f));
            yield return Jump();
            _i.slideHeld = false;
            yield return Wait(0.1f);
            yield return Next();

            // 3 DASH
            yield return RunTo(0f, 11f);
            yield return Dash();
            yield return RunTo(0f, 20f);
            yield return Jump();
            yield return Until("reach the pane", () => At.z > 23.4f, () => Toward(0f, 40f));
            yield return Dash();
            yield return Land(0f, 37f);
            yield return RunTo(0f, 40.3f);
            yield return Jump();
            yield return Next();

            // 4 WALL RUN
            yield return RunTo(-1f, 7.6f);
            yield return Jump();
            yield return Until("catch the left wall", () => _m.State == Move.WallRun, () => Toward(-4f, At.z + 5f), 1.2f);
            yield return Until("run it", () => At.z > 27f || _m.State != Move.WallRun, () => Steer(Vector3.forward));
            yield return Jump();
            yield return Until("cross", () => _m.State == Move.WallRun, () => Toward(4f, At.z + 6f), 1.5f);
            yield return Until("run the right wall", () => At.z > 50f || _m.State != Move.WallRun, () => Steer(Vector3.forward));
            yield return Jump();
            yield return Wait(0.1f);
            yield return Next();

            // 5 WALL JUMP
            yield return Until("under the shaft", () => At.z > 7.5f, () => Toward(0f, 9f));
            float side = 1f;
            yield return Jump();
            yield return Until("climb", () => At.y > 10.4f, () =>
            {
                bool kick = _m.State == Move.WallSlide && _m.StateTime > 0.04f;
                if (kick) side = Mathf.Sign(Pad.InverseTransformDirection(_m.WallNormal).x);
                Steer(new Vector3(side, 0f, Mathf.Clamp(9.2f - At.z, -0.4f, 0.4f)));
                _i.jump = kick;
            }, 9f);
            yield return Until("grab the way out", () => _m.State == Move.Ground && At.y > 11.5f, () => Steer(new Vector3(-At.x * 0.2f, 0f, 1f)), 3f);
            yield return Next();

            // 6 LEDGE
            yield return LineUp();
            yield return RunTo(0f, 3.2f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(1f, 0f, 30f);
            yield return Jump();
            yield return Until("pull up", () => _m.State == Move.Ground && At.y > 5f, () => Steer(Vector3.forward), 3f);
            yield return RunTo(0f, 11.2f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(-3f, 0f, 30f);
            if (_m.State == Move.Air) yield return Jump();
            yield return Until("pull up again", () => _m.State == Move.Ground && At.y > 9f, () => Steer(Vector3.forward), 3f);
            yield return Next();

            // 7 GRAPPLE
            yield return LineUp();
            yield return RunTo(0f, 3.3f);
            yield return Jump();
            yield return Wait(0.3f);
            for (int k = 0; k < 3; k++) yield return SwingFrom(17f + 23f * k);
            yield return Next();

            // 8 VAULT
            yield return LineUp();
            yield return RunTo(0f, 28.5f);
            _i.slideHeld = true;
            yield return Until("duck", () => At.z > 34.8f, () => Toward(0f, At.z + 6f));
            _i.slideHeld = false;
            yield return RunTo(0f, 45.3f);
            yield return Jump();
            yield return Next();

            // 9 SLAM
            yield return LineUp();
            yield return RunTo(0f, 10.6f);
            yield return Jump(0.2f);
            yield return Until("over the glass", () => At.z > 14.5f, () => Toward(0f, 15.5f));
            yield return Slam();
            yield return Until("through it", () => _m.State == Move.Ground && At.y < -6f, () => Toward(0f, 20f), 3f);
            yield return RunTo(0f, 26f);
            yield return Jump();
            yield return Wait(0.32f);
            yield return Slam();
            yield return Until("hit", () => _m.State == Move.Ground, () => Steer(Vector3.forward), 2f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(1f, 0f, 60f);
            yield return Jump();
            yield return Until("pull up", () => _m.State == Move.Ground && At.y > 1f, () => Steer(Vector3.forward), 3f);
            yield return Next();

            // 10 GLIDE
            yield return LineUp();
            yield return RunTo(0f, 3.3f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(1f, 0f, 60f);
            yield return Jump();
            yield return Wait(0.1f);
            yield return Fall(0f, 0f, 60f);
            yield return Jump(60f);
            yield return Until("glide", () => At.z > 95f || _m.State != Move.Glide && _m.StateTime > 0.2f, () => Toward(0f, At.z + 8f), 14f);
            _i.jumpHeld = false;
            _hold = 0f;
            yield return Next();

            // 11 RAIL
            yield return LineUp();
            yield return RunTo(0f, 3.3f);
            yield return Jump(0.1f);
            yield return Until("catch the first rail", () => _m.State == Move.Grind, () => Toward(0f, At.z + 5f), 1.5f);
            yield return Until("ride it", () => At.z > 36f || _m.State != Move.Grind, () => Steer(Vector3.forward));
            yield return Hop(-2.7f);
            yield return Until("ride the second", () => At.z > 67f || _m.State != Move.Grind, () => Steer(Vector3.forward));
            yield return Hop(2.4f);
            yield return Until("ride the third", () => At.z > 95f || _m.State != Move.Grind, () => Steer(Vector3.forward));
            yield return Jump();
            yield return Next();

            // 12 ROLL
            yield return LineUp();
            foreach (var (edge, y) in new[] { (4.2f, -9f), (28.2f, -17f) })
            {
                yield return RunTo(0f, edge);
                yield return Until("drop", () => At.y < y + 4f, () => Toward(0f, At.z + 5f), 3f);
                _i.slideHeld = true;
                yield return Until("roll", () => _m.State == Move.Roll || _m.State == Move.Ground, () => Toward(0f, At.z + 5f), 2f);
                _i.slideHeld = false;
                yield return Until("up again", () => _m.State == Move.Ground, () => Toward(0f, At.z + 5f), 2f);
            }
            yield return RunTo(0f, 53.4f);
            yield return Jump();
            yield return Next();

            // 13 CLIMB
            yield return LineUp();
            yield return RunTo(-0.8f, 3.2f);
            yield return Jump();
            yield return Until("run up it", () => _m.State == Move.WallClimb, () => Steer(Vector3.forward), 1.5f);
            yield return Until("top of the steps", () => _m.State != Move.WallClimb, () => Steer(Vector3.forward), 1.5f);
            yield return Wait(0.03f);
            if (_m.State != Move.Hang) yield return Jump();
            yield return Until("catch the lip", () => _m.State == Move.Hang, () => Steer(Vector3.forward), 1.5f);
            yield return Until("along it", () => At.x > 2.5f, () => Steer(Vector3.right), 4f);
            yield return Until("up", () => _m.State == Move.Ground && At.y > 6.2f, () => Steer(Vector3.forward), 2f);
            yield return RunTo(2.6f, 11.2f);
            yield return Jump();
            yield return Next();

            // 14 BARS
            yield return LineUp();
            yield return RunTo(0f, 3.4f);
            yield return Jump();
            for (int k = 0; k < 3; k++)
            {
                yield return Until("catch a bar", () => _m.State == Move.Bar, () => Toward(0f, 30f), 1.6f);
                float next = 12.5f + 5.5f * k;
                yield return Until("swing", () => k == 2 ? _m.BarAngle > 46f && Vel.y > 3f : Mathf.Abs(LetGo(3.7f) - next) < 0.3f, () => Steer(Vector3.forward), 8f);
                yield return Jump();
            }
            yield return Wait(0.3f);
            yield return Fall(-1f, 0f, 60f);
            yield return Jump();
            yield return Next();

            // 15 ZIPLINE
            yield return LineUp();
            yield return RunTo(0f, 2.6f);
            yield return Jump();
            yield return Until("catch the line", () => _m.State == Move.Zip, () => Toward(0f, At.z + 5f), 1.6f);
            yield return Until("ride", () => _m.State != Move.Zip, () => Steer(Vector3.forward), 9f);
            yield return Next();

            // 16 FLOW
            yield return LineUp();
            yield return RunTo(0f, 4.5f);
            _i.slideHeld = true;
            yield return Until("slide", () => At.z > 32.8f, () => Toward(0f, At.z + 6f));
            yield return Jump();
            _i.slideHeld = false;
            yield return Until("catch the right wall", () => _m.State == Move.WallRun, () => Toward(4.5f, At.z + 6f), 1.6f);
            yield return Until("run it", () => At.z > 60.5f || _m.State != Move.WallRun, () => Steer(Vector3.forward));
            yield return Jump();
            yield return Until("cross", () => _m.State == Move.WallRun, () => Toward(-4.5f, At.z + 6f), 1.6f);
            yield return Until("run the left wall", () => At.z > 81f || _m.State != Move.WallRun, () => Steer(Vector3.forward));
            yield return Jump();
            yield return Wait(0.1f);
            yield return Land(0f, 93f);
            yield return RunTo(0f, 95.6f);
            yield return Jump();
            yield return Dash();
            yield return Wait(0.24f);
            yield return SwingFrom(113f, 9.5f);
            yield return Until("the last ledge", () => _m.State == Move.Ground && At.y > -2.5f, () => Steer(new Vector3(-At.x * 0.2f, 0f, 1f)), 4f);
            yield return Next();
            _i = default;
        }

        IEnumerator Hop(float x)
        {
            Steer(new Vector3(x - At.x, 0f, 2f));
            yield return Jump();
            yield return Until("hop across", () => _m.State == Move.Grind && _m.StateTime < 0.1f, () => Toward(x, At.z + 4f), 1.6f);
        }

        IEnumerator SwingFrom(float z, float past = 6f)
        {
            yield return Until("aim", () => _m.Target != null && Mathf.Abs(Local(_m.Target.transform.position).z - z) < 1f, () => Steer(Vector3.forward), 1.5f);
            _i.hook = _i.hookHeld = true;
            yield return null;
            yield return Until("swing", () => _m.State != Move.Swing || (At.z > z + past && Vel.y > 6f) || (At.z > z + 4f && Vel.y < 0f), () => Steer(new Vector3(-At.x * 0.1f, 0f, 1f)));
            _i.hookHeld = false;
            yield return Wait(0.12f);
        }
    }
}
