using System.Collections.Generic;
using UnityEngine;

namespace SimShowcase
{
    /// <summary>
    /// The island a civilization grows on. Mountains rise, rain runs downhill and rivers cut the
    /// valleys, so every river has a source, joins others and reaches the sea. It also finds the
    /// way for roads and ships.
    /// </summary>
    public class CivLand
    {
        public const int Size = 512, Coarse = 128, Step = Size / Coarse;     // Size must match MAP in CivCommon.hlsl
        /// <summary>Height above the sea, distance to the nearest river bank (negative: in the water), fertility, forest.</summary>
        public readonly Vector4[] field = new Vector4[Size * Size];
        /// <summary>How good a place each coarse cell is to live, 0 where nobody can.</summary>
        public readonly float[] worth = new float[Coarse * Coarse];
        public readonly bool[] road = new bool[Coarse * Coarse];
        readonly float[] _rough = new float[Coarse * Coarse];
        readonly bool[] _sea = new bool[Coarse * Coarse], _river = new bool[Coarse * Coarse];

        static readonly int[] Dx = { 1, 0, -1, 0, 1, -1, -1, 1 }, Dy = { 0, 1, 0, -1, 1, 1, -1, -1 };

        // drainage of the grid being worked on
        int[] _to, _order;
        float[] _area;
        int _count;
        Vector2 _offset;

        public CivLand(int seed)
        {
            _offset = new Vector2(seed * 17.31f % 400f, seed * 41.77f % 400f);
            float[] h = new float[Coarse * Coarse];
            Erode(h, Coarse, 26, 2.5f);
            h = Finer(h, Coarse, 1.2f);
            Erode(h, Coarse * 2, 7, 1.2f);
            h = Finer(h, Coarse * 2, 0.5f);
            Erode(h, Size, 1, 0.8f);

            for (int pass = 0; pass < 5; pass++) Creep(h);
            var sorted = (float[])h.Clone();
            System.Array.Sort(sorted);
            float scale = 43f / Mathf.Max(sorted[(int)(sorted.Length * 0.997f)], 1e-3f);
            var coast = new float[h.Length];
            for (int i = 0; i < h.Length; i++) { h[i] *= scale; coast[i] = Land(i, Size) > 0f ? 1e4f : 0f; }
            var shore = new float[h.Length];
            for (int i = 0; i < h.Length; i++) shore[i] = coast[i] > 0f ? 0f : 1e4f;
            Spread(coast);
            Spread(shore);
            var river = Rivers(h);
            var wet = (float[])river.Clone();
            Spread(wet);

            for (int y = 0, i = 0; y < Size; y++)
                for (int x = 0; x < Size; x++, i++)
                {
                    bool land = coast[i] > 0f;
                    float e = land ? 0.25f + h[i] + Mathf.Min(coast[i], 6f) * 0.10f : -Mathf.Min(0.25f + shore[i] * 0.30f, 18f);
                    if (land) e = Mathf.Min(e, Mathf.Max(0.3f, _bed[i] + 0.12f + Mathf.Max(river[i], 0f) * (0.42f + 0.12f * river[i])));
                    int l = i - (x > 0 ? 1 : 0), r = i + (x < Size - 1 ? 1 : 0), d = i - (y > 0 ? Size : 0), u = i + (y < Size - 1 ? Size : 0);
                    float slope = new Vector2(h[r] - h[l], h[u] - h[d]).magnitude * 0.5f;
                    float low = Mathf.Clamp01(1.15f - h[i] / 20f), flat = Mathf.Clamp01(1.2f - slope * 2.2f);
                    float damp = Mathf.Exp(-Mathf.Max(wet[i], 0f) / 16f);
                    float fertile = land ? low * flat * Mathf.Clamp01(0.46f + 0.7f * damp) : 0f;
                    float woods = Fbm(new Vector2(x, y) / Size * 9f + Vector2.one * 71f, 3);
                    float forest = land ? Mathf.Clamp01((woods - 0.40f) * 4.5f + 0.25f * damp + slope * 0.5f) * Mathf.Clamp01((29f - h[i]) / 9f) * Mathf.Clamp01((coast[i] - 2f) / 5f) : 0f;
                    field[i] = new Vector4(e, river[i], fertile, forest);
                }

            for (int y = 0; y < Coarse; y++)
                for (int x = 0; x < Coarse; x++)
                {
                    float lo = 1e4f, hi = -1e4f, good = 0f, bank = 1e4f, near = 1e4f;
                    for (int k = 0; k < Step * Step; k++)
                    {
                        int i = (y * Step + k / Step) * Size + x * Step + k % Step;
                        lo = Mathf.Min(lo, field[i].x); hi = Mathf.Max(hi, field[i].x);
                        good += field[i].z; bank = Mathf.Min(bank, wet[i]); near = Mathf.Min(near, coast[i]);
                    }
                    int c = y * Coarse + x;
                    _sea[c] = hi < -0.4f;
                    _rough[c] = lo < 0.3f ? 1e4f : (hi - lo) / Step;
                    _river[c] = bank < 0f;
                    bool edge = x < 6 || y < 6 || x > Coarse - 7 || y > Coarse - 7;
                    worth[c] = lo < 0.4f || hi - lo > 3.2f || edge ? 0f
                        : good / (Step * Step) + 0.30f * Mathf.Exp(-Mathf.Max(bank, 0f) / 6f) + 0.30f * Mathf.Exp(-Mathf.Abs(near - 9f) / 7f);
                }
            Mainland();
        }

        // Nobody settles where no road can lead: only the largest stretch of walkable land counts
        void Mainland()
        {
            var part = new int[Coarse * Coarse];
            var todo = new Stack<int>();
            int best = 0, most = 0;
            for (int c = 0, id = 0; c < part.Length; c++)
            {
                if (part[c] != 0 || !CanBuild(c)) continue;
                int size = 0;
                part[c] = ++id;
                todo.Push(c);
                while (todo.Count > 0)
                {
                    int i = todo.Pop();
                    size++;
                    for (int d = 0; d < 8; d++)
                    {
                        int x = i % Coarse + Dx[d], y = i / Coarse + Dy[d], j = y * Coarse + x;
                        if (x < 0 || y < 0 || x >= Coarse || y >= Coarse || part[j] != 0 || !CanBuild(j)) continue;
                        part[j] = id;
                        todo.Push(j);
                    }
                }
                if (size > most) { most = size; best = id; }
            }
            for (int c = 0; c < part.Length; c++) if (part[c] != best) worth[c] = 0f;
        }

        public float Height(float x, float z)
        {
            x = Mathf.Clamp(x - 0.5f, 0f, Size - 1.01f); z = Mathf.Clamp(z - 0.5f, 0f, Size - 1.01f);
            int i = (int)z * Size + (int)x;
            float u = x - (int)x, v = z - (int)z;
            return Mathf.Lerp(Mathf.Lerp(field[i].x, field[i + 1].x, u), Mathf.Lerp(field[i + Size].x, field[i + Size + 1].x, u), v);
        }

        public float River(float x, float z) => field[Mathf.Clamp((int)z, 0, Size - 1) * Size + Mathf.Clamp((int)x, 0, Size - 1)].y;

        // ---------------------------------------------------------------- shaping the land

        float Fbm(Vector2 p, int octaves)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            p += _offset + Vector2.one * 500f;
            for (int k = 0; k < octaves; k++) { sum += amp * Mathf.PerlinNoise(p.x, p.y); total += amp; amp *= 0.5f; p = p * 2.03f + new Vector2(13.7f, 7.1f); }
            return sum / total;
        }

        // how far inside the coast a cell is; the sea is where this is not positive
        float Land(int i, int n)
        {
            var p = new Vector2((i % n + 0.5f) / n, (i / n + 0.5f) / n) * 2f - Vector2.one;
            return 0.74f - new Vector2(p.x, p.y * 1.08f).magnitude + (Fbm(p * 1.5f, 6) - 0.5f) * 1.15f;
        }

        float Uplift(int i, int n)
        {
            var p = new Vector2((i % n + 0.5f) / n, (i / n + 0.5f) / n) * 2f - Vector2.one;
            float turn = _offset.x, along = p.x * Mathf.Cos(turn) + p.y * Mathf.Sin(turn), off = p.y * Mathf.Cos(turn) - p.x * Mathf.Sin(turn);
            off -= 0.24f + 0.20f * Mathf.Sin(along * 3f + _offset.y);                         // a range to one side, plains on the other
            float range = Mathf.Exp(-off * off / 0.035f) * Mathf.Clamp01(Fbm(p * 2.4f + Vector2.one * 31f, 3) * 2.6f - 0.55f);
            float hills = Mathf.Clamp01(Fbm(p * 3.1f + Vector2.one * 57f, 3) * 3.2f - 1.65f);
            return 0.022f + 1.05f * range + 0.12f * hills;
        }

        void Erode(float[] h, int n, int rounds, float dt)
        {
            float cell = (float)Size / n;
            var up = new float[n * n];
            for (int i = 0; i < up.Length; i++) up[i] = Land(i, n) > 0f ? Uplift(i, n) : -1f;
            for (int k = 0; k < rounds; k++)
            {
                Drain(h, up, n);
                for (int j = 0; j < _count; j++)         // downstream first, so each cell meets a finished valley
                {
                    int i = _order[j], t = _to[i];
                    float far = i % n != t % n && i / n != t / n ? cell * 1.414f : cell;
                    float f = dt * Mathf.Sqrt(_area[i]) * cell / far;
                    h[i] = (h[i] + dt * up[i] + f * h[t]) / (1f + f);
                }
            }
            Drain(h, up, n);
        }

        // Floods inward from the sea, always from the lowest place reached, so no hollow is left
        // without a way out. Then every cell passes its rain to its steepest neighbour.
        void Drain(float[] h, float[] up, int n)
        {
            var seen = new bool[n * n];
            _to = new int[n * n]; _order = new int[n * n]; _area = new float[n * n];
            _count = 0;
            var heap = new Heap(n * n);
            for (int i = 0; i < h.Length; i++)
            {
                if (up[i] >= 0f) continue;
                h[i] = 0f; seen[i] = true; _to[i] = i;
                for (int d = 0; d < 4; d++)
                {
                    int x = i % n + Dx[d], y = i / n + Dy[d];
                    if (x < 0 || y < 0 || x >= n || y >= n || up[y * n + x] < 0f) continue;
                    heap.Push(0f, i);
                    break;
                }
            }
            while (heap.Count > 0)
            {
                int i = heap.Pop();
                int cx = i % n, cy = i / n;
                if (up[i] >= 0f)
                {
                    _order[_count++] = i;
                    float steep = 0f;
                    for (int d = 0; d < 8; d++)
                    {
                        int x = cx + Dx[d], y = cy + Dy[d];
                        if (x < 0 || y < 0 || x >= n || y >= n || !seen[y * n + x]) continue;      // unseen ground is not final yet
                        float s = (h[i] - h[y * n + x]) * (d < 4 ? 1f : 0.7071f);
                        if (s > steep) { steep = s; _to[i] = y * n + x; }
                    }
                }
                for (int d = 0; d < 8; d++)
                {
                    int x = cx + Dx[d], y = cy + Dy[d];
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;
                    int j = y * n + x;
                    if (seen[j]) continue;
                    seen[j] = true;
                    h[j] = Mathf.Max(h[j], h[i] + 1e-4f);
                    heap.Push(h[j], j);
                }
            }
            float rain = (float)Size / n * Size / n;
            for (int j = _count - 1; j >= 0; j--) { int i = _order[j]; _area[i] += rain; _area[_to[i]] += _area[i]; }
        }

        static void Creep(float[] h)
        {
            for (int y = 1; y < Size - 1; y++)
                for (int x = 1; x < Size - 1; x++)
                {
                    int i = y * Size + x;
                    if (h[i] > 0f) h[i] = Mathf.Lerp(h[i], (h[i - 1] + h[i + 1] + h[i - Size] + h[i + Size]) * 0.25f, 0.7f);
                }
        }

        float[] Finer(float[] h, int n, float grain)
        {
            int m = n * 2;
            var o = new float[m * m];
            for (int y = 0; y < m; y++)
                for (int x = 0; x < m; x++)
                {
                    float u = Mathf.Clamp(x * 0.5f - 0.25f, 0f, n - 1.01f), v = Mathf.Clamp(y * 0.5f - 0.25f, 0f, n - 1.01f);
                    int i = (int)v * n + (int)u;
                    u -= (int)u; v -= (int)v;
                    float a = Mathf.Lerp(Mathf.Lerp(h[i], h[i + 1], u), Mathf.Lerp(h[i + n], h[i + n + 1], u), v);
                    o[y * m + x] = Mathf.Max(0f, a + Mathf.Min(a * 0.12f, grain) * (Mathf.PerlinNoise(x * 0.37f + 3f, y * 0.37f + 9f) - 0.5f));
                }
            return o;
        }

        // distance to the nearest zero, good to a few percent
        static void Spread(float[] d)
        {
            for (int i = 0; i < d.Length; i++)
            {
                int x = i % Size, y = i / Size;
                if (x > 0) d[i] = Mathf.Min(d[i], d[i - 1] + 1f);
                if (y > 0) d[i] = Mathf.Min(d[i], d[i - Size] + 1f);
                if (x > 0 && y > 0) d[i] = Mathf.Min(d[i], d[i - Size - 1] + 1.414f);
                if (x < Size - 1 && y > 0) d[i] = Mathf.Min(d[i], d[i - Size + 1] + 1.414f);
            }
            for (int i = d.Length - 1; i >= 0; i--)
            {
                int x = i % Size, y = i / Size;
                if (x < Size - 1) d[i] = Mathf.Min(d[i], d[i + 1] + 1f);
                if (y < Size - 1) d[i] = Mathf.Min(d[i], d[i + Size] + 1f);
                if (x < Size - 1 && y < Size - 1) d[i] = Mathf.Min(d[i], d[i + Size + 1] + 1.414f);
                if (x > 0 && y < Size - 1) d[i] = Mathf.Min(d[i], d[i + Size - 1] + 1.414f);
            }
        }

        float[] _bed;

        float[] Rivers(float[] h)
        {
            const float source = 1500f;
            var dist = new float[h.Length];
            _bed = new float[h.Length];
            for (int i = 0; i < dist.Length; i++) { dist[i] = 1e4f; _bed[i] = 1e4f; }
            var fed = new bool[h.Length];
            for (int j = 0; j < _count; j++) if (_area[_order[j]] > source) fed[_to[_order[j]]] = true;
            var done = new bool[h.Length];
            for (int j = _count - 1; j >= 0; j--)
            {
                int i = _order[j];
                if (_area[i] <= source || fed[i]) continue;       // start at the springs
                var path = new List<Vector4>();
                for (int k = i, more = 1; more >= 0; k = _to[k])
                {
                    path.Add(new Vector4(k % Size + 0.5f, k / Size + 0.5f, h[k], 0.15f + 0.0105f * Mathf.Sqrt(_area[k])));
                    if (done[k] || _to[k] == k) more--;
                    done[k] = true;
                    if (_to[k] == k) break;
                }
                for (int pass = 0; pass < 10; pass++)
                    for (int k = 1; k < path.Count - 1; k++) path[k] = (path[k - 1] + path[k] * 2f + path[k + 1]) * 0.25f;
                // on the plains water wanders. The bend depends only on the place, so rivers still meet
                bool mouth = _to[(int)path[path.Count - 1].y * Size + (int)path[path.Count - 1].x] == (int)path[path.Count - 1].y * Size + (int)path[path.Count - 1].x;
                for (int k = 0; k < path.Count; k++)
                {
                    var p = path[k];
                    float bend = 17f * Mathf.Clamp01(1.1f - p.z / 7f) * (mouth ? Mathf.Clamp01((path.Count - 1 - k) / 22f) : 1f);
                    p.x += bend * (Mathf.PerlinNoise(path[k].x * 0.047f + 11f, path[k].y * 0.047f + 5f) - 0.5f) + bend * 0.45f * (Mathf.PerlinNoise(path[k].x * 0.13f + 2f, path[k].y * 0.13f + 8f) - 0.5f);
                    p.y += bend * (Mathf.PerlinNoise(path[k].x * 0.047f + 47f, path[k].y * 0.047f + 31f) - 0.5f) + bend * 0.45f * (Mathf.PerlinNoise(path[k].x * 0.13f + 21f, path[k].y * 0.13f + 77f) - 0.5f);
                    path[k] = p;
                }
                foreach (var p in path)
                    for (int y = Mathf.Max(0, (int)p.y - 9); y <= Mathf.Min(Size - 1, (int)p.y + 9); y++)
                        for (int x = Mathf.Max(0, (int)p.x - 9); x <= Mathf.Min(Size - 1, (int)p.x + 9); x++)
                        {
                            float d = new Vector2(x + 0.5f - p.x, y + 0.5f - p.y).magnitude - p.w;
                            int c = y * Size + x;
                            if (d < dist[c]) { dist[c] = d; _bed[c] = p.z; }
                        }
            }
            return dist;
        }

        // ---------------------------------------------------------------- finding the way

        /// <summary>
        /// The cheapest way from one coarse cell to another, or to the nearest road when target is -1.
        /// By land it avoids slopes and follows roads that exist; by sea it keeps off the shore. Null if there is none.
        /// </summary>
        public List<int> Way(int from, int target, bool sea)
        {
            const int n = Coarse;
            var cost = new float[n * n];
            var back = new int[n * n];
            for (int i = 0; i < cost.Length; i++) cost[i] = 1e9f;
            var heap = new Heap(n * n * 8);
            cost[from] = 0f; back[from] = -1;
            heap.Push(0f, from);
            while (heap.Count > 0)
            {
                int i = heap.Pop();
                if (i == target || (target < 0 && road[i]))
                {
                    var way = new List<int>();
                    for (int k = i; k >= 0; k = back[k]) way.Add(k);
                    return way;                                       // target first
                }
                for (int d = 0; d < 8; d++)
                {
                    int x = i % n + Dx[d], y = i / n + Dy[d];
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;
                    int j = y * n + x;
                    if (sea ? !_sea[j] : _rough[j] > 1e3f) continue;
                    float c = sea ? 1f + Shore(x, y) : (1f + _rough[j] * 5f + (_river[j] ? 1.6f : 0f)) * (road[j] ? 0.3f : 1f);
                    c = cost[i] + c * (d < 4 ? 1f : 1.414f);
                    if (c >= cost[j]) continue;
                    cost[j] = c; back[j] = i;
                    heap.Push(c + (target < 0 ? 0f : 0.3f * new Vector2(x - target % n, y - target / n).magnitude), j);
                }
            }
            return null;
        }

        float Shore(int x, int y)
        {
            for (int d = 0; d < 8; d++)
            {
                int u = x + Dx[d] * 2, v = y + Dy[d] * 2;
                if (u >= 0 && v >= 0 && u < Coarse && v < Coarse && !_sea[v * Coarse + u]) return 2f;
            }
            return 0f;
        }

        public bool CanBuild(int cell) => _rough[cell] < 1e3f;

        /// <summary>The open water a town can launch ships from, or -1.</summary>
        public int Harbour(int cell)
        {
            int best = -1;
            float near = 6f;
            for (int y = -6; y <= 6; y++)
                for (int x = -6; x <= 6; x++)
                {
                    int u = cell % Coarse + x, v = cell / Coarse + y;
                    if (u < 0 || v < 0 || u >= Coarse || v >= Coarse || !_sea[v * Coarse + u]) continue;
                    float d = new Vector2(x, y).magnitude;
                    if (d < near) { near = d; best = v * Coarse + u; }
                }
            return best;
        }

        public static Vector2 Centre(int cell) => new Vector2(cell % Coarse + 0.5f, cell / Coarse + 0.5f) * Step;

        /// <summary>Rounds the corners of a way and returns points one unit apart.</summary>
        public static List<Vector2> Smooth(List<Vector2> p)
        {
            for (int pass = 0; pass < 3; pass++)
                for (int k = 1; k < p.Count - 1; k++) p[k] = (p[k - 1] + p[k] * 2f + p[k + 1]) * 0.25f;
            var dense = new List<Vector2>();
            for (int k = 0; k < p.Count - 1; k++)
            {
                Vector2 a = p[Mathf.Max(k - 1, 0)], b = p[k], c = p[k + 1], d = p[Mathf.Min(k + 2, p.Count - 1)];
                for (int s = 0; s < 8; s++)
                {
                    float t = s / 8f;
                    dense.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }
            dense.Add(p[p.Count - 1]);
            var o = new List<Vector2> { dense[0] };
            float left = 1f;
            for (int k = 1; k < dense.Count; k++)
            {
                Vector2 a = dense[k - 1], b = dense[k];
                float len = (b - a).magnitude, at = 0f;
                while (len - at >= left) { at += left; o.Add(Vector2.Lerp(a, b, at / len)); left = 1f; }
                left -= len - at;
            }
            return o;
        }

        class Heap
        {
            readonly float[] _key;
            readonly int[] _value;
            public int Count;

            public Heap(int most) { _key = new float[most + 1]; _value = new int[most + 1]; }

            public void Push(float key, int value)
            {
                int i = ++Count;
                for (; i > 1 && _key[i >> 1] > key; i >>= 1) { _key[i] = _key[i >> 1]; _value[i] = _value[i >> 1]; }
                _key[i] = key; _value[i] = value;
            }

            public int Pop()
            {
                int top = _value[1], last = _value[Count];
                float key = _key[Count--];
                int i = 1;
                for (int c = 2; c <= Count; c = i << 1)
                {
                    if (c < Count && _key[c + 1] < _key[c]) c++;
                    if (_key[c] >= key) break;
                    _key[i] = _key[c]; _value[i] = _value[c]; i = c;
                }
                _key[i] = key; _value[i] = last;
                return top;
            }
        }
    }
}
