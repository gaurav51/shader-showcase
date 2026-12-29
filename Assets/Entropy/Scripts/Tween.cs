using System;
using System.Collections;
using UnityEngine;

namespace Entropy
{
    /// <summary>Easing curves (0..1 in, 0..1 out; Back and Elastic overshoot) and a coroutine that runs one.</summary>
    public static class Tween
    {
        /// <summary>Frame time without slow motion. Unlike unscaledDeltaTime it stays exact while recording.</summary>
        public static float RealDelta => Time.timeScale > 0f ? Time.deltaTime / Time.timeScale : 0f;

        public static float Linear(float x) => x;
        public static float InQuad(float x) => x * x;
        public static float InCubic(float x) => x * x * x;
        public static float OutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);
        public static float InOutCubic(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(2f - 2f * x, 3f) * 0.5f;
        public static float OutBack(float x) { x -= 1f; return 1f + x * x * (2.7f * x + 1.7f); }
        public static float InOutBack(float x)
        {
            const float s = 1.9f;
            x *= 2f;
            if (x < 1f) return 0.5f * x * x * ((s + 1f) * x - s);
            x -= 2f;
            return 0.5f * (x * x * ((s + 1f) * x + s) + 2f);
        }
        public static float OutElastic(float x) =>
            x <= 0f ? 0f : x >= 1f ? 1f : Mathf.Pow(2f, -10f * x) * Mathf.Sin((x * 10f - 0.75f) * Mathf.PI * 2f / 3f) + 1f;

        /// <summary>Drives <paramref name="set"/> from a to b over real seconds, whatever the time scale is.</summary>
        public static IEnumerator Run(float a, float b, float seconds, Func<float, float> ease, Action<float> set)
        {
            for (float t = 0f; t < seconds; t += RealDelta)
            {
                set(Mathf.LerpUnclamped(a, b, ease(t / seconds)));
                yield return null;
            }
            set(b);
        }
    }
}
