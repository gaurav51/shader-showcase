using UnityEngine;

namespace Vertigo
{
    /// <summary>All sound is synthesised at start: one-shots for the moves, and wind and scrape loops that follow speed.</summary>
    public class VertigoAudio : MonoBehaviour
    {
        const int Rate = 44100;
        static readonly int[] Pentatonic = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24, 26, 28 };

        readonly AudioSource[] _voices = new AudioSource[14];
        AudioSource _wind, _scrape;
        AudioClip _step, _thud, _jump, _whoosh, _hook, _glass, _bell, _clank;
        int _next;

        void Awake()
        {
            const float tau = Mathf.PI * 2f;
            var rnd = new System.Random(3);
            float Noise() => (float)rnd.NextDouble() * 2f - 1f;
            float low = 0f, band = 0f;
            _step = Make("Step", 0.12f, t => { low += (Noise() - low) * 0.22f; return low * 1.5f * Mathf.Exp(-t * 45f) + 0.5f * Mathf.Sin(tau * 95f * t) * Mathf.Exp(-t * 38f); });
            low = 0f;
            _thud = Make("Thud", 0.6f, t => { low += (Noise() - low) * (0.05f + 0.2f * Mathf.Exp(-t * 30f)); return low * 1.3f * Mathf.Exp(-t * 11f) + 0.85f * Mathf.Sin(tau * (52f * t + 2.2f * (1f - Mathf.Exp(-t * 26f)))) * Mathf.Exp(-t * 9f); });
            low = 0f;
            _jump = Make("Jump", 0.28f, t => { low += (Noise() - low) * 0.3f; return 0.35f * Mathf.Sin(tau * (210f * t + 420f * t * t)) * Mathf.Exp(-t * 13f) + low * 0.5f * Mathf.Exp(-t * 18f); });
            low = band = 0f;
            _whoosh = Make("Whoosh", 0.45f, t =>
            {
                float cut = 0.05f + 0.35f * Mathf.Exp(-Mathf.Pow((t - 0.07f) * 11f, 2f));       // the filter opens and shuts
                low += (Noise() - low) * cut; band += (low - band) * 0.04f;
                return (low - band) * 1.7f * Mathf.Sin(Mathf.Clamp01(t / 0.45f) * Mathf.PI);
            });
            _hook = Make("Hook", 0.5f, t => (0.4f * Mathf.Sin(tau * 880f * t + 3f * Mathf.Sin(tau * 1320f * t) * Mathf.Exp(-t * 20f)) + 0.2f * Mathf.Sin(tau * 1760f * t)) * Mathf.Exp(-t * 11f));
            _clank = Make("Clank", 0.7f, t => 0.3f * (Mathf.Sin(tau * 410f * t) + 0.7f * Mathf.Sin(tau * 1127f * t) + 0.5f * Mathf.Sin(tau * 2290f * t)) * Mathf.Exp(-t * 8f) + Noise() * 0.4f * Mathf.Exp(-t * 60f));
            var ting = new float[18];
            for (int i = 0; i < ting.Length; i++) ting[i] = 1800f + 5200f * (float)rnd.NextDouble();
            _glass = Make("Glass", 1.1f, t =>
            {
                float s = Noise() * 0.7f * Mathf.Exp(-t * 26f);
                for (int i = 0; i < ting.Length; i++) { float a = t - i * 0.016f; if (a > 0f) s += 0.16f * Mathf.Sin(tau * ting[i] * a) * Mathf.Exp(-a * (9f + i)); }
                return s;
            });
            _bell = Make("Bell", 1.6f, t => 0.34f * (Mathf.Sin(tau * 523.25f * t) * Mathf.Exp(-t * 3f) + 0.4f * Mathf.Sin(tau * 1569.75f * t) * Mathf.Exp(-t * 7f)));
            for (int i = 0; i < _voices.Length; i++) _voices[i] = Source();
            _wind = Loop(0.02f, 0.004f);
            _scrape = Loop(0.5f, 0.12f);

            AudioSource Loop(float fast, float slow)
            {
                float a = 0f, b = 0f;
                var data = new float[Rate * 3];
                for (int i = 0; i < data.Length; i++) { a += (Noise() - a) * fast; b += (a - b) * slow; data[i] = (a - b) * (fast < 0.1f ? 6f : 0.7f); }
                const int fade = Rate / 4;      // blend the tail into the head so the loop has no seam
                for (int i = 0; i < fade; i++) { float k = i / (float)fade; data[i] = data[i] * k + data[data.Length - fade + i] * (1f - k); }
                var clip = AudioClip.Create("Loop", data.Length - fade, 1, Rate, false);
                clip.SetData(data[..(data.Length - fade)], 0);
                var s = Source();
                s.clip = clip; s.loop = true; s.volume = 0f;
                s.Play();
                return s;
            }
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            return s;
        }

        static AudioClip Make(string name, float seconds, System.Func<float, float> wave)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(wave(t) * Mathf.Min(1f, t * 700f) * Mathf.Min(1f, (seconds - t) * 25f), -1f, 1f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Step(float k) => Voice(_step, 0.12f + 0.2f * k, Random.Range(0.88f, 1.12f));
        public void Jump(float pitch) => Voice(_jump, 0.32f, pitch * Random.Range(0.97f, 1.03f));
        public void Land(float k) => Voice(_thud, 0.18f + 0.6f * k, 1.25f - 0.4f * k);
        public void Whoosh(float volume = 0.7f, float pitch = 1f) => Voice(_whoosh, volume, pitch);
        public void Hook() => Voice(_hook, 0.3f, 1f);
        public void Clank() => Voice(_clank, 0.35f, Random.Range(0.95f, 1.05f));
        public void Shatter() => Voice(_glass, 0.6f, Random.Range(0.92f, 1.05f));
        public void Chime(int degree) => Voice(_bell, 0.5f, Mathf.Pow(2f, Pentatonic[Mathf.Clamp(degree, 0, Pentatonic.Length - 1)] / 12f));

        public void Wind(float wind, float scrape, bool rail)
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime * 6f);
            _wind.volume = Mathf.Lerp(_wind.volume, 0.05f + 0.5f * wind * wind, k);
            _wind.pitch = 0.8f + 0.7f * wind;
            _scrape.volume = Mathf.Lerp(_scrape.volume, rail ? 0.22f : 0.28f * scrape, k * 2f);
            _scrape.pitch = rail ? 2.1f : 0.7f + 0.5f * scrape;
        }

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
