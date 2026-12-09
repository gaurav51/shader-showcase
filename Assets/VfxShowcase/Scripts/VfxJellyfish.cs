using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Swims a small swarm of jellyfish. Each bell pulses on its own period (fast contraction, slow
    /// relaxation), and every stroke pushes it upward along its own heading before it drifts and
    /// sinks again; bells that rise too high are gently steered back down. The pulse value goes to
    /// the bell shader through a MaterialPropertyBlock. Tentacles are LineRenderers simulated as
    /// follow-the-leader chains with gravity and sway, so they trail and coil behind each stroke.
    /// </summary>
    public class VfxJellyfish : MonoBehaviour
    {
        [System.Serializable]
        public class Jelly
        {
            public Transform bell;
            public Renderer bellRenderer;
            public LineRenderer[] tentacles;
            public float period = 2.2f;
            public float phase;
            public float strokeSpeed = 0.9f;
            public float tentacleLength = 1.6f;
            public float rimRadius = 0.32f;
            [System.NonSerialized] public Vector3 velocity;
            [System.NonSerialized] public Vector3[][] points;
        }

        public Jelly[] jellies;
        public Vector2 heightRange = new Vector2(1.2f, 4.2f);
        public float roamRadius = 3f;
        public int tentaclePoints = 14;

        MaterialPropertyBlock _mpb;
        static readonly int PulseId = Shader.PropertyToID("_Pulse");

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
            if (jellies == null) return;
            foreach (var j in jellies)
            {
                if (j == null || j.bell == null || j.tentacles == null) continue;
                j.points = new Vector3[j.tentacles.Length][];
                for (int k = 0; k < j.tentacles.Length; k++)
                {
                    var pts = new Vector3[tentaclePoints];
                    Vector3 root = TentacleRoot(j, k);
                    for (int p = 0; p < pts.Length; p++) pts[p] = root + Vector3.down * (j.tentacleLength * p / (pts.Length - 1));
                    j.points[k] = pts;
                    if (j.tentacles[k] != null)
                    {
                        j.tentacles[k].positionCount = pts.Length;
                        j.tentacles[k].useWorldSpace = true;
                    }
                }
            }
        }

        Vector3 TentacleRoot(Jelly j, int k)
        {
            float a = (k + 0.5f) / j.tentacles.Length * Mathf.PI * 2f;
            float s = j.bell.lossyScale.x;
            return j.bell.TransformPoint(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * j.rimRadius * 0.8f) + Vector3.down * 0.02f * s;
        }

        static float Pulse(float t01)
        {
            // Quick contraction (first 30 %), slow relaxation.
            return t01 < 0.3f ? Mathf.SmoothStep(0f, 1f, t01 / 0.3f) : Mathf.SmoothStep(1f, 0f, (t01 - 0.3f) / 0.7f);
        }

        void Update()
        {
            if (jellies == null || _mpb == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float time = Time.time;
            Vector3 home = transform.position;

            foreach (var j in jellies)
            {
                if (j == null || j.bell == null) continue;
                float cycle = (time / j.period + j.phase) % 1f;
                float pulse = Pulse(cycle);

                Vector3 local = j.bell.position - home;
                // Thrust only while contracting, along the bell's up axis. Above the band the jelly
                // stops swimming and sinks back down, the way real jellies rest between bouts.
                bool tooHigh = local.y > heightRange.y;
                if (cycle < 0.3f) j.velocity += j.bell.up * (j.strokeSpeed * 3.2f * dt * (tooHigh ? 0.1f : 1f));
                j.velocity += Vector3.down * ((tooHigh ? 0.5f : 0.12f) * dt);   // slight negative buoyancy
                j.velocity *= Mathf.Exp(-1.6f * dt);                    // water drag

                // Keep inside the tank: steer back toward home horizontally and within the height band.
                Vector3 flat = new Vector3(local.x, 0f, local.z);
                Vector3 steer = Vector3.zero;
                if (flat.magnitude > roamRadius)
                {
                    steer -= flat.normalized * 0.6f;
                    // Tilting alone is too weak against the wander; a soft current pushes strays back in.
                    j.velocity -= flat.normalized * ((flat.magnitude - roamRadius + 0.3f) * 1.2f * dt);
                }
                if (local.y < heightRange.x) steer += Vector3.up * 0.8f;
                // Swim heading tilts toward the steering direction plus a lazy wander.
                Vector3 wander = new Vector3(Mathf.Sin(time * 0.31f + j.phase * 9f), 0f, Mathf.Cos(time * 0.27f + j.phase * 7f)) * 0.25f;
                Vector3 desiredUp = (Vector3.up + steer + wander).normalized;
                j.bell.rotation = Quaternion.Slerp(j.bell.rotation, Quaternion.FromToRotation(Vector3.up, desiredUp), dt * 0.8f);
                j.bell.position += j.velocity * dt;

                if (j.bellRenderer != null)
                {
                    j.bellRenderer.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(PulseId, pulse);
                    j.bellRenderer.SetPropertyBlock(_mpb);
                }

                if (j.points == null || j.tentacles == null) continue;
                for (int k = 0; k < j.tentacles.Length; k++)
                {
                    var lr = j.tentacles[k];
                    var pts = j.points[k];
                    if (lr == null || pts == null) continue;
                    float seg = j.tentacleLength / (pts.Length - 1);
                    pts[0] = TentacleRoot(j, k);
                    for (int p = 1; p < pts.Length; p++)
                    {
                        // Sag under gravity and sway, then constrain to segment length (follow the leader).
                        float sway = Mathf.Sin(time * 1.7f + p * 0.55f + k * 1.3f + j.phase * 5f) * 0.25f;
                        Vector3 target = pts[p] + new Vector3(sway, -0.6f, sway * 0.6f) * dt;
                        Vector3 dir = target - pts[p - 1];
                        if (dir.sqrMagnitude < 1e-8f) dir = Vector3.down;
                        pts[p] = pts[p - 1] + dir.normalized * seg;
                    }
                    lr.SetPositions(pts);
                }
            }
        }
    }
}
