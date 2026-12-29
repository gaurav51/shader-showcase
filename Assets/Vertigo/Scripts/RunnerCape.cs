using UnityEngine;

namespace Vertigo
{
    /// <summary>A cape: a small sheet of cloth pinned across the shoulders, kept off the back and the legs.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class RunnerCape : MonoBehaviour
    {
        [Tooltip("Metres across the shoulders and along the hem")] public float shoulders = 0.34f, hem = 1f;
        public float length = 0.85f;

        const int Across = 9, Down = 11, Count = Across * Down;
        const float Step = 1f / 120f;

        readonly Vector3[] _p = new Vector3[Count], _q = new Vector3[Count], _rest = new Vector3[Count], _pin = new Vector3[Across], _pinWas = new Vector3[Across];
        Mesh _mesh;
        float _left;
        bool _ready;

        void Awake()
        {
            var tri = new int[(Across - 1) * (Down - 1) * 6];
            int t = 0;
            for (int y = 0; y < Down; y++)
                for (int x = 0; x < Across; x++)
                {
                    float k = y / (Down - 1f);
                    int i = y * Across + x;
                    _rest[i] = new Vector3((x / (Across - 1f) - 0.5f) * Mathf.Lerp(shoulders, hem, Mathf.Sqrt(k)), -k * length, 0f);
                    if (x == Across - 1 || y == Down - 1) continue;
                    tri[t++] = i; tri[t++] = i + 1; tri[t++] = i + Across;
                    tri[t++] = i + 1; tri[t++] = i + Across + 1; tri[t++] = i + Across;
                }
            _mesh = new Mesh { name = "Cape" };
            _mesh.MarkDynamic();
            _mesh.vertices = _rest;
            _mesh.triangles = tri;
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        void OnEnable() => _ready = false;
        void OnDestroy() => Destroy(_mesh);

        public void Drop() => _ready = false;

        /// <summary>Moves the cloth on by one frame. Neck and torso say where it hangs, the bones what it must stay out of.</summary>
        public void Follow(Vector3 neck, Quaternion torso, RunnerSkeleton body, float dt)
        {
            for (int x = 0; x < Across; x++)
            {
                float u = x / (Across - 1f) * 2f - 1f;
                _pin[x] = neck + torso * new Vector3(u * shoulders * 0.5f, -0.05f, -0.13f + 0.05f * u * u);        // round the back of the shoulders
            }
            if (!_ready || (_pin[0] - _pinWas[0]).sqrMagnitude > 9f)
            {
                for (int i = 0; i < Count; i++) _p[i] = _q[i] = neck + torso * (_rest[i] + new Vector3(0f, -0.05f, -0.16f - 0.1f * i / Count));
                _pin.CopyTo(_pinWas, 0);
                _left = 0f;
                _ready = true;
            }

            _left += dt;
            int steps = Mathf.FloorToInt(_left / Step);
            _left -= steps * Step;
            Vector3 hips = body[HumanBodyBones.Hips].position, front = torso * Vector3.forward, behind = front * -0.03f, head = body[HumanBodyBones.Head].position + torso * Vector3.up * 0.1f;
            for (int s = 1; s <= steps; s++)
            {
                float time = Time.time - (steps - s) * Step;
                for (int x = 0; x < Across; x++) { _q[x] = _p[x]; _p[x] = Vector3.Lerp(_pinWas[x], _pin[x], s / (float)steps); }
                for (int i = Across; i < Count; i++)
                {
                    Vector3 v = (_p[i] - _q[i]) / Step;
                    float down = i / Across / (Down - 1f), wave = Mathf.Sin(time * 8f - down * 4.5f + (i % Across) * 0.35f);
                    Vector3 lift = Vector3.Cross(_p[i] - _p[i - Across], torso * Vector3.right).normalized;     // ripples run down it, stronger in more wind
                    Vector3 a = Vector3.down * 11f - new Vector3(v.x * 2.3f, v.y * 1.3f, v.z * 2.3f) + lift * (wave * down * Mathf.Min(v.magnitude, 14f) * 0.9f);
                    _q[i] = _p[i];
                    _p[i] += (v + a * Step) * Step;
                }
                for (int k = 0; k < 5; k++)
                {
                    for (int y = 0; y < Down; y++)
                        for (int x = 0; x < Across; x++)
                        {
                            int i = y * Across + x;
                            if (x + 1 < Across) Tie(i, i + 1, 1f, 1f);
                            if (y + 1 < Down) Tie(i, i + Across, 1f, 1f);
                            if (x + 1 < Across && y + 1 < Down) { Tie(i, i + Across + 1, 0.85f, 1f); Tie(i + 1, i + Across, 0.85f, 1f); }
                            if (x + 2 < Across) Tie(i, i + 2, 0.8f, 1f);      // stiff enough not to crumple
                            if (y + 2 < Down) Tie(i, i + 2 * Across, 0.8f, 1f);
                        }
                    for (int i = Across; i < Count; i++)
                    {
                        // it hangs behind the back and never blows round to the front
                        float ahead = Vector3.Dot(_p[i] - neck, front) + 0.06f;
                        if (ahead > 0f) _p[i] -= front * ahead;
                        Clear(i, hips + behind, neck + behind, 0.19f);
                        Clear(i, neck, head, 0.14f);
                        for (int leg = 0; leg < 2; leg++)
                        {
                            Vector3 knee = body[HumanBodyBones.LeftLowerLeg + leg].position;
                            Clear(i, body[HumanBodyBones.LeftUpperLeg + leg].position, knee, 0.11f);
                            Clear(i, knee, body[HumanBodyBones.LeftFoot + leg].position, 0.08f);
                        }
                    }
                }
            }
            if (steps > 0) _pin.CopyTo(_pinWas, 0);

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            // drawn between steps and hung from where the shoulders are now, or it would trail them by a step
            Vector3 lead = _pin[Across / 2] - Vector3.Lerp(_q[Across / 2], _p[Across / 2], _left / Step);
            for (int i = 0; i < Count; i++) _drawn[i] = Vector3.Lerp(_q[i], _p[i], _left / Step) + lead;
            for (int x = 0; x < Across; x++) _drawn[x] = _pin[x];
            _mesh.vertices = _drawn;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }

        readonly Vector3[] _drawn = new Vector3[Count];

        // Keeps two points between least and most of the distance they were cut with.
        void Tie(int a, int b, float least, float most)
        {
            Vector3 d = _p[b] - _p[a];
            float far = d.magnitude, cut = Vector3.Distance(_rest[a], _rest[b]), want = Mathf.Clamp(far, cut * least, cut * most);
            if (far < 1e-5f || far == want) return;
            d *= (far - want) / far;
            if (b < Across) return;
            if (a < Across) { _p[b] -= d; return; }
            _p[a] += d * 0.5f;
            _p[b] -= d * 0.5f;
        }

        void Clear(int i, Vector3 a, Vector3 b, float radius)
        {
            Vector3 ab = b - a, off = _p[i] - (a + ab * Mathf.Clamp01(Vector3.Dot(_p[i] - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f)));
            float far = off.magnitude;
            if (far < radius && far > 1e-5f) _p[i] += off * ((radius - far) / far);
        }
    }
}
