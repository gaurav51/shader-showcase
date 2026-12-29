using System;
using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Integrates four strange attractors (RK4) into one float texture for the BeyondAttractor shader:
    /// one unbroken orbit each, centred and scaled to fit the unit sphere, with speed (0..1) in w.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshRenderer))]
    public class VfxAttractorField : MonoBehaviour
    {
        // Must match the defines in BeyondAttractor.shader.
        const int Width = 2048, Rows = 64, Samples = Width * Rows;

        // Take care when changing constants: nearby values (Halvorsen 1.89, Thomas 0.19) settle into a plain loop.
        static readonly (Func<Vector3, Vector3> flow, float dt, Vector3 start)[] Systems =
        {
            // Aizawa
            (p => new Vector3((p.z - 0.7f) * p.x - 3.5f * p.y,
                              3.5f * p.x + (p.z - 0.7f) * p.y,
                              0.6f + 0.95f * p.z - p.z * p.z * p.z / 3f - (p.x * p.x + p.y * p.y) * (1f + 0.25f * p.z) + 0.1f * p.z * p.x * p.x * p.x),
             0.012f, new Vector3(0.1f, 0f, 0f)),
            // Halvorsen
            (p => new Vector3(-1.4f * p.x - 4f * p.y - 4f * p.z - p.y * p.y,
                              -1.4f * p.y - 4f * p.z - 4f * p.x - p.z * p.z,
                              -1.4f * p.z - 4f * p.x - 4f * p.y - p.x * p.x),
             0.004f, new Vector3(-1.48f, -1.51f, 2.04f)),
            // Lorenz
            (p => new Vector3(10f * (p.y - p.x), p.x * (28f - p.z) - p.y, p.x * p.y - 8f / 3f * p.z),
             0.004f, new Vector3(1f, 1f, 20f)),
            // Thomas
            (p => new Vector3(Mathf.Sin(p.y) - 0.18f * p.x, Mathf.Sin(p.z) - 0.18f * p.y, Mathf.Sin(p.x) - 0.18f * p.z),
             0.09f, new Vector3(1.1f, 1.1f, -0.01f)),
        };

        Texture2D _orbits;

        void OnEnable()
        {
            var data = new Vector4[Samples * Systems.Length];
            for (int s = 0; s < Systems.Length; s++)
                Integrate(Systems[s], data, s * Samples);
            _orbits = new Texture2D(Width, Rows * Systems.Length, TextureFormat.RGBAFloat, false, true) { name = "Orbits", hideFlags = HideFlags.HideAndDontSave };
            _orbits.SetPixelData(data, 0);
            _orbits.Apply(false, true);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_Orbits", _orbits);
            GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        void OnDisable()
        {
            GetComponent<MeshRenderer>().SetPropertyBlock(null);
            if (Application.isPlaying) Destroy(_orbits);
            else DestroyImmediate(_orbits);
        }

        static void Integrate((Func<Vector3, Vector3> flow, float dt, Vector3 start) sys, Vector4[] data, int offset)
        {
            Vector3 p = sys.start, min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = -4000; i < Samples; i++)       // the first steps settle onto the attractor
            {
                Vector3 k1 = sys.flow(p), k2 = sys.flow(p + k1 * (sys.dt * 0.5f));
                Vector3 k3 = sys.flow(p + k2 * (sys.dt * 0.5f)), k4 = sys.flow(p + k3 * sys.dt);
                p += (k1 + 2f * k2 + 2f * k3 + k4) * (sys.dt / 6f);
                if (i < 0) continue;
                // Unity is y-up; these systems are written z-up.
                var q = new Vector3(p.x, p.z, p.y);
                data[offset + i] = q;
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
            Vector4 centre = (min + max) * 0.5f;
            float scale = 0f;
            for (int i = 0; i < Samples; i++)
                scale = Mathf.Max(scale, (data[offset + i] - centre).magnitude);
            for (int i = 0; i < Samples; i++)
                data[offset + i] = (data[offset + i] - centre) / scale;

            float fastest = 0f;
            for (int i = 0; i < Samples; i++)
            {
                Vector3 here = data[offset + i], next = data[offset + Mathf.Min(i + 1, Samples - 1)];
                data[offset + i].w = (next - here).magnitude;
                fastest = Mathf.Max(fastest, data[offset + i].w);
            }
            for (int i = 0; i < Samples; i++)
                data[offset + i].w /= fastest;
        }
    }
}
