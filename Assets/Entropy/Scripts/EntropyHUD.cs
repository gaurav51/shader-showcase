using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Entropy
{
    /// <summary>Act title, plus a bar that shows who owns the blocks right now: the tweens or the physics.</summary>
    public class EntropyHUD : MonoBehaviour
    {
        public EntropyShow show;
        public Canvas canvas;
        public Text title, line, tween, physics;
        public RectTransform bar;   // the tween share; the track behind it is physics

        float _share;
        int _act = -1;
        float _age;

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) canvas.enabled = !canvas.enabled;
#else
            if (Input.GetKeyDown(KeyCode.H)) canvas.enabled = !canvas.enabled;
#endif
            float dt = Tween.RealDelta;
            if (_act != show.ActIndex)
            {
                _act = show.ActIndex;
                _age = 0f;
                title.text = show.Title;
                line.text = show.Line;
            }
            _age += dt;
            float e = Tween.OutCubic(Mathf.Clamp01(_age / 0.9f));
            title.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(20f, 72f, e), title.rectTransform.anchoredPosition.y);
            Fade(title, e);
            Fade(line, Mathf.Clamp01(_age - 0.5f) * 0.9f);

            int n = EntropyShapes.Count;
            _share = Mathf.Lerp(_share, show.Tweened / (float)n, 1f - Mathf.Exp(-dt * 12f));
            bar.anchorMax = new Vector2(_share, 1f);
            tween.text = "TWEEN  " + show.Tweened;
            physics.text = (n - show.Tweened) + "  PHYSICS";
        }

        static void Fade(Text t, float a)
        {
            var c = t.color;
            c.a = a;
            t.color = c;
        }
    }
}
