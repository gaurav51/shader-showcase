using UnityEngine;

namespace Vertigo
{
    /// <summary>Turns what the motor reports into dust, sparks, rings, trails, rope, camera kicks and sound.</summary>
    [DefaultExecutionOrder(30)]
    public class RunnerFX : MonoBehaviour
    {
        public RunnerMotor motor;
        public RunnerAvatar avatar;
        public RunnerCamera cam;
        public VertigoAudio sound;
        public ParticleSystem dust, sparks, rings, streaks;
        public TrailRenderer[] trails;
        public LineRenderer rope;
        [Tooltip("Shows where the runner will come down")] public Renderer marker;

        static readonly Color Dust = new Color(1f, 0.93f, 0.85f, 0.5f), Coral = new Color(3.2f, 0.75f, 0.35f), Teal = new Color(0.4f, 2.6f, 2.5f), White = new Color(1.6f, 1.5f, 1.4f);
        readonly Vector3[] _line = new Vector3[24];
        static readonly int Heat = Shader.PropertyToID("_Heat");
        MaterialPropertyBlock _block;
        float _slideDebt, _streakDebt, _ropeAge;

        void Awake() => motor.On += Hit;
        void OnDestroy() { if (motor != null) motor.On -= Hit; }

        void Hit(Beat b, Vector3 at, float power)
        {
            Vector3 v = motor.Velocity, feet = motor.Position + Vector3.up * 0.06f;
            switch (b)
            {
                case Beat.Jump: Puff(feet, 7, 2.2f); sound.Jump(1f); break;
                case Beat.SlideJump: Puff(feet, 12, 3f); Ring(feet, Vector3.up, 2.4f, White); sound.Jump(0.85f); cam.Kick(5f); break;
                case Beat.DoubleJump: for (int i = 0; i < 3; i++) Spray(motor.Position + Vector3.up * 1.2f - motor.Facing * 0.25f, Vector3.down * (6f + 4f * i), 8, Teal); Puff(feet, 6, 1.6f); sound.Jump(1.35f); sound.Whoosh(0.45f, 1.5f); break;      // a burst from the pack
                case Beat.WallJump: Ring(motor.Position + Vector3.up * 0.7f - motor.WallNormal * 0.3f, motor.WallNormal, 2.4f, Coral); Spray(at + Vector3.up * 0.5f, motor.WallNormal * 5f, 14, Coral); sound.Jump(1.15f); cam.Kick(3f); break;
                case Beat.Dash: Ring(motor.Position + Vector3.up, motor.Facing, 3f, White); cam.Kick(11f); cam.Shake(0.22f); sound.Whoosh(); break;
                case Beat.Land:
                    float k = Mathf.InverseLerp(4f, 28f, power);
                    Puff(feet, 5 + (int)(k * 26f), 2f + k * 5f);
                    if (k > 0.3f) Ring(feet, Vector3.up, 2f + k * 3.5f, White * 0.8f);
                    cam.Shake(k * 0.65f);
                    sound.Land(k);
                    break;
                case Beat.Slide: Puff(feet, 8, 2.5f); sound.Whoosh(0.35f, 0.7f); break;
                case Beat.WallRun: Spray(at, v * 0.2f, 12, Coral); sound.Land(0.15f); break;
                case Beat.Grab: Puff(at, 6, 1f); sound.Land(0.12f); break;
                case Beat.Mantle: sound.Whoosh(0.2f, 1.3f); break;
                case Beat.Hook: _ropeAge = 0f; Ring(at, (at - motor.Position).normalized, 3f, Teal); Spray(at, Vector3.zero, 20, Teal); sound.Hook(); break;
                case Beat.Unhook: Ring(motor.Position + Vector3.up, v.normalized, 2.6f, Teal); sound.Whoosh(0.5f, 1.2f); cam.Kick(6f); break;
                case Beat.Shatter: cam.Shake(0.7f); cam.Kick(10f); sound.Shatter(); break;
                case Beat.Vault: Puff(at, 6, 1.4f); sound.Whoosh(0.4f, 1.25f); sound.Land(0.1f); break;
                case Beat.Rail: Spray(at, Vector3.up * 3f, 26, Coral); sound.Clank(); cam.Shake(0.18f); break;
                case Beat.Glide: Ring(motor.Position + Vector3.up * 2.4f, Vector3.up, 3f, Coral * 0.6f); sound.Whoosh(0.6f, 0.75f); break;
                case Beat.Slam: Ring(motor.Position + Vector3.up, Vector3.up, 2.2f, Coral); sound.Jump(0.7f); break;
                case Beat.SlamHit:
                    Puff(feet, 34, 8f);
                    Ring(feet, Vector3.up, 6f, Coral);
                    Ring(feet, Vector3.up, 3.6f, White);
                    Spray(feet, Vector3.up * 5f, 26, Coral);
                    cam.Shake(0.75f); cam.Kick(9f);
                    sound.Land(1f);
                    break;
                case Beat.SlamJump: Puff(feet, 16, 4f); Ring(feet, Vector3.up, 4f, Teal); Ring(feet + Vector3.up, Vector3.up, 2.6f, White); sound.Jump(0.75f); sound.Whoosh(0.7f, 1.1f); cam.Kick(8f); break;
                case Beat.Roll: Puff(feet, 16, 3f); cam.Shake(Mathf.InverseLerp(8f, 28f, power) * 0.4f); sound.Land(0.35f); sound.Whoosh(0.35f, 0.8f); break;
                case Beat.Stumble: Puff(feet, 26, 5f); cam.Shake(0.7f); sound.Land(0.9f); break;
                case Beat.WallClimb: Puff(at, 5, 1.2f); sound.Step(0.8f); break;
                case Beat.Bar: Puff(at, 4, 0.8f); sound.Clank(); break;
                case Beat.Zip: Spray(at, Vector3.up * 1.5f, 14, White); sound.Clank(); break;
                case Beat.Respawn: foreach (var t in trails) t.Clear(); break;
            }
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime, speed = motor.Velocity.magnitude;
            var s = motor.State;
            Vector3 feet = motor.RenderPosition + Vector3.up * 0.05f;

            if (avatar.FootDown && (s == Move.Ground || s == Move.WallRun))
            {
                if (s == Move.WallRun) Spray(avatar.FootWorld + Vector3.up * 0.1f, motor.WallNormal * 2f + motor.Velocity * 0.15f, 4, Coral);
                else if (speed > 7f) Puff(feet, 2, 0.8f);
                sound.Step(Mathf.InverseLerp(2f, 13f, speed));
            }
            if (s == Move.Slide || s == Move.WallSlide)
            {
                for (_slideDebt += dt * (s == Move.Slide ? 70f : 26f); _slideDebt > 1f; _slideDebt--)
                {
                    if (s == Move.Slide && speed > 9f && Random.value < 0.45f) Spray(feet, -motor.Velocity * 0.15f + Vector3.up * 2f, 1, Coral);
                    else Puff(s == Move.Slide ? feet : motor.RenderPosition + motor.Facing * 0.3f + Vector3.up * 0.3f, 1, 1.2f);
                }
            }

            if (s == Move.Grind)
                for (_slideDebt += dt * 150f; _slideDebt > 1f; _slideDebt--) Spray(feet, motor.Velocity * 0.35f + Vector3.up * 1.5f, 1, Coral);

            if (s == Move.Zip)
                for (_slideDebt += dt * 30f; _slideDebt > 1f; _slideDebt--) Spray(avatar.HandWorld, motor.Velocity * 0.4f, 1, White);

            // air streaming past, only when it is earned
            float rush = Mathf.InverseLerp(12.5f, 22f, speed);
            Vector3 dir = speed > 0.1f ? motor.Velocity / speed : Vector3.forward;
            for (_streakDebt += dt * rush * 90f; _streakDebt > 1f; _streakDebt--)
            {
                Vector3 off = Vector3.ProjectOnPlane(Random.onUnitSphere, dir).normalized * Random.Range(1.6f, 4.5f);
                streaks.Emit(new ParticleSystem.EmitParams { position = motor.RenderPosition + Vector3.up + dir * Random.Range(4f, 14f) + off, velocity = -dir * 9f, startColor = new Color(1f, 1f, 1f, 0.35f * rush) }, 1);
            }

            bool hot = s == Move.Dash || s == Move.Slam || speed > 13.5f;
            foreach (var t in trails) t.emitting = hot;

            rope.enabled = s == Move.Swing && motor.Hook != null;
            if (rope.enabled)
            {
                // it whips out, then snaps straight
                _ropeAge += dt;
                Vector3 a = avatar.HandWorld, b = motor.Hook.transform.position, side = Vector3.Cross(b - a, Vector3.up).normalized;
                float slack = Mathf.Exp(-_ropeAge * 11f) * 0.9f;
                for (int i = 0; i < _line.Length; i++)
                {
                    float t = i / (_line.Length - 1f);
                    _line[i] = Vector3.Lerp(a, b, t) + side * (Mathf.Sin(t * 22f - _ropeAge * 40f) * slack * Mathf.Sin(t * Mathf.PI));
                }
                rope.positionCount = _line.Length;
                rope.SetPositions(_line);
            }
            float drop = 0f;
            RaycastHit floor = default;
            marker.enabled = s != Move.Ground && s != Move.Slide && s != Move.Hang && s != Move.Grind && s != Move.Crouch && s != Move.Roll && Physics.Raycast(motor.RenderPosition + Vector3.up * 0.5f, Vector3.down, out floor, 40f, RunnerMotor.Solid, QueryTriggerInteraction.Ignore) && (drop = floor.distance - 0.5f) > 0.25f;
            if (marker.enabled)
            {
                marker.transform.SetPositionAndRotation(floor.point + floor.normal * 0.04f, Quaternion.LookRotation(-floor.normal));
                marker.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.7f, drop / 12f);
                _block ??= new MaterialPropertyBlock();
                _block.SetFloat(Heat, Mathf.Clamp01(drop * 1.5f));
                marker.SetPropertyBlock(_block);
            }
            sound.Wind(Mathf.InverseLerp(6f, 26f, speed), s == Move.Slide ? Mathf.InverseLerp(3f, 14f, speed) : s == Move.WallSlide ? 0.35f : 0f, s == Move.Grind || s == Move.Zip);
        }

        void Puff(Vector3 at, int n, float push)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 c = Random.insideUnitCircle;
                dust.Emit(new ParticleSystem.EmitParams { position = at + new Vector3(c.x, 0.05f, c.y) * 0.25f, velocity = new Vector3(c.x * push, Random.Range(0.2f, 1f), c.y * push) + motor.Velocity * 0.12f, startColor = Dust }, 1);
            }
        }

        void Spray(Vector3 at, Vector3 bias, int n, Color c)
        {
            for (int i = 0; i < n; i++) sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = bias + Random.insideUnitSphere * 4.5f, startColor = c }, 1);
        }

        void Ring(Vector3 at, Vector3 normal, float size, Color c)
        {
            Vector3 e = Quaternion.LookRotation(normal).eulerAngles;
            rings.Emit(new ParticleSystem.EmitParams { position = at, velocity = Vector3.zero, rotation3D = e, startSize = size, startColor = c }, 1);
        }
    }
}
