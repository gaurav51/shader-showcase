using UnityEngine;
using UnityEngine.UI;

namespace Sunchaser
{
    /// <summary>Title, controls, run stats, pop-ups and the end card. The sun itself is the health bar, so there is no meter.</summary>
    public class SunchaserHUD : MonoBehaviour
    {
        Font _light, _bold;
        CanvasGroup _title, _run, _end, _hint;
        Text _distance, _flock, _speed, _pop, _endStats, _endBest, _pause;
        float _titleA, _runA, _endA, _hintA;

        public void Build(Camera cam)
        {
            // Falls back through the list; Unity supplies its default font if none is installed.
            _light = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Ultra Light", "AvenirNext-UltraLight", "Avenir Next", "Segoe UI Light", "Helvetica Neue", "Arial" }, 64);
            _bold = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Medium", "AvenirNext-Medium", "Avenir Next", "Segoe UI", "Helvetica Neue", "Arial" }, 32);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.6f;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            _title = Group("Title");
            Label(_title, "S U N C H A S E R", _light, 104, new Vector2(0.5f, 0.85f), 1);
            Label(_title, "the sun is setting.  fly fast enough and it will wait for you.", _bold, 27, new Vector2(0.5f, 0.765f), 0.9f);
            Label(_title, "press  SPACE  to ride", _bold, 30, new Vector2(0.5f, 0.20f), 1);
            Label(_title, "SPACE  dive        A D  steer        P  pause        M  mute", _bold, 24, new Vector2(0.5f, 0.10f), 0.95f);

            _run = Group("Run");
            _distance = Label(_run, "", _light, 62, new Vector2(0.5f, 0.935f), 1);
            _flock = Label(_run, "", _bold, 27, new Vector2(0.5f, 0.88f), 1);
            _speed = Label(_run, "", _bold, 27, new Vector2(0.93f, 0.06f), 1);
            _pop = Label(_run, "", _light, 56, new Vector2(0.5f, 0.66f), 0);

            _hint = Group("Hint");
            Label(_hint, "hold  SPACE  going down      let go  going up      A D  steer", _bold, 27, new Vector2(0.5f, 0.12f), 1);
            Label(_hint, "wake sleeping rays      land along the slope      cross the sun gates", _bold, 24, new Vector2(0.5f, 0.072f), 0.95f);

            _end = Group("End");
            Label(_end, "the sun has set", _light, 78, new Vector2(0.5f, 0.76f), 1);
            _endStats = Label(_end, "", _bold, 32, new Vector2(0.5f, 0.665f), 0.95f);
            _endBest = Label(_end, "", _bold, 26, new Vector2(0.5f, 0.61f), 0.95f);
            Label(_end, "press  SPACE  to bring back the morning", _bold, 28, new Vector2(0.5f, 0.12f), 1);

            _pause = Label(Group("Pause", 1f), "", _light, 78, new Vector2(0.5f, 0.55f), 1);
        }

        CanvasGroup Group(string name, float alpha = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = alpha;
            return g;
        }

        static Text Label(CanvasGroup parent, string text, Font font, int size, Vector2 anchor, float alpha)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(1700, size * 1.6f);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = text;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.color = new Color(1f, 0.97f, 0.92f, alpha);
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.1f, 0.03f, 0.08f, 0.75f * alpha);
            shadow.effectDistance = new Vector2(0f, -2f);
            var halo = go.AddComponent<Outline>();
            halo.effectColor = new Color(0.12f, 0.04f, 0.10f, 0.22f * alpha);
            halo.effectDistance = new Vector2(2f, 2f);
            return t;
        }

        public void Show(bool title, bool run, bool end, bool hint)
        {
            _titleA = title ? 1 : 0; _runA = run ? 1 : 0; _endA = end ? 1 : 0; _hintA = hint ? 1 : 0;
        }

        public void Tick(float dt, float metres, int flock, float speed)
        {
            _title.alpha = Mathf.MoveTowards(_title.alpha, _titleA, dt * 1.2f);
            _run.alpha = Mathf.MoveTowards(_run.alpha, _runA, dt * 1.2f);
            _end.alpha = Mathf.MoveTowards(_end.alpha, _endA, dt * 0.5f);
            _hint.alpha = Mathf.MoveTowards(_hint.alpha, _hintA, dt * 0.9f);
            if (_runA > 0f)
            {
                _distance.text = Kilometres(metres);
                _flock.text = flock == 0 ? "riding alone" : flock == 1 ? "1 ray beside you" : flock + " rays beside you";
                _speed.text = Mathf.RoundToInt(speed * 3.6f) + " km/h";
            }
            Color c = _pop.color;
            c.a = Mathf.MoveTowards(c.a, 0f, dt * 0.75f);
            _pop.color = c;
            _pop.transform.localScale = Vector3.one * (1.12f - 0.12f * c.a);
        }

        static string Kilometres(float m) => (m / 1000f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " km";

        public void Pop(string text) { _pop.text = text; Color c = _pop.color; c.a = 1f; _pop.color = c; }
        public void Pause(bool on) => _pause.text = on ? "paused" : "";

        public void End(float metres, int woken, float best, bool record)
        {
            _endStats.text = Kilometres(metres) + "   ·   " + woken + (woken == 1 ? " ray woken" : " rays woken");
            _endBest.text = record ? "your longest day yet" : "longest day  " + Kilometres(best);
        }
    }
}
