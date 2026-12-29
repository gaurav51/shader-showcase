using UnityEngine;

namespace Sunchaser
{
    /// <summary>The endless dune field as a pure function. Must match ScHeightCrest in SunchaserCommon.hlsl.</summary>
    public static class Dunes
    {
        public static float Height(float x, float z) => Height(x, z, out _);

        public static float Height(float x, float z, out float crest)
        {
            float wx = x + 22f * Mathf.Sin(z * 0.0071f + 1.3f);
            float a1 = z * 0.0359f + 1.25f * Mathf.Sin(wx * 0.0093f + 0.7f) + 0.7f * Mathf.Sin(wx * 0.021f + z * 0.0032f);
            a1 -= 0.35f * Mathf.Cos(a1);
            float s1 = Mathf.Sin(a1 * 0.5f);
            crest = 1f - Mathf.Sqrt(s1 * s1 + 0.012f);
            float a2 = z * 0.046f + x * 0.034f + 1.1f * Mathf.Sin(x * 0.013f - z * 0.006f);
            float s2 = Mathf.Sin(a2 * 0.5f);
            float r2 = 1f - Mathf.Sqrt(s2 * s2 + 0.02f);
            float amp = 21f + 8f * Mathf.Sin(x * 0.0043f + z * 0.0019f);
            float m = 0.5f + 0.5f * Mathf.Sin(x * 0.0083f - z * 0.0051f + 2f);
            return amp * crest + 9f * m * r2 + 16f * Mathf.Sin(z * 0.0037f + x * 0.0021f) + 9f * Mathf.Sin(x * 0.0071f - z * 0.0017f);
        }

        public static Vector3 Normal(float x, float z)
        {
            const float e = 0.25f;
            return new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;
        }

        public static Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, Height(x, z) + lift, z);
    }
}
