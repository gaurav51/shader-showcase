using UnityEngine;

namespace Sunchaser
{
    public enum RayEvent { None, Launch, Perfect, Land, Crash }

    /// <summary>
    /// Momentum riding. Heavy while diving, light while not: press into downslopes, let go on the way up, fly off the crest.
    /// Plain class with no scene dependency, so the self-check can simulate whole runs.
    /// </summary>
    public class RayMotion
    {
        public const float Cruise = 26f, MaxSpeed = 115f;

        public Vector3 pos, vel = Vector3.forward * Cruise;
        public bool grounded = true;
        public float airTime, yaw, bank, impact;
        public float Speed => vel.magnitude;
        public float Altitude => pos.y - Dunes.Height(pos.x, pos.z);

        float _yawRate;

        public RayEvent Step(float dt, float steer, bool dive)
        {
            yaw = Mathf.Atan2(vel.x, vel.z);
            float target = steer * (grounded ? 1.15f : 0.8f);
            if (Mathf.Abs(steer) < 0.05f) target = -yaw * 0.35f;                    // drift back toward the sun
            if (Mathf.Abs(yaw) > 1.15f && yaw * target > 0f) target = -yaw * 0.6f;  // never turn right around
            _yawRate = Mathf.Lerp(_yawRate, target, 1f - Mathf.Exp(-7f * dt));
            bank = _yawRate;
            vel = Quaternion.AngleAxis(_yawRate * dt * Mathf.Rad2Deg, Vector3.up) * vel;

            if (!grounded)
            {
                airTime += dt;
                vel.y -= (dive ? 50f : 13f) * dt;
                vel -= vel * (0.00025f * vel.magnitude * dt);
                pos += vel * dt;
                float ground = Dunes.Height(pos.x, pos.z);
                if (pos.y > ground) return RayEvent.None;

                pos.y = ground;
                Vector3 n = Dunes.Normal(pos.x, pos.z);
                float speed = vel.magnitude, into = Mathf.Max(0f, -Vector3.Dot(vel, n));
                impact = into / Mathf.Max(speed, 1f);
                vel += n * into;
                vel = vel.normalized * (speed * (1f - 0.4f * impact * impact));     // forgiving: most speed survives a landing
                grounded = true;
                float flew = airTime;
                airTime = 0f;
                if (flew < 0.55f) return RayEvent.None;
                if (impact < 0.28f)
                {
                    vel = vel.normalized * Mathf.Min(speed + 8f, MaxSpeed);
                    return RayEvent.Perfect;
                }
                if (impact < 0.5f) return RayEvent.Land;
                vel *= 0.92f;
                return RayEvent.Crash;
            }

            Vector3 normal = Dunes.Normal(pos.x, pos.z);
            vel = Vector3.ProjectOnPlane(vel, normal);
            float g = dive ? 80f : 12f;
            vel += Vector3.ProjectOnPlane(Vector3.down * g, normal) * dt;
            float v = vel.magnitude;
            v -= 0.0009f * v * v * dt;
            if (v < Cruise) v = Mathf.MoveTowards(v, Cruise, 16f * dt);
            vel = vel.normalized * Mathf.Min(v, MaxSpeed);

            Vector3 next = pos + vel * dt;
            float h = Dunes.Height(next.x, next.z);
            float needed = 2f * (next.y - h) / (dt * dt);   // downward acceleration needed to stay on the sand
            pos = next;
            if (needed > g * 1.15f)
            {
                grounded = false;
                airTime = 0f;
                if (!dive) vel.y += 0.10f * v;      // letting go at the crest pops the ray into the air
                return RayEvent.Launch;
            }
            pos.y = h;
            return RayEvent.None;
        }

        /// <summary>Simple rider used behind the title and by the self-check.</summary>
        public bool WantsDive()
        {
            Vector3 flat = new Vector3(vel.x, 0f, vel.z).normalized;
            float look = grounded ? Speed * 0.1f : Mathf.Min(Speed * 0.35f, 40f);
            Vector3 a = pos + flat * look;
            float slope = (Dunes.Height(a.x + flat.x * 3f, a.z + flat.z * 3f) - Dunes.Height(a.x, a.z)) / 3f;
            return slope < (grounded ? -0.03f : -0.08f);
        }
    }
}
