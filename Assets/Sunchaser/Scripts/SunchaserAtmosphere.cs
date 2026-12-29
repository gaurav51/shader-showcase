using UnityEngine;

namespace Sunchaser
{
    /// <summary>Turns "how much light is left" into sun position and every colour in the world.</summary>
    public class SunchaserAtmosphere
    {
        struct Mood { public Color zenith, horizon, glow, lit, shade, sun; }

        static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c.linear; }

        static Mood M(string zenith, string horizon, string glow, string lit, string shade, string sun) =>
            new Mood { zenith = C(zenith), horizon = C(horizon), glow = C(glow), lit = C(lit), shade = C(shade), sun = C(sun) };

        // Each sun gate moves on to the next pair: { high sun, low sun }.
        static readonly Mood[,] Moods =
        {
            { M("2E7C9E", "F2CF98", "FFB45E", "F2AE62", "9A5648", "FFE3A8"), M("2B2F63", "E8704A", "FF5A2A", "EE7440", "5E2C4B", "FF9A50") },
            { M("5468B0", "F6BDBC", "FF9282", "F0A09A", "86507E", "FFD9C4"), M("2A1F5C", "D95680", "FF3E5E", "DC567A", "462462", "FF8580") },
            { M("1F6F78", "D6E2A8", "F0D868", "C9CC80", "44766E", "FFF2B0"), M("12324F", "CC9640", "FF962E", "C4943E", "234858", "FFC25A") },
            { M("3B4FA8", "DCCBEA", "F2B4F8", "DACCE2", "6A68A8", "FFEAF8"), M("1A1550", "9A5CCB", "FF66AA", "B284CC", "342A70", "FFA0C8") },
        };
        static readonly Mood Night = M("060B22", "1B2C58", "2C4684", "3A5488", "141F42", "7090D0");

        public Vector3 sunDir = Vector3.forward;
        public float theme;      // eased toward the current gate count
        public float aurora;

        static Mood Mix(in Mood a, in Mood b, float t) => new Mood
        {
            zenith = Color.Lerp(a.zenith, b.zenith, t), horizon = Color.Lerp(a.horizon, b.horizon, t), glow = Color.Lerp(a.glow, b.glow, t),
            lit = Color.Lerp(a.lit, b.lit, t), shade = Color.Lerp(a.shade, b.shade, t), sun = Color.Lerp(a.sun, b.sun, t),
        };

        public void Apply(float light)
        {
            int n = Moods.GetLength(0), t0 = Mathf.FloorToInt(theme) % n, t1 = (t0 + 1) % n;
            float f = Mathf.SmoothStep(0f, 1f, theme - Mathf.Floor(theme));
            Mood high = Mix(Moods[t0, 0], Moods[t1, 0], f), low = Mix(Moods[t0, 1], Moods[t1, 1], f);
            float night = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.22f, light));
            Mood m = Mix(Mix(low, high, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.95f, light))), Night, night);

            float elevation = Mathf.Lerp(-7f, 15f, Mathf.Pow(Mathf.Clamp01(light), 0.8f)) * Mathf.Deg2Rad;
            const float azimuth = 11f * Mathf.Deg2Rad;
            sunDir = new Vector3(Mathf.Sin(azimuth) * Mathf.Cos(elevation), Mathf.Sin(elevation), Mathf.Cos(azimuth) * Mathf.Cos(elevation));

            Shader.SetGlobalVector("_ScSunDir", sunDir);
            Shader.SetGlobalVector("_ScSunCol", m.sun * (1f - night * 0.9f));
            Shader.SetGlobalVector("_ScZenith", m.zenith);
            Shader.SetGlobalVector("_ScHorizon", m.horizon);
            Shader.SetGlobalVector("_ScGlow", m.glow);
            Shader.SetGlobalVector("_ScLit", m.lit);
            Shader.SetGlobalVector("_ScShade", m.shade);
            Shader.SetGlobalVector("_ScLife", C("38E8F0"));
            Shader.SetGlobalFloat("_ScNight", night);
            Shader.SetGlobalFloat("_ScAurora", aurora);
        }
    }
}
