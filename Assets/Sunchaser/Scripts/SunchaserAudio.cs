using UnityEngine;

namespace Sunchaser
{
    /// <summary>
    /// All sound is synthesised: a pad that opens with the light, an arpeggio and pulse that arrive with speed,
    /// wind, sand hiss, bells for events and the elder's song. Sits beside the AudioListener.
    /// </summary>
    public class SunchaserAudio : MonoBehaviour
    {
        // Written by the game, read by the audio thread. Plain floats: a stale value for one buffer is harmless.
        [System.NonSerialized] public float speed01, light01 = 0.8f, ground01, air01;
        [System.NonSerialized] public int key;
        [System.NonSerialized] public bool muted;

        static readonly int[] Scale = { 0, 2, 4, 7, 9 };
        static readonly int[] KeyRoot = { 0, 3, -2, 5 };
        static readonly int[,] Chords = { { 0, 7, 14, 16 }, { -3, 4, 12, 19 }, { 5, 12, 16, 21 }, { -5, 7, 11, 14 } };

        struct Voice { public float freq, phase, amp, decay, pan, bright; }
        readonly Voice[] _voices = new Voice[24];
        struct Note { public int degree; public float amp, decay, bright; }
        readonly Note[] _queue = new Note[32];
        volatile int _head, _tail;
        volatile bool _elderCue;

        float _rate, _master, _speed, _light, _ground, _air;
        readonly float[] _padPhase = new float[8], _padFreq = new float[4];
        float _lpL, _lpR, _windL, _windR, _wind2L, _wind2R, _hiss, _kickPhase, _kickEnv, _lfo, _elderT = 99f, _elderPhase, _subPhase;
        double _beat;
        int _step = -1, _nextVoice, _arpWalk;
        float[] _delayL, _delayR;
        int _delayPos, _delayLenL, _delayLenR;
        uint _seed = 1234567;

        void Awake()
        {
            _rate = AudioSettings.outputSampleRate;
            _delayLenL = (int)(_rate * 0.469f); _delayLenR = (int)(_rate * 0.3125f);
            _delayL = new float[_delayLenL]; _delayR = new float[_delayLenR];
        }

        /// <summary>Queue a bell on the pentatonic scale of the current key.</summary>
        public void Bell(int degree, float amp = 0.3f, float decay = 1.6f, float bright = 0.5f)
        {
            int next = (_head + 1) % _queue.Length;
            if (next == _tail) return;
            _queue[_head] = new Note { degree = degree, amp = amp, decay = decay, bright = bright };
            _head = next;
        }

        public void ElderSong() => _elderCue = true;

        float Noise() { _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5; return _seed * (2f / 4294967296f) - 1f; }
        static float Hz(float semis) => 146.83f * Mathf.Pow(2f, semis / 12f);

        void Play(int degree, float amp, float decay, float bright, float pan)
        {
            int oct = Mathf.FloorToInt(degree / 5f);
            float f = Hz(KeyRoot[key & 3] + Scale[degree - oct * 5] + 12 * oct + 12);
            _voices[_nextVoice] = new Voice { freq = f, amp = amp, decay = Mathf.Exp(-1f / (decay * _rate)), pan = pan, bright = bright };
            _nextVoice = (_nextVoice + 1) % _voices.Length;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (_delayL == null || channels < 2) return;
            while (_tail != _head)
            {
                Note n = _queue[_tail];
                Play(n.degree, n.amp, n.decay, n.bright, Noise() * 0.5f);
                _tail = (_tail + 1) % _queue.Length;
            }
            if (_elderCue) { _elderCue = false; _elderT = 0f; }

            float dt = 1f / _rate;
            const float tau = Mathf.PI * 2f;
            for (int i = 0; i < data.Length; i += channels)
            {
                _speed += (speed01 - _speed) * dt * 2f;
                _light += (light01 - _light) * dt * 1.5f;
                _ground += (ground01 - _ground) * dt * 14f;
                _air += (air01 - _air) * dt * 5f;
                _master += ((muted ? 0f : 1f) - _master) * dt * 3f;

                _beat += dt * 96.0 / 60.0;
                int step = (int)(_beat * 4.0);
                if (step != _step)
                {
                    _step = step;
                    int bar = step / 32 % 4;
                    for (int c = 0; c < 4; c++) _padFreq[c] = Hz(KeyRoot[key & 3] + Chords[bar, c] - 12);
                    if (step % 2 == 0 && _speed > 0.18f)
                    {
                        _arpWalk += step % 8 == 0 ? -3 : 1 + (int)((Noise() + 1f) * 1.1f);
                        _arpWalk = (_arpWalk % 11 + 11) % 11;
                        Play(_arpWalk, 0.045f + 0.10f * Mathf.Clamp01(_speed - 0.15f), 0.35f, 0.25f + _speed * 0.4f, Mathf.Sin(step * 0.7f) * 0.7f);
                    }
                    if (step % 4 == 0 && _speed > 0.5f) { _kickEnv = Mathf.Clamp01((_speed - 0.45f) * 2.2f); _kickPhase = 0f; }
                }

                // Pad: detuned soft saws through a lowpass that follows the light.
                float pl = 0f, pr = 0f;
                for (int v = 0; v < 8; v++)
                {
                    float f = _padFreq[v & 3] * (v < 4 ? 0.9975f : 1.0027f);
                    float p = _padPhase[v] + f * dt; p -= Mathf.Floor(p); _padPhase[v] = p;
                    float saw = p * 2f - 1f; saw -= saw * saw * saw;
                    if (v < 4) pl += saw; else pr += saw;
                }
                _lfo += dt * 0.11f;
                float cut = Mathf.Clamp01((180f + 1500f * _light * _light + 900f * _speed + 120f * Mathf.Sin(_lfo * tau)) * tau * dt);
                _lpL += (pl - _lpL) * cut; _lpR += (pr - _lpR) * cut;
                float l = _lpL * 0.13f, r = _lpR * 0.13f;

                _subPhase += _padFreq[0] * 0.5f * dt; _subPhase -= Mathf.Floor(_subPhase);
                float sub = Mathf.Sin(_subPhase * tau) * 0.11f;
                l += sub; r += sub;

                // Bells.
                float bl = 0f, br = 0f;
                for (int v = 0; v < _voices.Length; v++)
                {
                    ref Voice b = ref _voices[v];
                    if (b.amp < 0.0004f) continue;
                    b.phase += b.freq * dt; if (b.phase > 64f) b.phase -= 64f;
                    float s = (Mathf.Sin(b.phase * tau) + b.bright * 0.4f * Mathf.Sin(b.phase * tau * 3f) * b.amp * 3f) * b.amp;
                    b.amp *= b.decay;
                    bl += s * (1f - b.pan) * 0.5f; br += s * (1f + b.pan) * 0.5f;
                }

                // The elder: a long falling whale-like call.
                if (_elderT < 7f)
                {
                    _elderT += dt;
                    float f = Mathf.Lerp(196f, 98f, Mathf.SmoothStep(0f, 1f, _elderT / 5f)) * (1f + 0.012f * Mathf.Sin(_elderT * 27f));
                    _elderPhase += f * dt; if (_elderPhase > 64f) _elderPhase -= 64f;
                    float e = Mathf.Sin(Mathf.PI * Mathf.Clamp01(_elderT / 6.5f)); e *= e * 0.2f;
                    float s = (Mathf.Sin(_elderPhase * tau) + 0.4f * Mathf.Sin(_elderPhase * tau * 2f) + 0.2f * Mathf.Sin(_elderPhase * tau * 3.01f)) * e;
                    bl += s; br += s;
                }

                float dl = _delayL[_delayPos % _delayLenL], dr = _delayR[_delayPos % _delayLenR];
                _delayL[_delayPos % _delayLenL] = bl * 0.55f + dr * 0.47f;
                _delayR[_delayPos % _delayLenR] = br * 0.55f + dl * 0.47f;
                if (++_delayPos >= _delayLenL * _delayLenR) _delayPos = 0;
                l += bl + dl * 0.8f; r += br + dr * 0.8f;

                if (_kickEnv > 0.001f)
                {
                    _kickPhase += (46f + 90f * _kickEnv * _kickEnv) * dt;
                    float k = Mathf.Sin(_kickPhase * tau) * _kickEnv * 0.30f;
                    _kickEnv *= 1f - 9f * dt;
                    l += k; r += k;
                }

                // Wind and sand.
                float w = 0.02f + 0.05f * _speed + 0.05f * _air;
                _windL += (Noise() - _windL) * w; _windR += (Noise() - _windR) * w;
                _wind2L += (_windL - _wind2L) * 0.02f; _wind2R += (_windR - _wind2R) * 0.02f;
                float wa = 0.10f + 0.5f * _speed + 0.35f * _air * _speed;
                l += (_windL - _wind2L) * wa; r += (_windR - _wind2R) * wa;
                float nz = Noise(); _hiss += (nz - _hiss) * 0.35f;
                float hs = (nz - _hiss) * _ground * (0.012f + 0.05f * _speed);
                l += hs; r += hs;

                l *= _master * 0.85f; r *= _master * 0.85f;
                data[i] += l / (1f + Mathf.Abs(l) * 0.6f);
                data[i + 1] += r / (1f + Mathf.Abs(r) * 0.6f);
            }
        }
    }
}
