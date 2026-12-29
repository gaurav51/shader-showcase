using UnityEngine;

namespace Entropy
{
    /// <summary>
    /// Two synthesised sounds. Every block that lands plays a pluck whose pitch climbs a pentatonic scale as
    /// the shape fills in, so each assembly is a rising arpeggio. Impacts play a sub-bass boom.
    /// </summary>
    public class EntropyAudio : MonoBehaviour
    {
        const int Rate = 44100;
        static readonly int[] Pentatonic = { 0, 2, 4, 7, 9 };

        readonly AudioSource[] _voices = new AudioSource[12];
        AudioClip _tick, _boom;
        int _next;
        float _lastTick;

        void Awake()
        {
            _tick = Make("Tick", 0.7f, t => 0.5f * Mathf.Exp(-t * 9f) * (Mathf.Sin(t * 330f * 2f * Mathf.PI) + 0.35f * Mathf.Exp(-t * 14f) * Mathf.Sin(t * 990f * 2f * Mathf.PI)));
            var rnd = new System.Random(1);
            float low = 0f;
            _boom = Make("Boom", 2.2f, t =>
            {
                low += ((float)rnd.NextDouble() * 2f - 1f - low) * (0.02f + 0.25f * Mathf.Exp(-t * 7f));    // noise that darkens
                float phase = 2f * Mathf.PI * (38f * t + 6f * (1f - Mathf.Exp(-t * 14f)));                  // 120 Hz falling to 38 Hz
                return 0.75f * Mathf.Exp(-t * 2.4f) * Mathf.Sin(phase) + 0.9f * low * Mathf.Exp(-t * 2.8f);
            });
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
            }
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(wave(t) * Mathf.Min(1f, t * 500f) * Mathf.Min(1f, (seconds - t) * 20f), -1f, 1f);   // no clicks at the ends
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Tick(float progress)
        {
            if (Time.unscaledTime - _lastTick < 0.055f) return;     // hundreds land per second; play a few
            _lastTick = Time.unscaledTime;
            int note = Mathf.FloorToInt(Mathf.Clamp01(progress) * 14f);
            Voice(_tick, 0.22f, Mathf.Pow(2f, (note / 5 * 12 + Pentatonic[note % 5]) / 12f));
        }

        public void Boom(float power, float pitch) => Voice(_boom, power, pitch);

        void Voice(AudioClip clip, float volume, float pitch)
        {
            var v = _voices[_next++ % _voices.Length];
            v.clip = clip;
            v.volume = volume;
            v.pitch = pitch;
            v.Play();
        }
    }
}
