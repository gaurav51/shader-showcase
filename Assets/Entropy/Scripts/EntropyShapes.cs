using System;
using System.Collections.Generic;
using UnityEngine;

namespace Entropy
{
    /// <summary>One block's place in a shape, relative to the shape's centre.</summary>
    public struct Slot
    {
        public Vector3 pos, size;
        public Quaternion rot;
        public float order;     // 0..1, when it leaves the rubble
        public float tint;      // 0..1 along the act's palette
        public float spin;      // multiplier on the act's rotation
    }

    /// <summary>The five shapes. Each returns exactly <see cref="Count"/> slots.</summary>
    public static class EntropyShapes
    {
        public const int Count = 1600;
        const float Golden = 2.39996323f;

        public static Slot[] Planet()
        {
            var s = new List<Slot>(Count);
            void Shell(int n, float r, float size, float order0, float order1)
            {
                for (int i = 0; i < n; i++)
                {
                    float y = 1f - 2f * (i + 0.5f) / n, a = i * Golden, k = Mathf.Sqrt(1f - y * y);
                    var dir = new Vector3(Mathf.Cos(a) * k, y, Mathf.Sin(a) * k);
                    s.Add(new Slot
                    {
                        pos = dir * r, rot = Quaternion.LookRotation(dir, Vector3.up), size = Vector3.one * size,
                        order = Mathf.Lerp(order0, order1, (y + 1f) * 0.5f),
                        tint = 0.28f + 0.2f * Mathf.Sin(y * 9f + 0.7f * Mathf.Sin(a % (Mathf.PI * 2f))), spin = 1f
                    });
                }
            }
            Shell(80, 1.5f, 0.6f, 0f, 0.1f);
            Shell(220, 2.8f, 0.6f, 0.05f, 0.2f);
            Shell(860, 4.3f, 0.5f, 0.15f, 0.65f);
            int ring = Count - s.Count;
            for (int i = 0; i < ring; i++)
            {
                float u = (i + 0.5f) / ring, a = i * Golden, r = Mathf.Sqrt(Mathf.Lerp(5.9f * 5.9f, 8.6f * 8.6f, u));
                if (r > 7.1f) r += 0.35f;      // Cassini gap
                s.Add(new Slot
                {
                    pos = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r),
                    rot = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), size = new Vector3(0.3f, 0.12f, 0.5f),
                    order = 0.6f + 0.4f * u, tint = 0.72f + 0.28f * u,
                    spin = 2.6f * Mathf.Pow(5.9f / r, 1.5f)     // inner orbits run faster
                });
            }
            return s.ToArray();
        }

        public static Slot[] Tower()
        {
            const int perCourse = 40, courses = Count / perCourse;
            const float radius = 4.2f, h = 0.42f;
            var s = new Slot[Count];
            for (int i = 0; i < Count; i++)
            {
                int c = i / perCourse;
                float a = (i % perCourse + (c & 1) * 0.5f) / perCourse * Mathf.PI * 2f;
                s[i] = new Slot
                {
                    pos = new Vector3(Mathf.Cos(a) * radius, (c + 0.5f) * h, Mathf.Sin(a) * radius),
                    rot = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), size = new Vector3(0.62f, h, 0.58f),
                    order = (c + (i % perCourse) / (float)perCourse) / courses,     // laid in a rising spiral
                    tint = Mathf.Repeat(a / (Mathf.PI * 2f) * 2f + c * 0.05f, 1f)   // a two-start helix of colour
                };
            }
            return s;
        }

        /// <summary>Radial domino lines. Lines double twice on the way out: 32, 64, then 128.</summary>
        public static Slot[] Bloom()
        {
            var s = new List<Slot>(Count);
            const float h = 1.5f, inner = 2.9f, gap = 0.6f;
            for (int ring = 0; s.Count < Count; ring++)
            {
                int n = ring < 4 ? 32 : ring < 13 ? 64 : 128;
                // the half step puts each domino where the lines split squarely before a pair
                float r = inner + ring * gap, offset = ring < 4 ? 0f : 0.5f;
                for (int i = 0; i < n; i++)
                {
                    float a = (i + offset) / n * Mathf.PI * 2f;
                    s.Add(new Slot
                    {
                        pos = new Vector3(Mathf.Cos(a) * r, h * 0.5f, Mathf.Sin(a) * r),
                        rot = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))),
                        size = new Vector3(0.46f, h, 0.15f), order = ring / 19f, tint = ring / 19f
                    });
                }
            }
            return s.ToArray();
        }

        public static Slot[] Knot()
        {
            const int around = 8, along = Count / around;
            var s = new Slot[Count];
            Vector3 P(float t)
            {
                float r = 5.2f + 2.1f * Mathf.Cos(3f * t);
                return new Vector3(r * Mathf.Cos(2f * t), 2.4f * Mathf.Sin(3f * t), r * Mathf.Sin(2f * t));
            }
            for (int i = 0; i < Count; i++)
            {
                float u = (i / around) / (float)along, t = u * Mathf.PI * 2f;
                Vector3 p = P(t), tangent = (P(t + 0.01f) - P(t - 0.01f)).normalized;
                Vector3 side = Vector3.Cross(tangent, Vector3.up).normalized, up = Vector3.Cross(side, tangent);
                float a = (i % around + 0.5f * (i / around % 2)) / around * Mathf.PI * 2f;
                Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                s[i] = new Slot
                {
                    pos = p + dir * 0.85f, rot = Quaternion.LookRotation(tangent, dir), size = new Vector3(0.5f, 0.22f, 0.32f),
                    order = u, tint = 0.5f - 0.5f * Mathf.Cos(t * 2f), spin = 1f
                };
            }
            return s;
        }

        public static Slot[] Heart()
        {
            const float scale = 5.6f;
            bool Inside(Vector3 p)
            {
                float x2 = p.x * p.x, y3 = p.y * p.y * p.y, z2 = p.z * p.z;
                float q = x2 + p.y * p.y + 2.25f * z2 - 1f;
                return q * q * q - x2 * y3 - 0.1125f * z2 * y3 <= 0f;
            }
            // Shrink the voxels until the skin alone needs more blocks than there are, then step back one.
            List<Vector3> skin = null, core = null;
            float step = 0.16f;
            for (float st = step; ; st -= 0.002f)
            {
                var sk = new List<Vector3>(); var co = new List<Vector3>();
                int n = Mathf.CeilToInt(1.4f / st);
                for (int x = -n; x <= n; x++)
                for (int y = -n; y <= n; y++)
                for (int z = -n; z <= n; z++)
                {
                    var p = new Vector3(x, y, z) * st;
                    if (!Inside(p)) continue;
                    bool buried = Inside(p + Vector3.right * st) && Inside(p - Vector3.right * st) && Inside(p + Vector3.up * st)
                               && Inside(p - Vector3.up * st) && Inside(p + Vector3.forward * st) && Inside(p - Vector3.forward * st);
                    (buried ? co : sk).Add(p);
                }
                if (skin != null && sk.Count > Count) break;
                if (sk.Count + co.Count >= Count) { skin = sk; core = co; step = st; }
            }
            core.Sort((a, b) => b.sqrMagnitude.CompareTo(a.sqrMagnitude));
            skin.AddRange(core.GetRange(0, Count - skin.Count));

            var s = new Slot[Count];
            for (int i = 0; i < Count; i++)
            {
                Vector3 p = skin[i];
                s[i] = new Slot
                {
                    pos = p * scale, rot = Quaternion.identity, size = Vector3.one * (step * scale * 0.94f),
                    order = Mathf.Clamp01((p.y + 1f) / 2.25f), tint = Mathf.Clamp01((p.y + 1f) / 2.25f), spin = 1f
                };
            }
            return s;
        }
    }
}
