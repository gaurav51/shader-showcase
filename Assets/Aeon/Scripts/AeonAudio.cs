using UnityEngine;

namespace Aeon
{
    /// <summary>The sound of an age, made from noise and sine waves: lava, rain, surf, insects, ice wind, a flute, bells, a pulse, and an empty desert. Painting winds the clock.</summary>
    [RequireComponent(typeof(AudioListener))]
    public class AeonAudio : MonoBehaviour
    {
        [System.NonSerialized] public float age, run; [System.NonSerialized] public bool muted, quiet, all;
        // root and scale of each age, in semitones above A1
        static readonly int[] Root = { 0, 0, 3, 5, 5, 8, 3, 7, 0, 0, 5, 3, 0 };
        static readonly int[] Scale = { 0, 3, 5, 7, 10, 12, 15, 17, 19, 22, 24 };
        struct Ring { public float f, a, decay, bright; public double p; }
        readonly Ring[] _rings = new Ring[16]; int _at; readonly double[] _pad = new double[6]; readonly float[] _freq = new float[6];
        readonly float[][] _line = { new float[4481], new float[5647], new float[6329], new float[7411] }; readonly int[] _head = new int[4]; readonly float[] _damp = new float[4];
        float _t = 8f, _low, _band, _low2, _band2, _drip, _gain, _boom, _run, _note = 1f, _tick, _pulse; double _clock, _boomP; uint _seed = 7; int _rate = 48000; volatile int _bell = -1; volatile bool _hit;

        void Awake() => _rate = AudioSettings.outputSampleRate;
        // Unity also calls OnAudioFilterRead in Edit mode. OnEnable only runs in Play mode, so the scene stays silent until then.
        volatile bool _live;
        void OnEnable() => _live = true;
        void OnDisable() => _live = false;
        public void Bell(int i) => _bell = i;
        public void Boom() => _hit = true;
        float Rand() { _seed = _seed * 1664525 + 1013904223; return _seed / 4294967296f; }
        static float Hz(int semi) => 55f * Mathf.Pow(2f, semi / 12f);
        void Strike(float f, float a, float sec, float bright) { _rings[_at] = new Ring { f = f, a = a, decay = Mathf.Exp(-1f / (sec * _rate)), bright = bright }; _at = (_at + 1) % _rings.Length; }
        static float Near(float t, float a, float b) => AeonWorld.Smooth(a - 0.5f, a + 0.2f, t) * (1f - AeonWorld.Smooth(b - 0.2f, b + 0.5f, t));

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_live) return;
            float dt = 1f / _rate; int n = data.Length / channels; _t += (age - _t) * Mathf.Min(1f, n * dt * 2.5f); int i = Mathf.Clamp((int)(_t + 0.5f), 0, 12), root = Root[i];
            float lava = Near(_t, 0f, 0.9f), rain = Near(_t, 1.3f, 2.1f), surf = Near(_t, 2.2f, 4f) + 0.4f * Near(_t, 6f, 8f), life = Near(_t, 3.3f, 4.6f) + 0.7f * Near(_t, 10.1f, 10.8f) + 0.35f * Near(_t, 6f, 7f), ice = Near(_t, 4.95f, 5.6f) + 0.7f * Near(_t, 11.1f, 13f), bells = Near(_t, 6.7f, 7.6f), city = Near(_t, 7.9f, 9.8f);
            int b = _bell; if (b >= 0) { _bell = -1; for (int k = 0; k < 5; k++) Strike(Hz(24 + Scale[(b + k * 2) % 11]), 0.085f / (1f + k * 0.3f), 3f, 0.4f); }
            if (_hit) { _hit = false; _boom = 1f; _boomP = 0; }
            _note -= n * dt;
            if (_note < 0f)
            {
                _note = city > 0.5f ? 0.22f + 0.22f * (int)(Rand() * 3f) : 0.6f + 2.6f * Rand(); int s = Scale[(int)(Rand() * 10.99f)];
                if (bells > 0.4f && Rand() < 0.45f) Strike(Hz(root + 24 + s), 0.05f, 3.4f, 0.55f); else if (life > 0.3f && Rand() < 0.6f) { float f = 1900f + 1900f * Rand(); Strike(f, 0.010f, 0.05f, 0f); Strike(f * 1.18f, 0.008f, 0.07f, 0f); } else Strike(Hz(root + 36 + s), 0.012f + 0.014f * Rand(), 1.5f, city * 0.3f);
            }
            int[] chord = { 0, 7, 12, 15, 19, 26 };

            for (int s = 0; s < data.Length; s += channels)
            {
                _clock += dt; float noise = Rand() * 2f - 1f, dry = 0f, swell = 0.5f + 0.5f * (float)System.Math.Sin(_clock * 0.8);
                for (int k = 0; k < 6; k++)
                {
                    float f = Hz(root + 12 + chord[k]); _freq[k] = _freq[k] <= 0f ? f : _freq[k] + (f - _freq[k]) * dt * 1.4f; _pad[k] += _freq[k] * (1f + 0.35f * _run * _run * 0.02f) * dt; if (_pad[k] > 1.0) _pad[k] -= 1.0;
                    float x = (float)System.Math.Sin(_pad[k] * 6.283185307); dry += (x + 0.35f * x * x * x) * (0.6f + 0.4f * (float)System.Math.Sin(_clock * (0.11 + 0.04 * k) + k * 2)) * 0.026f / (1f + k * 0.22f);
                }
                // two filtered noises: one low (lava, surf, thunder), one high (rain, wind, insects)
                float cut = 2f * Mathf.Sin(Mathf.PI * (90f + 260f * surf * swell + 60f * lava) * dt); _low += cut * _band; _band += cut * (noise - _low - 0.6f * _band); dry += _low * (0.16f * lava + 0.10f * surf * (0.35f + 0.65f * swell) + 0.10f * rain);
                float cut2 = 2f * Mathf.Sin(Mathf.PI * Mathf.Min((700f + 3200f * rain + 500f * ice * (float)System.Math.Sin(_clock * 0.37) + 3600f * life) * dt, 0.16f)); _low2 += cut2 * _band2; _band2 += cut2 * (noise - _low2 - (ice > 0.3f ? 0.14f : 0.7f) * _band2);
                dry += _band2 * (0.040f * rain + 0.016f * ice + 0.012f * life * (0.5f + 0.5f * Mathf.Sign((float)System.Math.Sin(_clock * 110.0))));
                // a town's heartbeat
                _pulse += dt * 1.9f; if (_pulse > 1f) _pulse -= 1f; dry += city * 0.05f * Mathf.Exp(-_pulse * 14f) * (float)System.Math.Sin(_pulse * 260f * Mathf.Exp(-_pulse * 3f));
                // the clock you are winding
                _run += (run - _run) * dt * 6f; _tick += dt * (2f + 13f * Mathf.Abs(_run)); if (_tick > 1f) _tick -= 1f; dry += Mathf.Abs(_run) * 0.045f * Mathf.Exp(-_tick * 26f) * (float)System.Math.Sin(_tick * (_run > 0f ? 420f : 270f));
                if (_boom > 0.0005f) { _boomP += (28f + 70f * _boom) * dt; dry += _boom * (0.45f * (float)System.Math.Sin(_boomP * 6.283185307) + 0.25f * _low); _boom *= 1f - dt * 0.9f; }
                for (int k = 0; k < _rings.Length; k++)
                {
                    if (_rings[k].a < 1e-5f) continue; _rings[k].p += _rings[k].f * dt; double p = _rings[k].p * 6.283185307; dry += _rings[k].a * (float)(System.Math.Sin(p) + _rings[k].bright * (0.6 * System.Math.Sin(p * 2.756) + 0.3 * System.Math.Sin(p * 5.404))); _rings[k].a *= _rings[k].decay;
                }
                float wet = 0f; for (int k = 0; k < 4; k++) { float[] l = _line[k]; float y = l[_head[k]]; _damp[k] += (y - _damp[k]) * 0.4f; l[_head[k]] = dry * 0.5f + _damp[k] * 0.82f; _head[k] = (_head[k] + 1) % l.Length; wet += y; }
                _gain += ((muted ? 0f : quiet ? 0.2f : 1f) - _gain) * dt * 4f; float mix = dry * 0.85f + wet * 0.19f, wide = _gain * (_damp[0] - _damp[2]) * 0.10f; mix = _gain * mix / (1f + Mathf.Abs(mix));
                for (int c = 0; c < channels; c++) data[s + c] += mix + (c == 0 ? wide : c == 1 ? -wide : 0f);
            }
        }
    }
}
