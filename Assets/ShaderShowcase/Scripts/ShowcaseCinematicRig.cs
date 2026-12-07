using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShaderShowcase
{
    /// <summary>
    /// Sits on the cinematic camera. The Timeline's shot track drives its transform and
    /// fills in the overlay state; OnGUI draws letterbox bars, title cards and fades.
    /// </summary>
    [ExecuteAlways]
    public class ShowcaseCinematicRig : MonoBehaviour
    {
        public bool letterbox = true;
        [Range(1.5f, 2.6f)] public float aspect = 2.35f;

        [NonSerialized] public string title = "";
        [NonSerialized] public string subtitle = "";
        [NonSerialized] public string counter = "";
        [NonSerialized] public int style;          // 0 = lower third, 1 = big centred card
        [NonSerialized] public float textAlpha;
        [NonSerialized] public float blackAlpha;
        [NonSerialized] public Color accent = new Color(0.45f, 0.85f, 1f);

        static Texture2D _white;
        GUIStyle _big, _bigSub, _title, _sub, _counter;
        float _styleScale = -1f;

        void EnsureStyles(float scale)
        {
            if (_white == null)
            {
                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }
            if (Mathf.Approximately(scale, _styleScale) && _title != null) return;
            _styleScale = scale;
            int S(float px) => Mathf.Max(8, Mathf.RoundToInt(px * scale));
            _big = new GUIStyle { fontSize = S(92), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bigSub = new GUIStyle { fontSize = S(28), fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter };
            _title = new GUIStyle { fontSize = S(52), fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerLeft };
            _sub = new GUIStyle { fontSize = S(22), alignment = TextAnchor.UpperLeft, wordWrap = true };
            _counter = new GUIStyle { fontSize = S(20), fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerLeft };
        }

        static void Label(Rect r, string text, GUIStyle style, Color c, float shadow)
        {
            style.normal.textColor = new Color(0, 0, 0, c.a * 0.6f);
            GUI.Label(new Rect(r.x + shadow, r.y + shadow, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }

        void OnGUI()
        {
            float w = Screen.width, h = Screen.height;
            float scale = h / 1080f;
            EnsureStyles(scale);
            var prev = GUI.color;

            float bar = 0f;
            if (letterbox)
            {
                bar = Mathf.Max(0f, (h - w / aspect) * 0.5f);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(0, 0, w, bar), _white);
                GUI.DrawTexture(new Rect(0, h - bar, w, bar), _white);
            }

            float a = Mathf.Clamp01(textAlpha);
            if (a > 0.001f && !string.IsNullOrEmpty(title))
            {
                GUI.color = Color.white;
                if (style == 1)
                {
                    // Big centred card with an accent rule.
                    float y = h * 0.5f;
                    float slide = (1f - a) * 30f * scale;
                    Label(new Rect(0, y - 120 * scale + slide, w, 120 * scale), title, _big, new Color(1, 1, 1, a), 3 * scale);
                    GUI.color = new Color(accent.r, accent.g, accent.b, a);
                    float lw = 420 * scale * a;
                    GUI.DrawTexture(new Rect((w - lw) * 0.5f, y + 8 * scale, lw, 3 * scale), _white);
                    GUI.color = Color.white;
                    Label(new Rect(0, y + 22 * scale - slide, w, 60 * scale), subtitle, _bigSub, new Color(0.85f, 0.9f, 1f, a), 2 * scale);
                }
                else
                {
                    // Lower third that slides in from the left.
                    float left = 90 * scale - (1f - a) * 60 * scale;
                    float baseY = h - bar - 70 * scale;
                    GUI.color = new Color(accent.r, accent.g, accent.b, a);
                    GUI.DrawTexture(new Rect(left - 22 * scale, baseY - 118 * scale, 5 * scale, 150 * scale), _white);
                    GUI.color = Color.white;
                    Label(new Rect(left, baseY - 150 * scale, w, 34 * scale), counter, _counter, new Color(accent.r, accent.g, accent.b, a), 2 * scale);
                    Label(new Rect(left, baseY - 112 * scale, w, 70 * scale), title, _title, new Color(1, 1, 1, a), 3 * scale);
                    Label(new Rect(left, baseY - 36 * scale, Mathf.Min(w - left - 60 * scale, 1100 * scale), 70 * scale), subtitle, _sub, new Color(0.82f, 0.88f, 1f, a * 0.95f), 2 * scale);
                }
            }

            if (blackAlpha > 0.001f)
            {
                GUI.color = new Color(0, 0, 0, Mathf.Clamp01(blackAlpha));
                GUI.DrawTexture(new Rect(0, 0, w, h), _white);
            }
            GUI.color = prev;
        }
    }
}
