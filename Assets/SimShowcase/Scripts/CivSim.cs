using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace SimShowcase
{
    /// <summary>
    /// Nine thousand years in under two minutes. One campfire becomes towns, towns send out settlers,
    /// roads join them up, and each age rebuilds what the last one left. This class is the slow part:
    /// where people settle, which way the roads go, ships, rockets and the camera. Civ.compute raises
    /// every single house, Civ.shader draws it.
    /// </summary>
    public class CivSim : Sim
    {
        // Towns, Lots, Trees and Map must match CivCommon.hlsl
        const int W = 1920, H = 1080, Map = CivLand.Size, Towns = 48, Lots = 96, Trees = 480, ShadowSize = 4096;
        const int MostParts = 524288, MostSprites = 65536, MostTrees = Trees * Trees, MostOwn = 6144, MostSlots = 12288, MostPoints = 16384;
        const float Day = 27f, CaravanSpeed = 17f;

        static readonly string[] Ages = { "Embers", "The first cities", "Stone and sail", "Steam", "Electric", "Starward", "The quiet" };
        static readonly float[] AgeSeconds = { 13f, 15f, 17f, 16f, 17f, 21f, 17f };
        static readonly float[] Years = { -9000f, -3200f, 1080f, 1790f, 1935f, 2140f, 2450f, 3900f };
        static readonly float[] Reach = { 3.6f, 7f, 12f, 19f, 30f, 39f, 42f, 8f };            // radius of the largest town at the start of each age
        static readonly float[] Density = { 0.03f, 0.10f, 0.22f, 0.7f, 4f, 11f, 14f, 0.02f };  // thousands of people per cell
        static readonly float[] TownsBy = { 1f, 6f, 17f, 31f, 42f, 48f, 48f, 48f };
        // age, distance in cells, extra pitch, how far the view moves from the capital to the whole island
        static readonly Vector4[] Shots =
        {
            new Vector4(0f, 23f, -9f, 0f), new Vector4(0.75f, 44f, 0f, 0f), new Vector4(1.25f, 95f, 5f, 0.1f), new Vector4(1.7f, 52f, -4f, 0f),
            new Vector4(2.2f, 120f, 5f, 0.15f), new Vector4(2.6f, 58f, -7f, 0f), new Vector4(3.1f, 190f, 7f, 0.35f), new Vector4(3.55f, 74f, -6f, 0f),
            new Vector4(4.05f, 210f, 6f, 0.4f), new Vector4(4.5f, 88f, -9f, 0f), new Vector4(5.0f, 120f, -7f, 0f), new Vector4(5.4f, 260f, 2f, 0.5f),
            new Vector4(5.75f, 125f, -11f, 0f), new Vector4(6.1f, 330f, 6f, 0.7f), new Vector4(6.7f, 330f, 8f, 0.7f), new Vector4(7f, 90f, 0f, 0f),
        };

        [StructLayout(LayoutKind.Sequential)] struct Part { public Vector4 a, b, c; }          // place + yaw, size + roof, kind ridge seed burn
        [StructLayout(LayoutKind.Sequential)] struct Sprite { public Vector4 a, b; }           // place + size, light + cover
        [StructLayout(LayoutKind.Sequential)] struct TownData { public Vector4 a, b; }

        class Town
        {
            public Vector2 at;
            public float radius, angle, food, trade, lag, arrive, seed;
            public int cell, harbour;
        }

        class Route { public List<Vector2> way; public float seed; public bool sea; public float open; }

        static int _games;
        static CivLand _land;            // the island is kept, so coming back costs nothing
        readonly System.Random _dice;
        readonly List<Town> _towns = new List<Town>();
        readonly List<Route> _routes = new List<Route>(), _sails = new List<Route>();
        readonly List<Vector4> _points = new List<Vector4>(), _slots = new List<Vector4>();
        readonly List<Part> _parts = new List<Part>(), _bridges = new List<Part>();
        readonly List<Sprite> _sprites = new List<Sprite>();
        readonly List<Vector4> _rockets = new List<Vector4>(), _shells = new List<Vector4>();
        readonly TownData[] _townData = new TownData[Towns];
        readonly Vector4[] _roadMap = new Vector4[Map * Map];

        readonly GraphicsBuffer _townBuf, _lotBuf, _partBuf, _spriteBuf, _treeBuf, _ownParts, _ownSprites, _pointBuf, _slotBuf, _args, _groundTris, _fieldBuf;
        readonly RenderTexture _ground, _normal, _noise, _realm, _owner, _shadow, _scene, _mid, _image;
        readonly Texture2D _roads;
        readonly Material _mat;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Civ" };
        readonly int _lots, _realms, _woods, _traffic, _merge;

        float _age, _wait, _sailWait, _rocketWait, _held, _strikeAt = -1f, _shake;
        Vector2 _strike, _focus, _aim;
        float _focusY, _lift, _wide = 1f;
        bool _roadsDirty = true, _bless, _fresh;
        int _frame, _rebirths;

        public CivSim(ComputeShader cs, Material mat) : base(cs)
        {
            _mat = mat;
            title = "Civilization";
            notes = "One campfire, nine thousand years. Settlers pick good land by rivers and coasts, the way they walk becomes a road, and every town rebuilds itself as its age moves on. Click: a meteor. Hold: bless a place, and people will come. Space: next age.";
            _land ??= new CivLand(7);
            _dice = new System.Random(11 + _games++);

            _lots = cs.FindKernel("Lots"); _realms = cs.FindKernel("Realms"); _woods = cs.FindKernel("Woods"); _traffic = cs.FindKernel("Traffic"); _merge = cs.FindKernel("Merge");
            const GraphicsBuffer.Target data = GraphicsBuffer.Target.Structured, list = GraphicsBuffer.Target.Append;
            _townBuf = new GraphicsBuffer(data, Towns, 32);
            _lotBuf = new GraphicsBuffer(data, Towns * Lots * Lots, 16);
            _partBuf = new GraphicsBuffer(list, MostParts, 48);
            _spriteBuf = new GraphicsBuffer(list, MostSprites, 32);
            _treeBuf = new GraphicsBuffer(list, MostTrees, 32);
            _ownParts = new GraphicsBuffer(data, MostOwn, 48);
            _ownSprites = new GraphicsBuffer(data, MostOwn, 32);
            _pointBuf = new GraphicsBuffer(data, MostPoints, 16);
            _slotBuf = new GraphicsBuffer(data, MostSlots, 16);
            _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 12, 4);
            _args.SetData(new uint[] { 42, 0, 0, 0, 75, 0, 0, 0, 6, 0, 0, 0 });

            var tris = new int[(Map - 1) * (Map - 1) * 6];
            for (int y = 0, k = 0; y < Map - 1; y++)
                for (int x = 0; x < Map - 1; x++)
                {
                    int i = y * Map + x;
                    tris[k++] = i; tris[k++] = i + Map; tris[k++] = i + 1; tris[k++] = i + 1; tris[k++] = i + Map; tris[k++] = i + Map + 1;
                }
            _groundTris = new GraphicsBuffer(GraphicsBuffer.Target.Index, tris.Length, 4);
            _groundTris.SetData(tris);

            const GraphicsFormat half = GraphicsFormat.R16G16B16A16_SFloat;
            _ground = Tex(Map * 2, Map * 2, half); _normal = Tex(Map * 2, Map * 2, half);
            _noise = Tex(512, 512, half); _noise.wrapMode = TextureWrapMode.Repeat;
            _realm = Tex(Map, Map, half); _owner = Tex(Map, Map, GraphicsFormat.R32_SFloat); _owner.filterMode = FilterMode.Point;
            _mid = Tex(W, H, GraphicsFormat.R32G32B32A32_SFloat); _image = Tex(W, H, half);
            _scene = new RenderTexture(W, H, 32, GraphicsFormat.R32G32B32A32_SFloat) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            _scene.Create();
            _shadow = new RenderTexture(ShadowSize, ShadowSize, 32, RenderTextureFormat.Shadowmap) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            _shadow.Create();
            _roads = new Texture2D(Map, Map, TextureFormat.RGBAHalf, false, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            _halves = new ushort[Map * Map * 4];

            _fieldBuf = new GraphicsBuffer(data, Map * Map, 16);
            _fieldBuf.SetData(_land.field);
            int ground = cs.FindKernel("Ground"), noise = cs.FindKernel("Noise");
            cs.SetTexture(noise, "_NoiseOut", _noise);
            Run(noise, 512, 512);
            cs.SetBuffer(ground, "_Field", _fieldBuf); cs.SetTexture(ground, "_Noise", _noise);
            cs.SetTexture(ground, "_GroundOut", _ground); cs.SetTexture(ground, "_NormalOut", _normal);
            Run(ground, Map * 2, Map * 2);
            Begin();
        }

        public override RenderTexture Output => _image;
        public override int DisplayMode => 4;
        public override Vector2 View => new Vector2(26f, 8.2f);
        public override float Stay => 112f;

        // ---------------------------------------------------------------- history

        void Begin()
        {
            _age = 0f;
            _fresh = true;
            _towns.Clear(); _routes.Clear(); _sails.Clear(); _points.Clear(); _slots.Clear(); _bridges.Clear(); _rockets.Clear();
            System.Array.Clear(_land.road, 0, _land.road.Length);
            for (int i = 0; i < _roadMap.Length; i++) _roadMap[i] = new Vector4(12f, 0f, 1f, 0f);
            _roadsDirty = true;
            _lotBuf.SetData(new Vector4[Towns * Lots * Lots]);          // height 0: nothing stands
            int best = 0;
            float top = -1f;
            for (int c = 0; c < _land.worth.Length; c++)
            {
                float mid = 1f - (CivLand.Centre(c) - Vector2.one * Map * 0.5f).magnitude / (Map * 0.5f);
                float w = _land.worth[c] <= 0f ? 0f : _land.worth[c] + 0.9f * mid + 0.45f * (float)_dice.NextDouble() * Mathf.Min(_rebirths, 1);
                if (w > top) { top = w; best = c; }
            }
            Found(best, time - 1f);
            _towns[0].radius = 2.2f;
            _focus = _towns[0].at;
            _focusY = _land.Height(_focus.x, _focus.y);
            _wait = 5f;
        }

        Town Found(int cell, float arrive)
        {
            var t = new Town
            {
                at = CivLand.Centre(cell), cell = cell, arrive = arrive, radius = 0f, harbour = _land.Harbour(cell),
                angle = (float)_dice.NextDouble() * 1.5f, seed = (float)_dice.NextDouble(), food = Mathf.Clamp01(_land.worth[cell]),
            };
            if (_towns.Count > 0) t.lag = Mathf.Min(0.45f, (t.at - _towns[0].at).magnitude / 420f);
            _towns.Add(t);
            _land.road[cell] = true;
            return t;
        }

        static float Along(float[] by, float age) { int k = Mathf.Clamp((int)age, 0, by.Length - 2); return Mathf.Lerp(by[k], by[k + 1], age - k); }

        // The next place to settle: good land, not too near anybody, not too far from somebody.
        int NextSite()
        {
            int best = -1;
            float top = 0.05f, apart = 26f + 12f * Mathf.Clamp01(1f - _towns.Count / 30f);
            for (int c = 0; c < _land.worth.Length; c++)
            {
                if (_land.worth[c] <= 0.25f) continue;
                var p = CivLand.Centre(c);
                float near = 1e9f;
                foreach (var t in _towns) near = Mathf.Min(near, (t.at - p).sqrMagnitude);
                near = Mathf.Sqrt(near);
                if (near < apart) continue;
                float w = _land.worth[c] - near * 0.0045f + 0.22f * (float)_dice.NextDouble();
                if (w > top) { top = w; best = c; }
            }
            return best;
        }

        bool Settle(int cell)
        {
            if (cell < 0 || _towns.Count >= Towns) return false;
            var way = _land.Way(cell, -1, false);
            if (way == null) return false;
            float walk = Road(way, time);
            var town = Found(cell, time + walk);
            // a second road to another neighbour, so the network has loops
            Town other = null;
            foreach (var t in _towns)
                if (t != town && (t.at - town.at).magnitude < 85f && CivLand.Centre(way[0]) != t.at && (other == null || (t.at - town.at).sqrMagnitude < (other.at - town.at).sqrMagnitude)) other = t;
            if (other != null && _towns.Count > 5) Link(town, other, time + walk + 2f);
            return true;
        }

        void Link(Town a, Town b, float when)
        {
            var way = _land.Way(a.cell, b.cell, false);
            if (way == null) return;
            var run = new List<int>();
            for (int k = 0; k < way.Count; k++)
            {
                run.Add(way[k]);
                if (k > 0 && !_land.road[way[k]]) continue;
                if (run.Count > 2) Road(run, when);
                run = new List<int> { way[k] };
            }
        }

        // Lays a road along coarse cells, opened point by point as people walk it. Returns the seconds that takes.
        float Road(List<int> way, float start)
        {
            var p = new List<Vector2>();
            foreach (int c in way) { p.Add(CivLand.Centre(c)); _land.road[c] = true; }
            foreach (int end in new[] { 0, p.Count - 1 })
            {
                float near = 49f;
                Vector2 to = p[end];
                foreach (var q in _points) { float d = (new Vector2(q.x, q.z) - p[end]).sqrMagnitude; if (d < near) { near = d; to = new Vector2(q.x, q.z); } }
                p[end] = to;
            }
            if (p.Count < 2) return 0f;
            p = CivLand.Smooth(p);
            if (p.Count < 3 || _points.Count + p.Count > MostPoints) return 0f;
            int first = _points.Count;
            for (int k = 0; k < p.Count; k++)
            {
                float open = start + k / CaravanSpeed, bed = _land.River(p[k].x, p[k].y);
                float y = _land.Height(p[k].x, p[k].y);
                if (bed < 0.5f)
                {
                    y = Mathf.Max(y, _land.Height(p[Mathf.Max(k - 4, 0)].x, p[Mathf.Max(k - 4, 0)].y)) + 0.35f;
                    Vector2 d = p[Mathf.Min(k + 1, p.Count - 1)] - p[Mathf.Max(k - 1, 0)];
                    _bridges.Add(new Part { a = new Vector4(p[k].x, y - 0.42f, p[k].y, Mathf.Atan2(d.y, d.x)), b = new Vector4(1.15f, 0.40f, 0.70f, 0f), c = new Vector4(7f, 1f, open, 0f) });
                }
                _points.Add(new Vector4(p[k].x, y, p[k].y, open));
                for (int y0 = Mathf.Max(0, (int)p[k].y - 8); y0 <= Mathf.Min(Map - 1, (int)p[k].y + 8); y0++)
                    for (int x0 = Mathf.Max(0, (int)p[k].x - 8); x0 <= Mathf.Min(Map - 1, (int)p[k].x + 8); x0++)
                    {
                        float far = new Vector2(x0 + 0.5f - p[k].x, y0 + 0.5f - p[k].y).magnitude;
                        ref var m = ref _roadMap[y0 * Map + x0];
                        if (far < m.x) m = new Vector4(far, open, 1f, 0f);
                    }
            }
            _roadsDirty = true;
            _routes.Add(new Route { way = p, seed = (float)_dice.NextDouble(), open = start });
            for (float s = 0f; s < p.Count && _slots.Count < MostSlots; s += 0.45f) _slots.Add(new Vector4(first, p.Count - 1, s, (float)_dice.NextDouble()));
            _pointBuf.SetData(_points);
            _slotBuf.SetData(_slots);
            return p.Count / CaravanSpeed;
        }

        void History(float dt, bool next)
        {
            int was = Mathf.Min((int)_age, Ages.Length - 1);
            _age = next ? was + 1f : _age + dt / AgeSeconds[was];
            if (_age >= Ages.Length) { _rebirths++; Begin(); return; }

            _wait = next ? 0f : _wait - dt;
            float due = Along(TownsBy, _age);
            if (_wait <= 0f && _age < 6f && _towns.Count < due)
            {
                Settle(NextSite());
                _wait = due - _towns.Count > 3f ? 0.07f : _towns.Count < 4 ? 1.6f : 0.22f;       // hurry after ages were skipped
            }
            _sailWait -= dt;
            if (_sailWait <= 0f && _age > 1.7f && _age < 6f && _sails.Count < 16) { Sail(); _sailWait = 0.6f; }

            float reach = Along(Reach, _age);
            for (int k = 0; k < _towns.Count; k++)
            {
                var t = _towns[k];
                if (time < t.arrive) continue;
                float rank = k == 0 ? 1f : Mathf.Clamp(0.12f + 0.42f * t.food * t.food + 0.33f * t.seed * t.seed + (t.harbour >= 0 ? 0.10f : 0f) + t.trade, 0.15f, 0.8f) * 0.88f;
                float want = Mathf.Max(reach * rank, _age < 6f ? 2.4f : 0f);
                t.radius = Mathf.Min(Mathf.Lerp(t.radius, want, 1f - Mathf.Exp(-dt * (next ? 1f : 0.55f))), Lots * 0.48f);
            }
        }

        void Sail()
        {
            var ports = _towns.FindAll(t => t.harbour >= 0 && time > t.arrive);
            if (ports.Count < 2) return;
            Town a = ports[_dice.Next(ports.Count)], b = ports[_dice.Next(ports.Count)];
            if (a == b || (a.at - b.at).magnitude < 60f) return;
            var way = _land.Way(a.harbour, b.harbour, true);
            if (way == null) return;
            var p = new List<Vector2>();
            foreach (int c in way) p.Add(CivLand.Centre(c));
            a.trade = Mathf.Min(0.2f, a.trade + 0.06f); b.trade = Mathf.Min(0.2f, b.trade + 0.06f);
            _sails.Add(new Route { way = CivLand.Smooth(p), seed = (float)_dice.NextDouble(), sea = true, open = time });
        }

        // ---------------------------------------------------------------- things built one at a time

        void Box(Vector3 at, float yaw, Vector3 size, float roof, float ridge, int kind, float seed = 0.5f)
        {
            if (_parts.Count < MostOwn && size.y + roof > 0.02f)
                _parts.Add(new Part { a = new Vector4(at.x, at.y, at.z, yaw), b = new Vector4(size.x, size.y, size.z, roof), c = new Vector4(kind, ridge, seed, 0f) });
        }

        void Glow(Vector3 at, float size, Color light, float cover = 0f)
        {
            if (_sprites.Count < MostOwn) _sprites.Add(new Sprite { a = new Vector4(at.x, at.y, at.z, size), b = new Vector4(light.r, light.g, light.b, cover) });
        }

        static Vector3 Turn(float yaw, float x, float z) => new Vector3(Mathf.Cos(yaw) * x - Mathf.Sin(yaw) * z, 0f, Mathf.Sin(yaw) * x + Mathf.Cos(yaw) * z);

        // radius around a town's centre kept free for its landmark
        float Clear(Town t, float tech) => tech < 1f ? 1.5f : Mathf.Min(t.radius * 0.35f, tech < 3f ? 3.4f : 2.9f);

        void Landmark(Town t, float tech, bool capital)
        {
            int e = Mathf.Clamp((int)tech, 0, 6);
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((tech - e) * 3.2f)), s = Mathf.Clamp(t.radius / 14f, 0.45f, 1.15f), yaw = t.angle;
            var o = new Vector3(t.at.x, _land.Height(t.at.x, t.at.y) - 0.2f, t.at.y);
            if (e == 6) { e = 5; grow = 1f; }
            if (e == 0)
            {
                for (int k = 0; k < 9; k++) Box(o + Turn(yaw + k * 0.698f, 1.15f, 0f), yaw + k * 0.698f, new Vector3(0.13f, 0.55f, 0.24f), 0f, 1f, 7, k / 9f);
                Fire(o + Vector3.up * 0.3f, 0.8f, t.seed);
                return;
            }
            if (t.radius < 4f && !capital) { if (e < 3) Fire(o + Vector3.up * 0.25f, 0.45f, t.seed); return; }
            switch (e)
            {
                case 1:                                                  // stepped temple
                    for (int k = 0; k < 5; k++) Box(o + Vector3.up * (k * 0.78f * s * grow), yaw, new Vector3(4.6f - k * 0.85f, 0f, 4.6f - k * 0.85f) * s + Vector3.up * (0.8f * s * grow), 0f, 1f, k == 4 ? 12 : 1, 0.3f);
                    Fire(o + Vector3.up * (4.1f * s * grow), 0.7f * s, t.seed);
                    break;
                case 2:                                                  // cathedral, and a wall round the larger towns
                    float w = 1.25f * s, up = 2.1f * s * grow;
                    Box(o, yaw, new Vector3(4.6f * s, up, w), 1.0f * s * grow, 1f, 7, 0.6f);
                    Box(o + Turn(yaw, 0.5f * s, 0f), yaw + Mathf.PI * 0.5f, new Vector3(3.1f * s, up, w * 0.9f), 0.9f * s * grow, 1f, 7, 0.6f);
                    foreach (float z in new[] { -0.55f, 0.55f }) Box(o + Turn(yaw, -2.35f * s, z * s), yaw, new Vector3(0.62f * s, up * 1.75f, 0.62f * s), 1.9f * s * grow, 0f, 7, 0.6f);
                    Box(o + Turn(yaw, 0.5f * s, 0f), yaw, new Vector3(0.7f * s, up * 1.7f, 0.7f * s), 2.3f * s * grow, 0f, 7, 0.6f);
                    if (t.radius > 8.5f) Wall(t, grow * Mathf.Clamp01((3f - tech) * 6f));
                    break;
                case 3:                                                  // station hall and clock tower
                    Box(o, yaw, new Vector3(4.4f, 1.5f * grow, 2.5f) * s, 0.9f * s * grow, 0.9f, 3, 0.2f);
                    Box(o + Turn(yaw, 1.7f * s, 1.7f * s), yaw, new Vector3(0.8f * s, 4.6f * s * grow, 0.8f * s), 1.5f * s * grow, 0f, 3, 0.4f);
                    Glow(o + Turn(yaw, 1.7f * s, 1.7f * s) + Vector3.up * (4.1f * s * grow), 0.7f * s, new Color(1f, 0.8f, 0.4f) * 0.9f * _night);
                    for (int k = 0; k < 7; k++) Smoke(o + Turn(yaw, -1.5f * s, 0f) + Vector3.up * 2f * s, k / 7f, 1.1f, 0.35f, t.seed);
                    break;
                case 4:                                                  // the tallest tower in town
                    float tall = (capital ? 22f : 12f) * s * grow, y = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float part = tall * (0.40f - 0.08f * k), wide = (3.1f - 0.62f * k) * s;
                        Box(o + Vector3.up * y, yaw, new Vector3(wide, part, wide), 0f, 1f, 4, 0.31f + 0.1f * t.seed);
                        y += part;
                    }
                    Box(o + Vector3.up * y, yaw, new Vector3(0.16f, tall * 0.2f, 0.16f), 0.6f, 0f, 10);
                    Glow(o + Vector3.up * (y + tall * 0.2f + 0.5f), 1.1f, new Color(5f, 0.3f, 0.2f) * (0.5f + 0.5f * Mathf.Sin(time * 5f + t.seed * 9f)) * grow);
                    break;
                default:
                    if (capital) { Elevator(o, grow); break; }
                    float high = (15f + 9f * t.seed) * s * grow, at = 0f;
                    for (int k = 0; k < 6; k++)                          // a spire that turns as it climbs
                    {
                        float wide = (3.3f - 0.5f * k) * s;
                        Box(o + Vector3.up * at, yaw + k * 0.32f, new Vector3(wide, high * 0.17f, wide), k == 5 ? high * 0.3f : 0f, 0f, 6, t.seed);
                        at += high * 0.17f;
                    }
                    break;
            }
        }

        // a cable to orbit, with cars going up and down it
        void Elevator(Vector3 o, float grow)
        {
            for (int k = 0; k < 6; k++) Box(o + Turn(k * 1.0472f, 2.1f, 0f), k * 1.0472f, new Vector3(1.1f, 9f * grow, 0.5f), 6f * grow, 0f, 6, 0.2f);
            Box(o, 0.3f, new Vector3(2.4f, 13f * grow, 2.4f), 9f * grow, 0f, 6, 0.6f);
            Box(o, 0f, new Vector3(0.22f, 420f * grow, 0.22f), 0f, 1f, 11, 0.55f);
            float lit = 1f - Mathf.Clamp01((_age - 6.4f) * 3f);
            for (int k = 0; k < 9; k++)
            {
                float u = Mathf.Repeat(time * 0.045f + k / 9f, 1f), y = (k % 2 == 0 ? u : 1f - u) * 300f;
                if (y > 420f * grow) continue;
                Box(o + new Vector3(k % 2 == 0 ? 0.4f : -0.4f, y, 0f), 0f, new Vector3(0.55f, 1.5f, 0.55f), 0f, 1f, 11, 0.1f);
                Glow(o + Vector3.up * (y + 0.7f), 3.4f, new Color(0.6f, 1.6f, 2.2f) * 0.5f * lit);
            }
        }

        void Wall(Town t, float grow)
        {
            int n = Mathf.RoundToInt(t.radius * 1.4f);
            float r = t.radius * 0.80f;
            for (int k = 0; k < n; k++)
            {
                float a = k * 2f * Mathf.PI / n, b = a + Mathf.PI / n;
                Vector2 p = t.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, q = t.at + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * r * Mathf.Cos(Mathf.PI / n);
                float y = _land.Height(p.x, p.y), z = _land.Height(q.x, q.y);
                if (y > 0.4f && _land.River(p.x, p.y) > 0.4f) Box(new Vector3(p.x, y - 0.4f, p.y), a, new Vector3(0.75f, 2.1f * grow, 0.75f), 0.7f * grow, 0f, 7, 0.4f);
                if (z > 0.4f && _land.River(q.x, q.y) > 0.4f) Box(new Vector3(q.x, z - 0.5f, q.y), b, new Vector3(0.34f, 1.55f * grow, 2f * r * Mathf.Sin(Mathf.PI / n)), 0f, 1f, 7, 0.4f);
            }
        }

        void Fire(Vector3 at, float size, float seed)
        {
            float f = 0.8f + 0.2f * Mathf.Sin(time * 11f + seed * 40f) * Mathf.Sin(time * 7.3f);
            for (int k = 0; k < 6; k++)
            {
                float u = Mathf.Repeat(time * 1.6f + k / 6f, 1f);
                Glow(at + new Vector3(Mathf.Sin(k * 2.4f + time * 3f) * 0.12f, u * 0.95f, Mathf.Cos(k * 3.1f + time * 2.6f) * 0.12f) * size, size * (0.75f - 0.55f * u), new Color(3.4f, 1.15f, 0.22f) * (1f - u) * f);
            }
            Glow(at + Vector3.up * size * 0.3f, size * 5f, new Color(1f, 0.42f, 0.10f) * 0.20f * f * (0.25f + 0.75f * _night));
            for (int k = 0; k < 6; k++) Smoke(at + Vector3.up * size * 0.8f, k / 6f, size * 0.9f, 0.22f, seed);
        }

        void Smoke(Vector3 at, float phase, float size, float dark, float seed)
        {
            float u = Mathf.Repeat(time * 0.24f + phase + seed, 1f), a = 0.34f * Mathf.Min(1f, u * 8f) * (1f - u);
            var c = _around * dark;
            Glow(at + new Vector3(u * u * 2.6f + 0.2f * Mathf.Sin(u * 9f + seed * 20f), u * 3.4f, u * 1.2f) * size, size * (0.35f + 1.5f * u), c * a, a);
        }

        void Ships()
        {
            foreach (var r in _sails)
            {
                float len = r.way.Count - 1, fade = Mathf.Clamp01((6.25f - _age) * 4f);
                for (int k = 0; k < 3 && fade > 0f; k++)
                {
                    float tech = _age, speed = tech < 3f ? 4.5f : tech < 5f ? 6f : 10f;
                    float s = Mathf.Repeat((time - r.open) * speed + k * 0.66f * len, 2f * len);
                    bool home = s > len;
                    if (home) s = 2f * len - s;
                    int i = Mathf.Min((int)s, r.way.Count - 2);
                    Vector2 p = Vector2.Lerp(r.way[i], r.way[i + 1], s - i), d = (r.way[Mathf.Min(i + 2, r.way.Count - 1)] - r.way[Mathf.Max(i - 1, 0)]) * (home ? -1f : 1f);
                    float yaw = Mathf.Atan2(d.y, d.x), bob = 0.05f * Mathf.Sin(time * 2f + k + r.seed * 9f);
                    p += new Vector2(-d.y, d.x).normalized * 0.9f;
                    var o = new Vector3(p.x, bob - 0.15f, p.y);
                    for (int w = 0; w < 5; w++) Glow(o + Turn(yaw, -1.2f - w * 0.8f, 0f) + Vector3.up * 0.2f, 0.7f + 0.35f * w, _around * 0.18f * (1f - w * 0.18f), 0.16f * (1f - w * 0.18f));
                    if (tech < 3f)
                    {
                        Box(o, yaw, new Vector3(1.9f, 0.42f, 0.62f), 0f, 1f, 8, r.seed);
                        Box(o + Turn(yaw, -0.75f, 0f), yaw, new Vector3(0.5f, 0.75f, 0.6f), 0f, 1f, 8, r.seed);
                        foreach (float x in new[] { -0.35f, 0.4f })
                        {
                            Box(o + Turn(yaw, x, 0f), yaw, new Vector3(0.06f, 1.9f, 0.06f), 0f, 1f, 8, r.seed);
                            Box(o + Turn(yaw, x + 0.08f, 0f) + Vector3.up * 0.7f, yaw, new Vector3(0.07f, 1.05f, 1.15f), 0f, 1f, 9, r.seed);
                        }
                    }
                    else if (tech < 5f)
                    {
                        Box(o, yaw, new Vector3(3.1f, 0.55f, 0.8f), 0f, 1f, 10, r.seed);
                        if (tech > 4f) for (int c = 0; c < 4; c++) Box(o + Turn(yaw, -0.5f + c * 0.5f, 0f) + Vector3.up * 0.55f, yaw, new Vector3(0.44f, 0.3f + 0.15f * ((c * 7 + k) % 3), 0.66f), 0f, 1f, 13, Mathf.Repeat(r.seed + c * 0.37f, 1f));
                        Box(o + Turn(yaw, -1.15f, 0f) + Vector3.up * 0.5f, yaw, new Vector3(0.5f, 0.6f, 0.6f), 0f, 1f, 9, r.seed);
                        if (tech < 4f)
                        {
                            Box(o + Turn(yaw, 0f, 0f) + Vector3.up * 0.5f, yaw, new Vector3(0.24f, 0.9f, 0.24f), 0f, 1f, 10, r.seed);
                            for (int c = 0; c < 6; c++) Smoke(o + Vector3.up * 1.4f, c / 6f, 0.8f, 0.15f, r.seed);
                        }
                        Glow(o + Turn(yaw, -1.1f, 0f) + Vector3.up * 1.2f, 0.9f, new Color(1f, 0.75f, 0.4f) * _night);
                    }
                    else
                    {
                        Box(o + Vector3.up * 0.35f, yaw, new Vector3(3f, 0.35f, 0.9f), 0.25f, 0.4f, 6, r.seed);
                        Glow(o + Vector3.up * 0.25f, 2.6f, new Color(0.2f, 0.9f, 1.2f) * (0.12f + 0.35f * _night));
                    }
                }
            }
        }

        void Trains()
        {
            if (_age < 3.15f || _age > 5.1f) return;
            foreach (var r in _routes)
            {
                float len = r.way.Count - 1;
                if (len < 26f || r.seed < 0.3f || time < r.open + 8f) continue;
                float head = Mathf.PingPong(time * 8.5f + r.seed * 200f, len - 8f) + 7f;
                bool back = Mathf.Repeat(time * 8.5f + r.seed * 200f, 2f * (len - 8f)) > len - 8f;
                for (int k = 0; k < 7; k++)
                {
                    float s = head - k * 1.02f;
                    Vector2 p = On(r.way, s), d = On(r.way, s + 0.4f) - On(r.way, s - 0.4f);
                    var side = new Vector2(-d.y, d.x).normalized * 0.95f;
                    float yaw = Mathf.Atan2(d.y, d.x), y = _land.Height(p.x + side.x, p.y + side.y);
                    if (_land.River(p.x, p.y) < 0.6f) y = Mathf.Max(y, _land.Height(p.x - d.x * 8f, p.y - d.y * 8f)) + 0.3f;
                    var o = new Vector3(p.x + side.x, y + 0.05f, p.y + side.y);
                    bool engine = k == (back ? 6 : 0);
                    Box(o, yaw, new Vector3(0.92f, engine ? 0.42f : 0.36f, 0.34f), 0.1f, 1f, engine ? 10 : 8, r.seed);
                    if (!engine) continue;
                    Glow(o + Vector3.up * 0.3f, 0.9f, new Color(1.8f, 1.4f, 0.8f) * _night);
                    if (_age < 4.2f) for (int c = 0; c < 9; c++)
                    {
                        float u = c / 9f, a = 0.4f * (1f - u);
                        var q = On(r.way, s + (back ? 1f : -1f) * u * 6f) + side;
                        Glow(new Vector3(q.x, y + 0.7f + u * 1.4f, q.y), 0.5f + u * 1.3f, _around * 0.6f * a, a);
                    }
                }
            }
        }

        static Vector2 On(List<Vector2> way, float s)
        {
            s = Mathf.Clamp(s, 0f, way.Count - 1.001f);
            return Vector2.Lerp(way[(int)s], way[(int)s + 1], s - (int)s);
        }

        void Caravans()
        {
            foreach (var r in _routes)
            {
                float s = (time - r.open) * CaravanSpeed;
                if (s < 0f || s > r.way.Count + 6f) continue;
                for (int k = 0; k < 8; k++)
                {
                    if (s - k * 0.6f < 0f || s - k * 0.6f > r.way.Count - 1) continue;
                    Vector2 p = On(r.way, s - k * 0.6f);
                    float y = _land.Height(p.x, p.y);
                    Box(new Vector3(p.x, y, p.y), k, new Vector3(0.14f, 0.32f, 0.14f), 0.1f, 0f, 8, k / 8f);
                    if (k % 2 == 0) Glow(new Vector3(p.x, y + 0.5f, p.y), 0.55f, new Color(2f, 0.9f, 0.25f) * (0.25f + 0.6f * _night));
                }
            }
        }

        void Rockets(float dt)
        {
            _rocketWait -= dt;
            if (_rocketWait <= 0f && _age > 5.25f && _age < 6.45f && _towns.Count > 0)
            {
                var t = _towns[_dice.Next(Mathf.Min(_towns.Count, _age > 6f ? 30 : 12))];
                float a = (float)_dice.NextDouble() * 6.283f, r = t.radius + 3f;
                Vector2 p = t.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float y = _land.Height(p.x, p.y);
                if (time > t.arrive && y > 0.3f) { _rockets.Add(new Vector4(p.x, y, p.y, time)); _rocketWait = _age > 5.95f ? 0.16f : 1.7f; }
            }
            _rockets.RemoveAll(r => time - r.w > 13f);
            float big = Mathf.Clamp(_wide * 0.6f, 1f, 2.6f);                // so a launch still shows from high above
            foreach (var r in _rockets)
            {
                float u = time - r.w, y = Climb(u);
                var o = new Vector3(r.x, r.y, r.z);
                if (u < 9f)
                {
                    Box(o + Vector3.up * y, 0f, new Vector3(0.62f, 2.7f, 0.62f) * big, 1.1f * big, 0f, 6, 0.35f);
                    Glow(o + Vector3.up * (y - 0.6f), 3.6f * big, new Color(5f, 2.6f, 1.0f) * 0.8f);
                    Glow(o + Vector3.up * (y - 1.8f), 9f * big, new Color(1f, 0.5f, 0.2f) * 0.30f);
                }
                int puffs = _rockets.Count > 30 ? 12 : 26;
                for (int k = 0; k < puffs; k++)
                {
                    float born = u * k / puffs * Mathf.Min(1f, 9f / u), old = u - born, a = 0.42f * Mathf.Exp(-old * 0.30f);
                    a *= 1.5f; float hot = Mathf.Exp(-old * 5f), spread = Climb(born) < 1f ? 1.6f : 1f;
                    Glow(o + new Vector3(Mathf.Sin(k * 2.4f) * old * 0.35f * spread + old * 0.3f, Climb(born) - 0.5f, Mathf.Cos(k * 2.4f) * old * 0.35f * spread), (1.2f + old * 1.0f) * spread * big,
                        _around * 1.8f * a + new Color(3f, 1.3f, 0.4f) * hot * 0.5f, a);
                }
            }
        }

        static float Climb(float u) => 0.9f * u * u + 0.32f * u * u * u;

        // ---------------------------------------------------------------- the pointer: a click is a meteor, a hold is a blessing

        void Hand(in SimInput i, Vector3 eye, Vector3 ray, float scale)
        {
            for (float s = scale * 0.2f; s < 1500f; s += Mathf.Max(0.4f, s * 0.006f))
            {
                var p = eye + ray * s;
                if (p.y > Mathf.Max(0f, _land.Height(p.x, p.z)) && s < 1490f) continue;
                _aim = new Vector2(Mathf.Clamp(p.x, 2f, Map - 2f), Mathf.Clamp(p.z, 2f, Map - 2f));
                break;
            }
            _wide = Mathf.Max(1f, scale / 70f);
            var at = new Vector3(_aim.x, Mathf.Max(0f, _land.Height(_aim.x, _aim.y)), _aim.y);
            _held = i.hold ? _held + i.dt : _held;
            _bless = i.hold && _held > 0.35f;
            if (_bless)
            {
                for (int k = 0; k < 34; k++)
                {
                    float u = Mathf.Repeat(time * 0.6f + k * 0.618f, 1f), a = k * 2.4f + time * 1.7f, r = scale * 0.05f * (1.1f - 0.5f * u);
                    Glow(at + new Vector3(Mathf.Cos(a) * r, u * scale * 0.16f, Mathf.Sin(a) * r), scale * 0.016f, new Color(6f, 3.8f, 1.2f) * (1f - u));
                }
                Glow(at + Vector3.up * scale * 0.02f, scale * 0.16f, new Color(1f, 0.70f, 0.25f) * 0.5f);
                Town near = null;
                foreach (var t in _towns) if (near == null || (t.at - _aim).sqrMagnitude < (near.at - _aim).sqrMagnitude) near = t;
                if (near != null && (near.at - _aim).magnitude < Mathf.Max(near.radius, 12f) + 8f)
                {
                    near.radius = Mathf.Min(near.radius + i.dt * 3f, Lots * 0.48f);
                    near.food = Mathf.Min(near.food + i.dt * 0.25f, 1.25f);
                }
                else if (_held > 0.9f && _age < 6f)
                {
                    int cell = (int)(_aim.y / CivLand.Step) * CivLand.Coarse + (int)(_aim.x / CivLand.Step);
                    if (_land.CanBuild(cell) && Settle(cell)) { _towns[_towns.Count - 1].food = 1f; _held = 0.36f; }
                }
            }
            if (i.burst)
            {
                if (_held > 0.35f) for (int k = 0; k < 9; k++) _shells.Add(new Vector4(_aim.x + Rand(5f * _wide), _aim.y + Rand(5f * _wide), time + k * 0.22f, (float)_dice.NextDouble()));
                else if (_strikeAt < 0f) { _strike = _aim; _strikeAt = time + 1.1f; }
                _held = 0f;
            }

            foreach (var f in _shells)                                   // fireworks
            {
                float u = time - f.z, high = (9f + 5f * f.w) * _wide;
                if (u < 0f) continue;
                var o = new Vector3(f.x, Mathf.Max(0f, _land.Height(f.x, f.y)), f.y);
                if (u < 0.7f) { Glow(o + Vector3.up * high * (1f - (1f - u / 0.7f) * (1f - u / 0.7f)), 0.5f * _wide, new Color(3f, 2f, 1f)); continue; }
                u -= 0.7f;
                var c = Color.HSVToRGB(f.w, 0.75f, 1f) * 5f * Mathf.Exp(-u * 2.2f);
                for (int k = 0; k < 44; k++)
                {
                    float y = 1f - (k + 0.5f) / 22f, a = k * 2.39996f, r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), far = 4.2f * _wide * (1f - Mathf.Exp(-u * 3f));
                    Glow(o + new Vector3(Mathf.Cos(a) * r * far, high + y * far - u * u * 1.6f * _wide, Mathf.Sin(a) * r * far), 0.42f * _wide, c);
                }
            }
            _shells.RemoveAll(f => time - f.z > 2.8f);

            if (_strikeAt < 0f) return;
            float left = _strikeAt - time;
            var hit = new Vector3(_strike.x, Mathf.Max(0f, _land.Height(_strike.x, _strike.y)), _strike.y);
            if (left > 0f)
                for (int k = 0; k < 40; k++)
                {
                    float back = left + k * 0.011f;
                    Glow(hit + new Vector3(-0.55f, 0.95f, 0.35f) * back * 95f, (3.4f - k * 0.07f) * _wide, new Color(6f, 2.6f, 0.8f) * (1f - k / 40f) * 0.8f);
                }
            else
            {
                float u = -left;
                Glow(hit + Vector3.up * 3f * _wide, (16f + 40f * u) * _wide, new Color(8f, 4.5f, 2f) * Mathf.Exp(-u * 5f));
                for (int k = 0; k < 90; k++)
                {
                    float a = k * 2.4f, lift = Mathf.Repeat(k * 0.618f, 1f), far = _wide * (2f + 8f * lift) * (1f - Mathf.Exp(-u * 2.4f)), cover = 0.42f * Mathf.Exp(-u * 0.8f);
                    Glow(hit + new Vector3(Mathf.Cos(a) * far, 0.6f + (1f - lift) * 13f * _wide * (1f - Mathf.Exp(-u * 1.5f)), Mathf.Sin(a) * far), (1.6f + 3f * u) * _wide,
                        _around * 0.32f * cover + new Color(4f, 1.3f, 0.25f) * Mathf.Exp(-u * 3.5f) * 0.5f, cover);
                }
                if (u > 4.5f) _strikeAt = -1f;
            }
        }

        float Rand(float r) => ((float)_dice.NextDouble() * 2f - 1f) * r;

        // ---------------------------------------------------------------- one step

        float _night;
        Color _around;
        ushort[] _halves;

        protected override void Advance(in SimInput i)
        {
            History(i.dt, i.next);
            _frame++;
            int age = Mathf.Min((int)_age, Ages.Length - 1);
            if (_frame % 12 == 1) Caption(age);

            // camera: the stage says which way to look, history says from how far
            int shot = 0;
            while (shot < Shots.Length - 2 && Shots[shot + 1].x < _age) shot++;
            var cut = Vector4.Lerp(Shots[shot], Shots[shot + 1], Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Shots[shot].x, Shots[shot + 1].x, _age)));
            var home = _towns[0].at;
            var look = Vector2.Lerp(home, Vector2.one * Map * 0.5f, cut.w);
            float ease = 1f - Mathf.Exp(-i.dt * 1.2f);
            _focus = Vector2.Lerp(_focus, look, ease);
            _focusY = Mathf.Lerp(_focusY, Mathf.Max(0f, _land.Height(_focus.x, _focus.y)) + cut.y * 0.035f, ease);
            float scale = cut.y * i.focus / View.y;
            var stage = i.view.inverse;
            Vector3 right = stage.GetColumn(0);
            var home3 = new Vector3(_focus.x, _focusY, _focus.y);
            Vector3 level = Vector3.Cross(right, Vector3.up).normalized;
            float pitch = Mathf.Asin(Mathf.Clamp(stage.GetColumn(2).y, -1f, 1f)) * Mathf.Rad2Deg + cut.z, clear = pitch;
            for (int k = 3; k <= 26; k++)
            {
                float s0 = scale * k / 20f;
                clear = Mathf.Max(clear, Mathf.Atan2(_land.Height(home3.x - level.x * s0, home3.z - level.z * s0) + scale * 0.02f - _focusY, s0) * Mathf.Rad2Deg + 5f);
            }
            _lift = Mathf.Lerp(_lift, Mathf.Min(clear, 70f) - pitch, 1f - Mathf.Exp(-i.dt * 1.5f));
            var tilt = Quaternion.AngleAxis(cut.z + _lift, right);
            Vector3 up = tilt * stage.GetColumn(1), ahead = tilt * -stage.GetColumn(2);
            var eye = home3 - ahead * scale;
            eye.y = Mathf.Max(eye.y, Mathf.Max(0f, _land.Height(eye.x, eye.z)) + 2.5f + scale * 0.03f);
            if (_shake > 0f) { eye += UnityEngine.Random.insideUnitSphere * _shake * scale * 0.006f; _shake -= i.dt * 1.4f; }
            float fov = 2f * Mathf.Atan(1f / i.proj.m11) * Mathf.Rad2Deg;
            var basis = Matrix4x4.identity;
            basis.SetColumn(0, right); basis.SetColumn(1, up); basis.SetColumn(2, -ahead); basis.SetColumn(3, new Vector4(eye.x, eye.y, eye.z, 1f));
            var clip = GL.GetGPUProjectionMatrix(Matrix4x4.Perspective(fov, (float)W / H, 0.4f, 1600f), true) * basis.inverse;
            Vector3 eyeX = right / i.proj.m00, eyeY = up / i.proj.m11;

            // the sun. It starts just below the horizon, so the first thing to see is a fire
            float phase = (time / Day + 0.53f) * 2f * Mathf.PI, high = Mathf.Sin(phase) * 0.85f + 0.12f;
            float bearing = phase * 0.5f + 0.6f;
            float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - high * high));
            var sun = new Vector3(Mathf.Cos(bearing) * flat, high, Mathf.Sin(bearing) * flat);
            float day = Smooth(-0.10f, 0.28f, high), dusk = Mathf.Exp(-high * high / 0.03f);
            _night = 1f - Smooth(-0.04f, 0.20f, high);
            Color sunLight = Color.Lerp(new Color(2.5f, 0.95f, 0.36f), new Color(2.55f, 2.3f, 1.95f), Smooth(0.02f, 0.42f, high)) * Smooth(-0.03f, 0.10f, high) * 0.92f;
            Color moonLight = new Color(0.55f, 0.76f, 1.20f) * Smooth(-0.03f, -0.16f, high);
            bool moon = high < -0.03f;
            var key = moon ? new Vector3(-sun.x, Mathf.Max(-sun.y, 0.35f), -sun.z).normalized : new Vector3(sun.x, Mathf.Max(sun.y, 0.13f), sun.z).normalized;
            float dim = Mathf.Lerp(1f, 0.42f, Smooth(3.1f, 4.2f, _age) * (1f - Smooth(6.1f, 6.6f, _age)));      // city lights need a dark sky
            moonLight *= dim;
            Color zenith = Color.Lerp(new Color(0.024f, 0.046f, 0.125f) * dim, new Color(0.11f, 0.27f, 0.62f), day);
            Color horizon = Color.Lerp(new Color(0.060f, 0.100f, 0.215f) * dim, new Color(0.56f, 0.73f, 0.92f), day);
            Color ember = new Color(1.0f, 0.36f, 0.12f) * dusk;
            _around = zenith * 0.68f + horizon * 0.37f + ember * 0.40f + (moon ? moonLight * 0.3f : sunLight * 0.22f);

            _parts.Clear(); _sprites.Clear();
            for (int k = 0; k < _towns.Count; k++)
            {
                var t = _towns[k];
                bool here = time >= t.arrive;
                float tech = Mathf.Max(0f, _age - t.lag * Mathf.Clamp01(_age * 0.7f));
                if (here) Landmark(t, tech, k == 0);
                float light = _age < 6f ? Mathf.Clamp01((tech - 0.4f) * 0.5f) * 0.42f + Smooth(3.6f, 4.3f, tech) * 0.8f + 0.02f : 1.3f * Mathf.Clamp01(1f - (_age - 6f) * (1.4f + 2f * t.seed));
                _townData[k] = new TownData { a = new Vector4(t.at.x, t.at.y, here ? t.radius : 0f, t.angle), b = new Vector4(tech, light, t.seed, here ? Clear(t, tech) : 0f) };
            }
            Ships(); Trains(); Caravans(); Rockets(i.dt);
            bool falling = _strikeAt >= 0f && time < _strikeAt;
            var s = i.uv * 2f - Vector2.one;
            Hand(i, eye, (ahead + eyeX * s.x + eyeY * s.y).normalized, scale);
            bool impact = !falling && _strikeAt >= 0f && time - i.dt < _strikeAt;
            if (impact)
            {
                _shake = 1f;
                foreach (var t in _towns) t.radius *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((t.at - _strike).magnitude / 22f));
            }
            foreach (var b in _bridges) if (time > b.c.z && _parts.Count < MostOwn) _parts.Add(b);

            if (_roadsDirty)
            {
                _roadsDirty = false;
                for (int k = 0; k < _roadMap.Length; k++) { _halves[k * 4] = Mathf.FloatToHalf(_roadMap[k].x); _halves[k * 4 + 1] = Mathf.FloatToHalf(_roadMap[k].y); }
                _roads.SetPixelData(_halves, 0);
                _roads.Apply(false);
            }
            _townBuf.SetData(_townData);
            _ownParts.SetData(_parts);
            _ownSprites.SetData(_sprites);

            foreach (int k in new[] { _lots, _realms, _woods, _traffic, _merge })
            {
                cs.SetTexture(k, "_Ground", _ground); cs.SetTexture(k, "_Normal", _normal); cs.SetTexture(k, "_Noise", _noise); cs.SetTexture(k, "_Roads", _roads);
                cs.SetBuffer(k, "_Towns", _townBuf);
            }
            cs.SetMatrix("_Clip", clip);
            cs.SetVector("_EyeO", eye);
            cs.SetInt("_TownCount", _towns.Count);
            cs.SetInt("_Frame", _frame);
            cs.SetInt("_Fresh", _fresh ? 1 : 0);
            _fresh = false;
            cs.SetFloat("_Age", _age);
            cs.SetFloat("_Night", _night);
            cs.SetVector("_Around", _around);
            cs.SetVector("_Strike", new Vector4(_strike.x, _strike.y, 7f + 2.5f * _wide, impact ? 1f : 0f));
            cs.SetInts("_Counts", _slots.Count, _parts.Count, _sprites.Count, 0);
            _partBuf.SetCounterValue(0); _spriteBuf.SetCounterValue(0); _treeBuf.SetCounterValue(0);

            cs.SetTexture(_realms, "_RealmRW", _realm); cs.SetTexture(_realms, "_OwnerRW", _owner);
            Run(_realms, Map, Map);
            cs.SetTexture(_lots, "_Realm", _realm); cs.SetTexture(_lots, "_Owner", _owner);
            cs.SetBuffer(_lots, "_LotRW", _lotBuf); cs.SetBuffer(_lots, "_PartOut", _partBuf); cs.SetBuffer(_lots, "_SpriteOut", _spriteBuf);
            Run(_lots, Towns * Lots * Lots);
            cs.SetTexture(_woods, "_Realm", _realm); cs.SetBuffer(_woods, "_TreeOut", _treeBuf);
            Run(_woods, Trees, Trees);
            cs.SetBuffer(_traffic, "_Points", _pointBuf); cs.SetBuffer(_traffic, "_Slots", _slotBuf);
            cs.SetBuffer(_traffic, "_PartOut", _partBuf); cs.SetBuffer(_traffic, "_SpriteOut", _spriteBuf);
            Run(_traffic, MostSlots);
            cs.SetBuffer(_merge, "_OwnParts", _ownParts); cs.SetBuffer(_merge, "_OwnSprites", _ownSprites);
            cs.SetBuffer(_merge, "_PartOut", _partBuf); cs.SetBuffer(_merge, "_SpriteOut", _spriteBuf);
            Run(_merge, MostOwn);
            GraphicsBuffer.CopyCount(_partBuf, _args, 4);
            GraphicsBuffer.CopyCount(_treeBuf, _args, 20);
            GraphicsBuffer.CopyCount(_spriteBuf, _args, 36);

            // the sun's own view of the part of the island in the picture
            float half = Mathf.Clamp(scale * 1.15f, 34f, 330f);
            Vector3 lx = Vector3.Cross(Vector3.up, key).normalized, ly = Vector3.Cross(key, lx);
            var middle = new Vector3(_focus.x, 0f, _focus.y) + new Vector3(ahead.x, 0f, ahead.z).normalized * scale * 0.22f;
            float texel = 2f * half / ShadowSize;
            var lit = Matrix4x4.identity;
            var from = lx * (Mathf.Round(Vector3.Dot(middle, lx) / texel) * texel) + ly * (Mathf.Round(Vector3.Dot(middle, ly) / texel) * texel) + key * Vector3.Dot(middle, key);
            lit.SetColumn(0, lx); lit.SetColumn(1, ly); lit.SetColumn(2, key); lit.SetColumn(3, new Vector4(from.x, from.y, from.z, 1f));
            var lightClip = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-half, half, -half, half, -500f, 500f), true) * lit.inverse;

            _mat.SetVector("_EyeO", eye); _mat.SetVector("_EyeX", eyeX); _mat.SetVector("_EyeY", eyeY); _mat.SetVector("_EyeZ", ahead);
            _mat.SetVector("_Key", key); _mat.SetVector("_KeyCol", moon ? moonLight : sunLight);
            _mat.SetVector("_Sun", sun); _mat.SetVector("_Zenith", zenith); _mat.SetVector("_Horizon", horizon); _mat.SetVector("_Ember", ember);
            _mat.SetVector("_Around", _around);
            _mat.SetFloat("_Night", _night); _mat.SetFloat("_T", time); _mat.SetFloat("_Age", _age); _mat.SetFloat("_Scale", scale);
            _mat.SetFloat("_Texel", texel);
            _mat.SetMatrix("_LightClip", lightClip); _mat.SetMatrix("_ViewClip", clip);
            _mat.SetTexture("_Ground", _ground); _mat.SetTexture("_Normal", _normal); _mat.SetTexture("_Noise", _noise); _mat.SetTexture("_Roads", _roads);
            _mat.SetTexture("_Realm", _realm); _mat.SetTexture("_Owner", _owner); _mat.SetTexture("_ShadowMap", _shadow);
            _mat.SetTexture("_Scene", _scene); _mat.SetTexture("_Mid", _mid);
            _mat.SetBuffer("_Parts", _partBuf); _mat.SetBuffer("_Sprites", _spriteBuf); _mat.SetBuffer("_TreesIn", _treeBuf); _mat.SetBuffer("_Towns", _townBuf);

            _cmd.Clear();
            _cmd.SetRenderTarget(_shadow);
            _cmd.ClearRenderTarget(true, false, Color.clear);
            _cmd.SetGlobalMatrix("_Clip", lightClip);
            _cmd.DrawProcedural(_groundTris, Matrix4x4.identity, _mat, 6, MeshTopology.Triangles, _groundTris.count);
            _cmd.DrawProceduralIndirect(Matrix4x4.identity, _mat, 7, MeshTopology.Triangles, _args, 0);
            _cmd.DrawProceduralIndirect(Matrix4x4.identity, _mat, 8, MeshTopology.Triangles, _args, 16);
            _cmd.SetRenderTarget(_scene);
            _cmd.ClearRenderTarget(true, true, new Color(0f, 0f, 0f, 2000f));
            _cmd.SetGlobalMatrix("_Clip", clip);
            _cmd.DrawProcedural(_groundTris, Matrix4x4.identity, _mat, 0, MeshTopology.Triangles, _groundTris.count);
            _cmd.DrawProceduralIndirect(Matrix4x4.identity, _mat, 1, MeshTopology.Triangles, _args, 0);
            _cmd.DrawProceduralIndirect(Matrix4x4.identity, _mat, 2, MeshTopology.Triangles, _args, 16);
            _cmd.DrawProceduralIndirect(Matrix4x4.identity, _mat, 3, MeshTopology.Triangles, _args, 32);
            _cmd.SetRenderTarget(_mid);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 4, MeshTopology.Triangles, 3);
            _cmd.SetRenderTarget(_image);
            _cmd.DrawProcedural(Matrix4x4.identity, _mat, 5, MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(_cmd);
        }

        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        void Caption(int age)
        {
            float year = Along(Years, _age), people = 0f, dense = Along(Density, _age);
            foreach (var t in _towns) if (time >= t.arrive) people += t.radius * t.radius * dense;
            string count = people >= 1000f ? $"{people / 1000f:0.0} million" : people >= 1f ? $"{people:0} thousand" : $"{Mathf.Max(people * 1000f, 1f):0}";
            string when = year < 0f ? $"{-year:0} BC" : $"{year:0}";
            subtitle = $"{Ages[age]}  ·  {when}  ·  {_towns.Count} {(_towns.Count == 1 ? "town" : "towns")}  ·  {count} people";
        }

        public override void Dispose()
        {
            Free(_ground, _normal, _noise, _realm, _owner, _shadow, _scene, _mid, _image);
            if (Application.isPlaying) Object.Destroy(_roads); else Object.DestroyImmediate(_roads);
            foreach (var b in new[] { _townBuf, _lotBuf, _partBuf, _spriteBuf, _treeBuf, _ownParts, _ownSprites, _pointBuf, _slotBuf, _args, _groundTris, _fieldBuf }) b.Dispose();
            _cmd.Dispose();
        }
    }
}
