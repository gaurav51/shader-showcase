using System.Collections.Generic;
using UnityEngine;

namespace Sunchaser
{
    public class FlockRay
    {
        public enum State { Asleep, Following, Lost }
        public State state;
        public Transform body;
        public Renderer renderer;
        public TrailRenderer trail;
        public Vector3 pos, lastPos;
        public Vector2 slot;
        public float size, phase, age, tint, delay, glow, altitude;
        public Quaternion rot = Quaternion.identity;
    }

    /// <summary>Rays asleep in the sand, and the ones that woke and now ride along. Leaps ripple back through the flock.</summary>
    public class SunchaserFlock
    {
        public const int MaxFollowing = 32;

        public readonly List<FlockRay> rays = new List<FlockRay>();
        public int Following { get; private set; }
        public float pulse;      // 0..1 flash shared by everyone after a perfect landing

        readonly Mesh _mesh;
        readonly Material _skin, _ribbon;
        readonly Transform _root;
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        readonly float[] _altitude = new float[256];
        int _altHead;
        float _altClock;
        const float AltStep = 1f / 60f;

        public SunchaserFlock(Transform root, Mesh mesh, Material skin, Material ribbon)
        {
            _root = root; _mesh = mesh; _skin = skin; _ribbon = ribbon;
        }

        public static TrailRenderer AddTrail(Transform parent, Vector3 at, Material mat, float width, float time, float alpha)
        {
            var go = new GameObject("Ribbon");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var t = go.AddComponent<TrailRenderer>();
            t.sharedMaterial = mat;
            t.time = time;
            t.minVertexDistance = 0.4f;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.1f));
            t.widthMultiplier = width;
            t.startColor = new Color(1, 1, 1, alpha); t.endColor = new Color(1, 1, 1, 0);
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        public FlockRay Spawn(Vector3 pos, bool awake)
        {
            var go = new GameObject("Ray");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _skin;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var r = new FlockRay
            {
                body = go.transform, renderer = mr, pos = pos, lastPos = pos,
                size = Random.Range(1.0f, 1.55f), phase = Random.value * 10f, tint = Random.value * 0.35f,
                rot = Quaternion.LookRotation(Quaternion.Euler(0, Random.Range(-70f, 70f), 0) * Vector3.forward, Dunes.Normal(pos.x, pos.z)),
            };
            r.trail = AddTrail(go.transform, new Vector3(0, 0, -1.2f), _ribbon, 0.26f, 0.55f, 0.6f);
            r.trail.emitting = false;
            rays.Add(r);
            if (awake) Wake(r);
            return r;
        }

        public void Wake(FlockRay r)
        {
            r.state = FlockRay.State.Following;
            r.age = 0f;
            r.trail.emitting = true;
            int k = Following++;
            // Sunflower spiral, pushed forward so the flock is in view, with the lane behind the rider kept clear for the camera.
            float a = k * 2.39996f + 0.9f, rad = 4.6f + 2.3f * Mathf.Sqrt(k);
            r.slot = new Vector2(Mathf.Sin(a) * rad * 1.35f, Mathf.Cos(a) * rad * 0.9f + 5.5f);
            if (Mathf.Abs(r.slot.x) < 3.6f) r.slot.x = r.slot.x < 0 ? -3.6f : 3.6f;
            r.delay = 0.06f + 0.035f * k;
        }

        /// <summary>Knock up to n rays out of the flock.</summary>
        public int Scatter(int n)
        {
            int lost = 0;
            for (int i = rays.Count - 1; i >= 0 && lost < n; i--)
            {
                if (rays[i].state != FlockRay.State.Following) continue;
                rays[i].state = FlockRay.State.Lost;
                rays[i].age = 0f;
                Following--; lost++;
            }
            return lost;
        }

        float AltitudeAgo(float seconds)
        {
            int back = Mathf.Clamp(Mathf.RoundToInt(seconds / AltStep), 0, _altitude.Length - 1);
            return _altitude[(_altHead - back + _altitude.Length) % _altitude.Length];
        }

        public void Tick(float dt, RayMotion lead, Vector3 heading, bool resting, float night, List<Vector4> pillars, SunchaserTerrain terrain)
        {
            _altClock += dt;
            while (_altClock > AltStep) { _altClock -= AltStep; _altHead = (_altHead + 1) % _altitude.Length; _altitude[_altHead] = lead.Altitude; }

            Vector3 right = new Vector3(heading.z, 0f, -heading.x);
            int k = 0;
            for (int i = rays.Count - 1; i >= 0; i--)
            {
                FlockRay r = rays[i];
                r.age += dt;
                r.lastPos = r.pos;
                float flap = 0f, tuck = 0f, bank = 0f;

                if (r.state == FlockRay.State.Asleep)
                {
                    if (r.pos.z < lead.pos.z - 90f) { Remove(i); continue; }
                    r.glow = 0.55f + 0.45f * Mathf.Sin(Time.time * 1.7f + r.phase);
                    r.pos.y = Dunes.Height(r.pos.x, r.pos.z) + 0.05f;
                }
                else if (r.state == FlockRay.State.Following)
                {
                    float join = Mathf.SmoothStep(0f, 1f, r.age / 1.6f);
                    Vector3 want;
                    if (resting)
                    {
                        float ang = k * 2.39996f + Time.time * 0.16f, rad = 5f + 2.2f * Mathf.Sqrt(k);
                        want = lead.pos + new Vector3(Mathf.Sin(ang) * rad, 0, Mathf.Cos(ang) * rad);
                        r.altitude = Mathf.Lerp(r.altitude, 0.5f + 0.4f * Mathf.Sin(Time.time * 0.8f + r.phase), dt * 1.2f);
                    }
                    else
                    {
                        float sway = Mathf.Sin(Time.time * 0.6f + r.phase) * 0.9f;
                        want = lead.pos + right * (r.slot.x + sway) + heading * (r.slot.y + Mathf.Sin(Time.time * 0.43f + r.phase * 2f) * 1.2f);
                        r.altitude = Mathf.Lerp(r.altitude, AltitudeAgo(r.delay) * 0.85f, 1f - Mathf.Exp(-9f * dt));
                        r.pos += new Vector3(lead.vel.x, 0f, lead.vel.z) * (dt * join);
                    }
                    float ease = 1f - Mathf.Exp(-(resting ? 0.9f : 0.4f + 2.4f * join) * dt);
                    r.pos.x = Mathf.Lerp(r.pos.x, want.x, ease); r.pos.z = Mathf.Lerp(r.pos.z, want.z, ease);
                    foreach (Vector4 p in pillars)
                    {
                        float dx = r.pos.x - p.x, dz = r.pos.z - p.y, d = Mathf.Sqrt(dx * dx + dz * dz), min = p.w + 2f;
                        if (d < min && d > 0.01f) r.pos.x += (dx >= 0 ? 1f : -1f) * (min - d);
                    }
                    r.pos.y = Dunes.Height(r.pos.x, r.pos.z) + 0.35f + r.altitude;
                    float airborne = Mathf.Clamp01(r.altitude / 4f);
                    flap = 0.10f + 0.24f * airborne;
                    r.glow = 1f + pulse * 1.6f;

                    Vector3 step = r.pos - r.lastPos;
                    if (step.sqrMagnitude > 1e-6f)
                    {
                        Vector3 up = Vector3.Slerp(Dunes.Normal(r.pos.x, r.pos.z), Vector3.up, airborne);
                        Quaternion goal = Quaternion.LookRotation(step, up);
                        bank = Mathf.Clamp(Mathf.DeltaAngle(r.rot.eulerAngles.y, goal.eulerAngles.y) * 0.06f, -1f, 1f);
                        r.rot = Quaternion.Slerp(r.rot, goal, 1f - Mathf.Exp(-6f * dt));
                    }
                    if (r.altitude < 0.7f && k < 22) terrain.Stamp(r.lastPos, r.pos, 0.55f, 0.8f);
                    k++;
                }
                else
                {
                    if (r.age > 3f) { Remove(i); continue; }
                    float side = r.slot.x < 0 ? -1f : 1f;
                    Vector3 v = lead.vel * 0.55f + right * (side * 16f) + Vector3.up * (12f * Mathf.Max(0f, 1f - r.age * 0.3f));
                    r.pos += v * dt;
                    r.rot = Quaternion.Slerp(r.rot, Quaternion.LookRotation(v), dt * 4f);
                    r.glow = Mathf.Clamp01(1f - r.age / 3f);
                    flap = 0.5f;
                }

                r.phase += dt * (3f + flap * 14f);
                r.body.SetPositionAndRotation(r.pos, r.rot);
                r.body.localScale = Vector3.one * r.size;
                float grow = r.state == FlockRay.State.Lost ? Mathf.Clamp01((3f - r.age) * 1.5f) : 1f;
                _mpb.SetVector("_Anim", new Vector4(r.phase, flap, tuck, bank));
                _mpb.SetVector("_Skin", new Vector4(r.glow * (0.8f + 1.1f * night), grow, r.tint, 0));
                r.renderer.SetPropertyBlock(_mpb);
            }
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 1.4f);
        }

        void Remove(int i) { Object.Destroy(rays[i].body.gameObject); rays.RemoveAt(i); }
    }
}
