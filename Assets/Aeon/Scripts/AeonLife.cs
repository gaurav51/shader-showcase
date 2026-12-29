using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Aeon
{
    /// <summary>All that grows, walks, is built and falls down. Each thing knows the age it appears and the age it ends; the time field does the rest.</summary>
    public class AeonLife
    {
        struct Inst { public Vector4 place, size, tint; }
        struct Spark { public Vector4 a, b, c; }
        class Site { public float x, z, yaw, sx, sy, seed, late, born, grown, dying, dead; public Color tint = Color.white; public bool ruins, wet; }

        class Kind
        {
            public Mesh mesh; public Site[] sites; public Inst[] data; public GraphicsBuffer buffer; public MaterialPropertyBlock block; public int count; public bool shadows; public float move;
        }

        readonly List<Kind> _still = new(); readonly AeonWorld _w; readonly Material _mat, _glow; readonly Random _r = new(11);
        readonly Kind _saur, _mam, _deer, _bird, _whale, _boat, _car, _ship, _cloud, _rocket, _halo;
        readonly Spark[] _sparks = new Spark[2600]; GraphicsBuffer _sparkBuffer; int _sparkCount; readonly MaterialPropertyBlock _sparkBlock = new(); readonly Mesh _quad = AeonMeshes.Quad();
        int _seen = -1;
        public Vector3 eye;     // clouds step aside for a camera that comes close
        public int Drawn { get; private set; }

        float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        static float Smooth(float a, float b, float x) => AeonWorld.Smooth(a, b, x);

        public AeonLife(AeonWorld world, Material thing, Material glow)
        {
            _w = world; _mat = thing; _glow = glow;
            Vector2 town = AeonWorld.Town;
            float Town(float x, float z) => (new Vector2(x, z) - town).magnitude;

            // -- wild things, scattered where the ground suits them
            Site[] Scatter(int n, float lo, float hi, float age, Func<float, float, bool> where, Action<Site> make)
            {
                var list = new List<Site>();
                for (int tries = 0; list.Count < n && tries < n * 30; tries++)
                {
                    float x = R(-19, 19), z = R(-19, 19); if (x * x + z * z > 361f) continue;
                    float y = _w.Height(x, z, age), slope = Mathf.Abs(_w.Height(x + 0.2f, z, age) - y) + Mathf.Abs(_w.Height(x, z + 0.2f, age) - y);
                    if (y < lo || y > hi || slope > 0.26f || !where(x, z)) continue;
                    var s = new Site { x = x, z = z, yaw = R(0, 6.28f), seed = R(0, 1), late = R(-0.22f, 0.22f) }; make(s); list.Add(s);
                }
                return list.ToArray();
            }
            void Life(Site s, float born, float grown, float dying, float dead) { s.born = born; s.grown = grown; s.dying = dying; s.dead = dead; }
            void Size(Site s, float h, float wide = 1f) { s.sy = h; s.sx = h * wide; }
            bool Wood(float x, float z, float k) => Mathf.PerlinNoise(x * 0.33f + 40f, z * 0.33f + 9f) > k;
            Color Leaf(float warm) => new(1f + R(-0.1f, 0.35f) * warm, 1f + R(-0.15f, 0.15f), 1f + R(-0.2f, 0.1f));

            Add(AeonMeshes.Shard(), 0, true, Scatter(260, 0.02f, 3f, 0.6f, (x, z) => true, s => { Life(s, 0.1f, 0.5f, 1.2f, 2f); Size(s, R(0.3f, 1.1f)); }));
            Add(AeonMeshes.Reef(), 0, false, Scatter(700, -0.45f, 0.55f, 2.4f, (x, z) => true, s => { Life(s, 1.9f, 2.5f, 3f, 3.5f); Size(s, R(0.25f, 0.6f), 1.2f); s.wet = true; }));
            Add(AeonMeshes.Cycad(), 1, true, Scatter(4200, 0.22f, 2.2f, 3.4f, (x, z) => Wood(x, z, 0.30f), s => { Life(s, 2.7f, 3.5f, 4.5f, 4.95f); Size(s, R(0.5f, 1.0f)); s.tint = Leaf(1); }));
            Add(AeonMeshes.Giant(), 1, true, Scatter(2600, 0.25f, 2.0f, 4.2f, (x, z) => Wood(x, z, 0.52f), s => { Life(s, 3.4f, 4.2f, 4.62f, 5f); Size(s, R(1.1f, 2.1f)); s.tint = Leaf(0.6f); }));
            Add(AeonMeshes.Conifer(), 1, true, Scatter(3600, 0.22f, 2.9f, 6f, (x, z) => Wood(x + 9, z, 0.36f) && Town(x, z) > 5.6f, s =>
            {
                float d = Town(s.x, s.z); Life(s, 4.8f, 5.7f, d < 9f ? 6.3f + (d - 5f) * 0.25f : 8.6f, d < 9f ? 6.9f + (d - 5f) * 0.25f : 9.6f); if (_w.Height(s.x, s.z, 6f) > 1.1f) { s.dying = 10.7f; s.dead = 11.4f; } Size(s, R(0.45f, 1.05f), 0.9f); s.tint = Leaf(0.3f);
            }));
            Add(AeonMeshes.Broadleaf(), 1, true, Scatter(3400, 0.20f, 1.6f, 6.5f, (x, z) => Wood(x, z + 5, 0.40f) && Town(x, z) > 5.4f, s => { float d = Town(s.x, s.z); bool cut = d < 9.5f && R(0, 1) < 0.75f; Life(s, 5.6f, 6.3f, cut ? 6.4f : 10.7f, cut ? 7f : 11.3f); Size(s, R(0.45f, 0.85f)); s.tint = Leaf(1.4f); }));
            // the forest that takes the town back
            Add(AeonMeshes.Broadleaf(), 1, true, Scatter(2600, 0.16f, 1.6f, 10f, (x, z) => Town(x, z) < 9.5f, s => { Life(s, 9.95f, 10.6f, 10.8f, 11.35f); Size(s, R(0.4f, 1.0f)); s.tint = Leaf(0.6f); }));
            Add(AeonMeshes.Arch(), 0, true, Scatter(46, 0.10f, 2f, 11.6f, (x, z) => true, s => { Life(s, 10.9f, 11.5f, 12.5f, 13f); Size(s, R(0.7f, 2.0f)); }));

            // -- people
            Add(AeonMeshes.Hut(), 0, true, Scatter(120, 0.18f, 0.7f, 6.3f, (x, z) => Town(x, z) < 4.6f && Free(x, z, 0.36f), s => { Life(s, 5.85f, 6.05f, 6.55f, 6.75f); Size(s, R(0.38f, 0.52f)); s.late *= 0.6f; }));
            _taken.Clear();
            var houses = new List<Site>(Scatter(620, 0.18f, 0.7f, 7f, (x, z) => Town(x, z) < 5.5f && Town(x, z) > 0.9f && Free(x, z, 0.30f), s => { float d = Town(s.x, s.z); Life(s, 6.5f + d * 0.05f, 6.75f + d * 0.05f, 7.5f + d * 0.05f, 7.75f + d * 0.05f); Size(s, R(0.30f, 0.44f)); s.tint = Color.Lerp(Color.white, new Color(1.1f, 0.85f, 0.7f), R(0, 1)); s.yaw = Mathf.Atan2(s.x - town.x, s.z - town.y) + (R(0, 1) > 0.5f ? 1.57f : 0f); }));
            houses.AddRange(Scatter(110, 0.18f, 1f, 7f, (x, z) => Town(x, z) > 6f && Town(x, z) < 11f && Free(x, z, 0.9f), s => { Life(s, 6.5f, 6.8f, 9.4f, 9.9f); Size(s, R(0.3f, 0.42f)); }));
            Add(AeonMeshes.House(), 0, true, houses.ToArray());
            Add(AeonMeshes.Keep(), 0, true, new[] { new Site { x = town.x, z = town.y, yaw = 0.4f, sx = 1.5f, sy = 1.3f, seed = 0.4f, born = 6.7f, grown = 7f, dying = 7.75f, dead = 8f } });
            Add(AeonMeshes.Mill(), 4, true, Scatter(13, 0.2f, 1.2f, 7f, (x, z) => Town(x, z) > 5.8f && Town(x, z) < 10f && Free(x, z, 1.8f), s => { Life(s, 6.6f, 6.9f, 7.9f, 8.2f); Size(s, R(0.75f, 0.95f)); }));

            var towers = new List<Site>[] { new(), new(), new() }; var spires = new List<Site>();
            for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) for (int q = 0; q < 4; q++)
                    {
                        float bx = town.x + (i + 0.5f) * AeonWorld.Block, bz = town.y + (j + 0.5f) * AeonWorld.Block, x = bx + ((q & 1) - 0.5f) * 0.55f, z = bz + ((q >> 1) - 0.5f) * 0.55f, d = Town(x, z);
                        if (_w.TownAt(x, z) < 0.85f || R(0, 1) < 0.07f) continue;
                        bool park = Mathf.PerlinNoise(i * 0.7f + 3f, j * 0.7f + 8f) > 0.74f; if (park) continue;
                        bool replaced = q == 0 && d < 4.4f && R(0, 1) < 0.7f;
                        float h = 0.35f + 3.9f * Mathf.Exp(-d * d / 6f) * R(0.4f, 1.1f) + R(0f, 0.6f);
                        var s = new Site { x = x, z = z, yaw = 0f, sx = R(0.40f, 0.50f), sy = h, seed = R(0, 1), late = R(-0.18f, 0.18f), born = 7.6f + d * 0.06f, grown = 8.05f + d * 0.06f, dying = 11f, dead = 11.6f, ruins = true, tint = Color.Lerp(Color.white, new Color(R(0.7f, 1.3f), R(0.8f, 1.1f), R(0.8f, 1.25f)), 0.7f) };
                        if (replaced) { s.dying = 8.6f; s.dead = 8.9f; s.ruins = false; spires.Add(new Site { x = bx, z = bz, yaw = R(0, 6), sx = R(1.0f, 1.4f), sy = 1.6f + 4.6f * Mathf.Exp(-d * d / 7f) * R(0.6f, 1.1f), seed = R(0, 1), late = R(-0.12f, 0.12f), born = 8.75f, grown = 9.2f, dying = 11f, dead = 11.6f, ruins = true }); }
                        towers[_r.Next(3)].Add(s);
                    }
            for (int i = 0; i < 3; i++) Add(AeonMeshes.Tower(i), 0, true, towers[i].ToArray());
            Add(AeonMeshes.Spire(), 0, true, spires.ToArray());

            // -- things that move: placed anew every frame
            Kind Mover(Mesh m, float move, int n, bool shadows = true) { var k = new Kind { mesh = m, move = move, data = new Inst[n], shadows = shadows }; Ready(k, n); return k; }
            _saur = Mover(AeonMeshes.Sauropod(), 2, 34); _mam = Mover(AeonMeshes.Mammoth(), 2, 40); _deer = Mover(AeonMeshes.Deer(), 2, 70); _bird = Mover(AeonMeshes.Bird(), 3, 260);
            _whale = Mover(AeonMeshes.Whale(), 0, 7); _boat = Mover(AeonMeshes.Boat(), 0, 46); _car = Mover(AeonMeshes.Car(), 0, 700, false); _ship = Mover(AeonMeshes.Ship(), 0, 170); _cloud = Mover(AeonMeshes.Cloud(), 0, 80); _rocket = Mover(AeonMeshes.Rocket(), 0, 1); _halo = Mover(AeonMeshes.Halo(), 0, 8);
            _sparkBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, _sparks.Length, 48); _sparkBlock.SetBuffer("_Inst", _sparkBuffer);
        }

        readonly List<Vector2> _taken = new();
        bool Free(float x, float z, float gap) { var p = new Vector2(x, z); foreach (Vector2 q in _taken) if ((q - p).sqrMagnitude < gap * gap) return false; _taken.Add(p); return true; }

        void Ready(Kind k, int n) { k.buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.Max(n, 1), 48); k.block = new MaterialPropertyBlock(); k.block.SetBuffer("_Inst", k.buffer); k.block.SetFloat("_Move", k.move); }
        void Add(Mesh m, float move, bool shadows, Site[] sites) { var k = new Kind { mesh = m, move = move, shadows = shadows, sites = sites, data = new Inst[sites.Length] }; Ready(k, sites.Length); _still.Add(k); }

        public void Dispose()
        {
            foreach (Kind k in All()) { k.buffer.Dispose(); UnityEngine.Object.Destroy(k.mesh); }
            _sparkBuffer.Dispose(); UnityEngine.Object.Destroy(_quad);
        }
        IEnumerable<Kind> All() { foreach (Kind k in _still) yield return k; foreach (Kind k in new[] { _saur, _mam, _deer, _bird, _whale, _boat, _car, _ship, _cloud, _rocket, _halo }) yield return k; }

        // ---- every frame ----

        static Inst Make(float x, float y, float z, float yaw, float sx, float sy, float seed, float age, Color c, float ruin = 0f) => new() { place = new(x, y, z, yaw), size = new(sx, sy, seed, age), tint = new(c.r, c.g, c.b, ruin) };

        void Grow(Kind k)
        {
            int n = 0;
            foreach (Site s in k.sites)
            {
                float age = _w.TimeAt(s.x, s.z), t = age + s.late; if (t <= s.born || t >= s.dead) continue;
                float up = Smooth(s.born, s.grown, t), down = 1f - Smooth(s.dying, s.dead, t), g = up * down; if (g < 0.02f) continue;
                float y = _w.Height(s.x, s.z, age); if (!s.wet && y < AeonWorld.Water(age) - 0.04f && !s.ruins) continue;
                float ruin = s.ruins ? Smooth(9.85f, 11.3f, t) : 0f, pop = g + 0.10f * Mathf.Sin(g * Mathf.PI);
                k.data[n++] = Make(s.x, y - 0.03f, s.z, s.yaw, s.sx * (k.move == 1f ? pop : 0.35f + 0.65f * Mathf.Min(1f, g * 3f)), s.sy * pop, s.seed, t, s.tint, ruin);
            }
            k.count = n;
        }

        /// <summary>Walkers, swimmers and flyers. Their homes are fixed; whether they exist depends on the age beneath them.</summary>
        void Roam(float c)
        {
            float H(int i, float k) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + k * 78.233f) * 43758.547f, 1f);
            void Herd(Kind k, float born, float dead, float scale, float speed, float lo, float hi)
            {
                k.count = 0;
                for (int i = 0; i < k.data.Length; i++)
                {
                    int herd = i / 5; float ha = H(herd, 1) * 6.28f, hr = 3f + 11f * Mathf.Sqrt(H(herd, 2)), rad = 1.2f + 1.6f * H(herd, 3), a = (c * speed / rad + H(herd, 4) * 6.28f + H(i, 7) * 0.9f) * (herd % 2 == 0 ? 1 : -1), rr = rad + (H(i, 5) - 0.5f) * 1.3f;
                    float x = Mathf.Cos(ha) * hr + Mathf.Cos(a) * rr, z = Mathf.Sin(ha) * hr + Mathf.Sin(a) * rr, t = _w.TimeAt(x, z); float g = Smooth(born, born + 0.3f, t) * (1f - Smooth(dead - 0.15f, dead, t)); if (g < 0.05f) continue;
                    float y = _w.Height(x, z, t), w = AeonWorld.Water(t); g *= Smooth(w + lo - 0.1f, w + lo, y) * (1f - Smooth(hi, hi + 0.5f, y)); if (g < 0.05f) continue;
                    float yaw = Mathf.Atan2(-Mathf.Sin(a) * (herd % 2 == 0 ? 1 : -1), Mathf.Cos(a) * (herd % 2 == 0 ? 1 : -1));
                    float s = scale * g * (0.6f + 0.5f * H(i, 6)); k.data[k.count++] = Make(x, y - 0.01f, z, yaw, s, s, H(i, 8), t, Color.white * (0.8f + 0.4f * H(i, 9)));
                }
            }
            Herd(_saur, 3.7f, 4.8f, 1.75f, 0.16f, 0.05f, 1.8f); Herd(_mam, 4.85f, 5.95f, 0.85f, 0.14f, 0.1f, 1.8f); Herd(_deer, 5.9f, 7.6f, 0.40f, 0.22f, 0.1f, 1.8f);

            _bird.count = 0;
            for (int i = 0; i < 260; i++)
            {
                int f = i / 20; float a = c * (0.10f + 0.05f * H(f, 1)) + H(f, 2) * 6.28f - (i % 20) * 0.022f, r = 4f + 13f * H(f, 3) + 0.35f * ((i % 20) % 2 == 0 ? 1 : -1) * ((i % 20) * 0.12f), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, t = _w.TimeAt(x, z);
                bool old = t < 4.75f; float g = old ? Smooth(3.4f, 3.7f, t) * (f % 3 == 0 && i % 20 < 5 ? 1f : 0f) : Smooth(4.95f, 5.3f, t) * (1f - Smooth(10.9f, 11.2f, t)); if (g < 0.05f) continue;
                float s = g * (old ? 0.75f : 0.16f); _bird.data[_bird.count++] = Make(x, 2.6f + 2.2f * H(f, 4) + 0.25f * Mathf.Sin(c * 0.6f + i) + Mathf.Max(0f, _w.Height(x, z, t)) * 0.6f, z, -a, s, s, H(i, 5), t, old ? new Color(0.5f, 0.32f, 0.22f) : Color.white * 0.9f);
            }
            _whale.count = 0;
            for (int i = 0; i < 7; i++)
            {
                float a = H(i, 1) * 6.28f + c * 0.03f, r = 16.2f + 2.4f * H(i, 2), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, t = _w.TimeAt(x, z), leap = Mathf.Sin(c * 0.55f + i * 2.1f); if (t < 3.3f || t > 10.7f || t > 4.8f && t < 5.6f || leap < -0.2f || _w.Height(x, z, t) > -0.7f) continue;
                _whale.data[_whale.count++] = Make(x, AeonWorld.Water(t) - 0.42f + 0.75f * leap, z, -a, 0.9f, 0.9f, H(i, 3), t, Color.white);
            }
            _boat.count = 0;
            for (int i = 0; i < 46; i++)
            {
                float a = H(i, 1) * 6.28f + c * 0.018f * (i % 2 == 0 ? 1 : -1), r = 14.5f + 4.8f * H(i, 2), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, t = _w.TimeAt(x, z), g = Smooth(6.6f, 6.9f, t) * (1f - Smooth(8.5f, 8.8f, t)) * Smooth(-0.35f, -0.6f, _w.Height(x, z, t)); if (g < 0.05f) continue;
                _boat.data[_boat.count++] = Make(x, AeonWorld.Water(t) + 0.015f * Mathf.Sin(c * 1.4f + i), z, -a + (i % 2 == 0 ? 0f : 3.14159f), 0.55f * g, 0.55f * g, H(i, 3), t, Color.white);
            }
            _car.count = 0; Vector2 town = AeonWorld.Town;
            for (int i = 0; i < 700; i++)
            {
                int line = Mathf.FloorToInt(H(i, 1) * 7f) - 3; float dir = i % 2 == 0 ? 1f : -1f, along = Mathf.Repeat(H(i, 2) * 11f + c * (0.45f + 0.3f * H(i, 4)) * dir, 11f) - 5.5f; bool ew = i % 4 < 2;
                float x = town.x + (ew ? along : (line + 0.045f * dir) * AeonWorld.Block), z = town.y + (ew ? (line - 0.045f * dir) * AeonWorld.Block : along), t = _w.TimeAt(x, z); if (t < 7.95f || t > 9.75f || _w.TownAt(x, z) < 0.6f) continue;
                float lift = Smooth(8.7f, 9.2f, t) * (0.25f + 1.3f * H(i, 5)); Color col = dir > 0 ? new Color(1.5f, 1.25f, 0.8f) : new Color(1.6f, 0.16f, 0.08f); col = Color.Lerp(col, new Color(0.3f, 1.2f, 1.8f), Smooth(8.7f, 9.2f, t) * 0.8f);
                _car.data[_car.count++] = Make(x, _w.Height(x, z, t) + 0.01f + lift, z, ew ? 1.5708f : 0f, 0.075f, 0.075f, H(i, 3), t, col);
            }
            _ship.count = 0;
            for (int i = 0; i < 170; i++)
            {
                int lane = i % 6; float a = c * (0.05f + 0.02f * lane) * (lane % 2 == 0 ? 1 : -1) + i * 6.28f / 170f * 6f, r = 2.4f + 2.3f * lane, x = town.x * (1f - lane * 0.16f) + Mathf.Cos(a) * r, z = town.y * (1f - lane * 0.16f) + Mathf.Sin(a) * r; if (x * x + z * z > 380f) continue;
                float t = _w.TimeAt(x, z), g = Smooth(8.7f, 9.0f, t) * (1f - Smooth(9.8f, 10f, t)); if (g < 0.05f) continue;
                float s = g * (0.22f + 0.2f * H(i, 2)); _ship.data[_ship.count++] = Make(x, 2.2f + lane * 0.45f + 0.8f * H(i, 1), z, -a + (lane % 2 == 0 ? 0f : 3.14159f), s, s, H(i, 3), t, Color.white);
            }
            _cloud.count = 0;
            for (int i = 0; i < 80; i++)
            {
                float a = H(i, 1) * 6.28f + c * 0.012f, r = 18f * Mathf.Sqrt(H(i, 2)), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, t = _w.TimeAt(x, z), storm = AeonWorld.Smooth(1.0f, 1.4f, t) * (1f - Smooth(2.1f, 2.5f, t)), fair = Smooth(2.2f, 2.8f, t) * (1f - Smooth(10.6f, 11.1f, t)) * (i % 4 == 0 ? 1f : 0f), g = Mathf.Max(storm, fair) * Smooth(6f, 13f, (new Vector3(x, 6f, z) - eye).magnitude); if (g < 0.05f) continue;
                float s = g * (0.55f + 0.7f * H(i, 3)) * (1f + storm * 0.7f); _cloud.data[_cloud.count++] = Make(x, 5.4f + 1.3f * H(i, 4), z, H(i, 5) * 6f, s, s, H(i, 6), t, Color.Lerp(new Color(0.92f, 0.92f, 0.95f), new Color(0.16f, 0.16f, 0.19f), storm));
                if (storm > 0.3f) for (int d = 0; d < 16; d++)
                    { float px = x + (H(d + i * 31, 1) - 0.5f) * 2.2f * s, pz = z + (H(d + i * 31, 2) - 0.5f) * 1.6f * s, py = 5f - Mathf.Repeat(H(d + i * 31, 3) * 5f + c * 7f, 5f); Line(new(px, py, pz), new(px + 0.04f, py + 0.45f, pz), 0.008f, new Color(0.10f, 0.14f, 0.20f) * storm); }
            }
            _halo.count = 0;
            for (int i = 0; i < 8; i++)
            {
                float a = i * 2.4f, r = i == 0 ? 0f : 1.6f + 0.35f * i, x = town.x + Mathf.Cos(a) * r, z = town.y + Mathf.Sin(a) * r, t = _w.TimeAt(x, z), g = Smooth(8.95f, 9.4f, t) * (1f - Smooth(9.85f, 10.2f, t)); if (g < 0.05f) continue;
                float s = (i == 0 ? 1.9f : 0.5f + 0.25f * H(i, 1)) * g; _halo.data[_halo.count++] = Make(x, (i == 0 ? 3.4f : 1.9f + 1.4f * H(i, 2)) + 0.1f * Mathf.Sin(c * 0.5f + i), z, c * 0.15f, s, s, 0f, t, Color.white);
            }
        }

        public void Rocket(Vector3 p, float size, float age) { _rocket.count = size > 0f ? 1 : 0; if (size > 0f) _rocket.data[0] = Make(p.x, p.y, p.z, 0f, size, size, 0.3f, age, Color.white); }

        public void Dot(Vector3 p, float r, Color c) { if (_sparkCount < _sparks.Length) _sparks[_sparkCount++] = new Spark { a = new(p.x, p.y, p.z, r), b = new(p.x, p.y, p.z, 0f), c = c }; }
        public void Line(Vector3 a, Vector3 b, float w, Color c) { if (_sparkCount < _sparks.Length) _sparks[_sparkCount++] = new Spark { a = new(a.x, a.y, a.z, w), b = new(b.x, b.y, b.z, 1f), c = c }; }

        public void Draw(float clock)
        {
            if (_seen != _w.version) { _seen = _w.version; Parallel.ForEach(_still, Grow); foreach (Kind k in _still) if (k.count > 0) k.buffer.SetData(k.data, 0, 0, k.count); }
            Roam(clock);
            foreach (Kind k in new[] { _saur, _mam, _deer, _bird, _whale, _boat, _car, _ship, _cloud, _rocket, _halo }) if (k.count > 0) k.buffer.SetData(k.data, 0, 0, k.count);

            var bounds = new Bounds(Vector3.zero, Vector3.one * 70f); Drawn = 0;
            foreach (Kind k in All())
            {
                if (k.count == 0) continue; Drawn += k.count;
                var rp = new RenderParams(_mat) { matProps = k.block, worldBounds = bounds, shadowCastingMode = k.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMeshPrimitives(rp, k.mesh, 0, k.count);
            }
            if (_sparkCount > 0)
            {
                _sparkBuffer.SetData(_sparks, 0, 0, _sparkCount);
                Graphics.RenderMeshPrimitives(new RenderParams(_glow) { matProps = _sparkBlock, worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off }, _quad, 0, _sparkCount);
            }
            _sparkCount = 0;
        }
    }
}
