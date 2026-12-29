using UnityEngine;

namespace Ana
{
    /// <summary>Everything you hear, made from sine waves and noise. Each place along ana has its own chord; crossing between them blends the harmony.</summary>
    [RequireComponent(typeof(AudioListener))]
    public class AnaAudio : MonoBehaviour
    {
        [System.NonSerialized] public float ana, rush; [System.NonSerialized] public int found; [System.NonSerialized] public bool beyond, muted, quiet;

        static readonly float[][] Chords =
        {
            new[] { 110f, 164.81f, 220f, 277.18f, 415.30f },     // dawn: A major 7
            new[] { 123.47f, 185f, 246.94f, 329.63f, 493.88f },  // ice: B suspended
            new[] { 92.50f, 138.59f, 220f, 277.18f, 329.63f },   // night: F sharp minor 7
            new[] { 73.42f, 146.83f, 174.61f, 220f, 329.63f },   // ember: D minor 9
            new[] { 110f, 220f, 329.63f, 493.88f, 739.99f },     // beyond: open fifths
        };
        static readonly float[] Scale = { 440f, 493.88f, 554.37f, 659.26f, 739.99f, 880f, 1108.73f, 1318.51f };

        struct Ring { public float f, a, decay; public double p; }
        readonly Ring[] _bells = new Ring[12]; int _ringAt;
        readonly double[] _phase = new double[25]; readonly float[] _level = new float[5], _target = new float[5];
        readonly float[][] _comb = { new float[4799], new float[5531], new float[6203], new float[7001] }; readonly int[] _at = new int[4]; readonly float[] _damp = new float[4];
        float _low, _band, _rush, _gain, _pluck = 2f; double _lfo; uint _seed = 1; int _rate = 48000;
        volatile int _bell = -1;

        void Awake() => _rate = AudioSettings.outputSampleRate;
        // Unity also calls OnAudioFilterRead in Edit mode. OnEnable only runs in Play mode, so the scene stays silent until then.
        volatile bool _live;
        void OnEnable() => _live = true;
        void OnDisable() => _live = false;
        public void Bell(int i) => _bell = i;

        void Update()
        {
            float[] w = AnaGame.Biomes(ana);
            for (int i = 0; i < 4; i++) _target[i] = beyond ? 0f : w[i];
            _target[4] = beyond ? 1f : 0f;
        }

        void Add(float f, float a, float seconds) { _bells[_ringAt] = new Ring { f = f, a = a, decay = Mathf.Exp(-1f / (seconds * _rate)) }; _ringAt = (_ringAt + 1) % _bells.Length; }
        float Random() { _seed = _seed * 1664525 + 1013904223; return _seed / 4294967296f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_live) return;
            float dt = 1f / _rate;
            int b = _bell; if (b >= 0) { _bell = -1; for (int i = 0; i < 4; i++) Add(Scale[(b + i * 2) % 8] * (i == 3 ? 2f : 1f), 0.10f / (1 + i * 0.4f), 2.6f); }
            _pluck -= data.Length / channels * dt;
            if (_pluck < 0f) { _pluck = 0.5f + 3.2f * Random() / (1f + found * 0.35f); Add(Scale[(int)(Random() * 7.99f)] * (Random() > 0.7f ? 2f : 1f), 0.018f + 0.012f * Random(), 1.6f); }

            for (int s = 0; s < data.Length; s += channels)
            {
                _lfo += dt; float pad = 0f;
                for (int c = 0; c < 5; c++)
                {
                    _level[c] += (_target[c] - _level[c]) * dt * 0.9f;
                    if (_level[c] < 0.002f) continue;
                    for (int n = 0; n < 5; n++)
                    {
                        int k = c * 5 + n;
                        _phase[k] += Chords[c][n] * (1.0 + 0.0016 * System.Math.Sin(_lfo * (0.21 + 0.07 * n) + k)) * dt; if (_phase[k] > 1.0) _phase[k] -= 1.0;
                        float x = (float)System.Math.Sin(_phase[k] * 6.283185307), swell = 0.6f + 0.4f * (float)System.Math.Sin(_lfo * (0.13 + 0.05 * n) + n * 1.9 + c);
                        pad += (x + 0.30f * x * x * x) * swell * _level[c] * 0.040f / (1f + n * 0.25f);
                    }
                }
                float bell = 0f;
                for (int i = 0; i < _bells.Length; i++)
                {
                    if (_bells[i].a < 1e-5f) continue;
                    _bells[i].p += _bells[i].f * dt; double p = _bells[i].p * 6.283185307;
                    bell += _bells[i].a * (float)(System.Math.Sin(p) + 0.35 * System.Math.Sin(p * 2.756) * _bells[i].a * 8.0);
                    _bells[i].a *= _bells[i].decay;
                }
                // stepping along ana sounds like wind through a gap that is not there
                _rush += (Mathf.Min(rush, 1.6f) - _rush) * dt * 5f;
                float noise = Random() * 2f - 1f, cut = 2f * Mathf.Sin(Mathf.PI * Mathf.Min((260f + 900f * _rush) * dt, 0.2f));
                _low += cut * _band; _band += cut * (noise - _low - 0.35f * _band);
                float dry = pad + bell + _band * (0.012f + 0.05f * _rush), wet = 0f;
                for (int i = 0; i < 4; i++)
                {
                    float[] line = _comb[i]; float y = line[_at[i]];
                    _damp[i] += (y - _damp[i]) * 0.35f; line[_at[i]] = dry * 0.5f + _damp[i] * 0.83f; _at[i] = (_at[i] + 1) % line.Length; wet += y;
                }
                _gain += ((muted ? 0f : quiet ? 0.25f : 1f) - _gain) * dt * 4f;
                float mix = dry * 0.8f + wet * 0.20f; mix = _gain * mix / (1f + Mathf.Abs(mix));
                float wide = _gain * (_damp[0] - _damp[2]) * 0.10f;
                for (int c = 0; c < channels; c++) data[s + c] += mix + (c == 0 ? wide : c == 1 ? -wide : 0f);
            }
        }
    }
}
