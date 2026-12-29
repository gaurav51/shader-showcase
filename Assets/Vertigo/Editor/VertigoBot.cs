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
            _i.jump = _i.dash = _i.hook = false;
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

            // 8 FLOW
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
