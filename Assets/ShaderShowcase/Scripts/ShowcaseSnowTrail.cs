using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>
    /// Rolls a snowball around a snowfield and paints where it has been into a small
    /// CPU texture that the Snow shader reads (global _SnowTrailTex / _SnowTrailRect).
    /// The trail slowly fills back in, like fresh snowfall.
    /// </summary>
    public class ShowcaseSnowTrail : MonoBehaviour
    {
        static readonly int TexId = Shader.PropertyToID("_SnowTrailTex");
        static readonly int RectId = Shader.PropertyToID("_SnowTrailRect");

        public Transform snowball;
        public float areaSize = 3.4f;
        public int resolution = 128;
        public float pathRadius = 1.05f;
        public float speed = 0.45f;
        public float ballRadius = 0.18f;
        public float brushRadius = 0.2f;
        public float refillPerSecond = 0.05f;

        Texture2D _tex;
        float[] _values;
        Color32[] _pixels;
        Vector3 _lastBallPos;

        void OnEnable()
        {
            _tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "SnowTrail"
            };
            _values = new float[resolution * resolution];
            _pixels = new Color32[resolution * resolution];
            Upload();
            if (snowball != null) _lastBallPos = snowball.position;
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(RectId, Vector4.zero);
            if (_tex != null) Destroy(_tex);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (snowball != null)
            {
                // Wandering path: two blended circles so the trail criss-crosses.
                float t = Time.time * speed;
                Vector3 offset = new Vector3(Mathf.Sin(t) + 0.35f * Mathf.Sin(t * 2.7f), 0f, Mathf.Cos(t * 0.8f) + 0.3f * Mathf.Cos(t * 2.1f)) * pathRadius * 0.75f;
                Vector3 pos = transform.position + offset + Vector3.up * ballRadius;
                snowball.position = pos;

                // Roll it.
                Vector3 delta = pos - _lastBallPos;
                delta.y = 0f;
                if (delta.sqrMagnitude > 1e-8f)
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, delta.normalized);
                    snowball.Rotate(axis, delta.magnitude / ballRadius * Mathf.Rad2Deg, Space.World);
                }
                _lastBallPos = pos;
                Stamp(pos);
            }

            // Refill.
            float refill = refillPerSecond * dt;
            for (int i = 0; i < _values.Length; i++)
                if (_values[i] > 0f) _values[i] = Mathf.Max(0f, _values[i] - refill);

            Upload();
        }

        void Stamp(Vector3 worldPos)
        {
            Vector3 local = worldPos - transform.position;
            float u = local.x / areaSize + 0.5f;
            float v = local.z / areaSize + 0.5f;
            float rPix = brushRadius / areaSize * resolution;
            int cx = Mathf.RoundToInt(u * resolution);
            int cy = Mathf.RoundToInt(v * resolution);
            int r = Mathf.CeilToInt(rPix) + 1;
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || y < 0 || x >= resolution || y >= resolution) continue;
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rPix;
                float strength = Mathf.Clamp01(1f - d * d);
                int idx = y * resolution + x;
                _values[idx] = Mathf.Max(_values[idx], strength);
            }
        }

        void Upload()
        {
            for (int i = 0; i < _values.Length; i++)
            {
                byte b = (byte)(_values[i] * 255f);
                _pixels[i] = new Color32(b, b, b, 255);
            }
            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
            Shader.SetGlobalTexture(TexId, _tex);
            Vector3 p = transform.position;
            Shader.SetGlobalVector(RectId, new Vector4(p.x, p.z, areaSize, 1f));
        }
    }
}
