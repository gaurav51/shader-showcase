using System.Collections.Generic;
using UnityEngine;

namespace Sunchaser
{
    /// <summary>Lays ruins, bones, sleeping rays and sun gates ahead of the rider, and clears what has been passed.</summary>
    public class SunchaserWorld
    {
        public const float GateRadius = 42f;
        const float Ahead = 1700f, GateSpacing = 1150f;

        public class Gate { public Vector3 pos; public Renderer renderer; public float glow; public bool passed; }
        class Piece { public Transform t; public Vector3 pos; public float age, sink; }

        /// <summary>Everything solid: x, z, top height, radius.</summary>
        public readonly List<Vector4> pillars = new List<Vector4>();
        public readonly List<Vector4> near = new List<Vector4>();
        public readonly List<Gate> gates = new List<Gate>();

        readonly List<Piece> _pieces = new List<Piece>();
        readonly Transform _root;
        readonly Mesh[] _monoliths;
        readonly Mesh _gateMesh, _ribMesh;
        readonly Material _stone;
        readonly SunchaserFlock _flock;
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        readonly Vector4[] _upload = new Vector4[24];
        float _nextZ = 170f, _nextGate = 620f, _sortClock;
        int _beat;

        public SunchaserWorld(Transform root, Mesh[] monoliths, Mesh gate, Mesh rib, Material stone, SunchaserFlock flock)
        {
            _root = root; _monoliths = monoliths; _gateMesh = gate; _ribMesh = rib; _stone = stone; _flock = flock;
        }

        Renderer Place(Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale, float bone, float glow, float sink)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(pos + Vector3.down * sink, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _stone;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mpb.SetVector("_Stone", new Vector4(glow, bone, Random.value, 0));
            r.SetPropertyBlock(_mpb);
            _pieces.Add(new Piece { t = go.transform, pos = pos, sink = sink });
            return r;
        }

        /// <summary>Slide along z to the nearest ridge (sign 1) or hollow (sign -1).</summary>
        static float Seek(float x, float z, float reach, float sign)
        {
            float best = z, score = float.MinValue;
            for (float d = -reach; d <= reach; d += 6f)
            {
                float h = Dunes.Height(x, z + d) * sign;
                if (h > score) { score = h; best = z + d; }
            }
            return best;
        }

        void Monoliths(float x, float z)
        {
            int n = Random.Range(3, 7);
            float side = Random.value < 0.5f ? -1f : 1f, cx = x + side * Random.Range(18f, 80f);
            for (int i = 0; i < n; i++)
            {
                float px = cx + Random.Range(-32f, 32f), pz = z + Random.Range(-38f, 38f);
                float h = Mathf.Lerp(9f, 40f, Mathf.Pow(Random.value, 1.8f)), w = h * Random.Range(0.13f, 0.2f) + 0.8f;
                float foot = 2.5f + w * 0.8f;                 // deep enough that a steep slope never shows the base
                Vector3 p = Dunes.OnGround(px, pz, -foot);
                h += foot;
                Place(_monoliths[Random.Range(0, _monoliths.Length)], p,
                    Quaternion.Euler(Random.Range(-7f, 7f), Random.value * 360f, Random.Range(-9f, 9f)), new Vector3(w, h, w), 0f, Random.value < 0.5f ? 0.8f : 0.05f, h);
                pillars.Add(new Vector4(px, pz, p.y + h, w * 0.75f));
            }
        }

        void Skeleton(float x, float z)
        {
            z = Seek(x, z, 60f, -1f);
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f), size = 9f + 10f * Mathf.Sin(Mathf.PI * (0.18f + f * 0.72f));
                float pz = z + (i - n * 0.5f) * 13f, bend = x + Mathf.Sin(f * 2.4f) * 9f;
                for (int s = -1; s <= 1; s += 2)
                {
                    if (Random.value < 0.12f) continue;
                    float px = bend + s * size;
                    Vector3 p = Dunes.OnGround(px, pz, -1.5f);
                    Place(_ribMesh, p, Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(-8f, 8f), 0), new Vector3(-s, 1.15f, 1f) * size, 1f, 0f, size * 1.5f);
                    pillars.Add(new Vector4(px, pz, p.y + size * 0.9f, size * 0.09f + 0.3f));
                }
                if (i % 2 == 0) _flock.Spawn(Dunes.OnGround(bend, pz), false);
            }
        }

        void Sleepers(float x, float z)
        {
            int n = Random.Range(3, 6);
            float curve = Random.Range(-7f, 7f), lane = x + Random.Range(-26f, 26f);
            for (int i = 0; i < n; i++)
                _flock.Spawn(Dunes.OnGround(lane + curve * i + Mathf.Sin(i * 1.3f) * 3f, z + i * 15f), false);
        }

        void AddGate(float x, float z)
        {
            z = Seek(x, z, 90f, 1f);
            const float sunk = 9f;
            Vector3 p = Dunes.OnGround(x, z, -sunk);
            var g = new Gate { pos = p, glow = 0.5f };
            g.renderer = Place(_gateMesh, p, Quaternion.Euler(0, Random.Range(-6f, 6f), Random.Range(-12f, 12f)), Vector3.one * GateRadius, 0f, g.glow, 0f);
            gates.Add(g);
            float leg = Mathf.Sqrt(GateRadius * GateRadius - sunk * sunk);
            for (int s = -1; s <= 1; s += 2) pillars.Add(new Vector4(x + s * leg, z, p.y + 30f, 4.6f));
        }

        public void Tick(float dt, Vector3 rider, float yaw)
        {
            float drift = Mathf.Tan(Mathf.Clamp(yaw, -0.8f, 0.8f));
            while (_nextGate < rider.z + Ahead * 1.35f) { AddGate(rider.x + drift * 120f, _nextGate); _nextGate += GateSpacing; }
            while (_nextZ < rider.z + Ahead)
            {
                float x = rider.x + drift * Mathf.Min(_nextZ - rider.z, 500f) + Random.Range(-45f, 45f);
                // Fixed rhythm with random content: something to wake, something to dodge, bones now and then.
                switch (_beat++ % 5)
                {
                    case 0: case 2: Sleepers(x, _nextZ); break;
                    case 1: Monoliths(x, _nextZ); Sleepers(x, _nextZ + 30f); break;
                    case 3: Monoliths(x, _nextZ); break;
                    case 4: Skeleton(x, _nextZ); break;
                }
                _nextZ += Random.Range(105f, 165f);
            }

            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                Piece p = _pieces[i];
                if (p.pos.z < rider.z - 130f) { Object.Destroy(p.t.gameObject); _pieces.RemoveAt(i); continue; }
                if (p.sink <= 0f || p.age > 1f) continue;
                p.age += dt / 2.5f;                                    // rises out of the sand instead of popping in
                p.t.position = p.pos + Vector3.down * (p.sink * (1f - Mathf.SmoothStep(0f, 1f, p.age)));
            }
            pillars.RemoveAll(p => p.y < rider.z - 130f);
            gates.RemoveAll(g => g.pos.z < rider.z - 130f);
            foreach (Gate g in gates)
            {
                g.glow = Mathf.MoveTowards(g.glow, g.passed ? 4f : 0.9f, dt * 5f);
                _mpb.SetVector("_Stone", new Vector4(g.glow, 0, 0.3f, 0));
                g.renderer.SetPropertyBlock(_mpb);
            }

            _sortClock -= dt;
            if (_sortClock <= 0f)
            {
                _sortClock = 0.15f;
                near.Clear();
                foreach (Vector4 p in pillars) if (p.y < rider.z + 420f && Mathf.Abs(p.x - rider.x) < 320f) near.Add(p);
                near.Sort((a, b) => Sq(a, rider).CompareTo(Sq(b, rider)));
                if (near.Count > _upload.Length) near.RemoveRange(_upload.Length, near.Count - _upload.Length);
                near.CopyTo(_upload);
                Shader.SetGlobalVectorArray("_ScPillars", _upload);
                Shader.SetGlobalInt("_ScPillarCount", near.Count);
            }
        }

        static float Sq(Vector4 p, Vector3 r) => (p.x - r.x) * (p.x - r.x) + (p.y - r.z) * (p.y - r.z);
    }
}
