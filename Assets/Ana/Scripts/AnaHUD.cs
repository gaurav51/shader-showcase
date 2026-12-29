using UnityEngine;
using UnityEngine.UI;

namespace Ana
{
    /// <summary>Title, hints, the ana gauge and the six found shapes.</summary>
    public class AnaHUD : MonoBehaviour
    {
        Font _light, _bold;
        /// <summary>How much text sits at the foot of the screen, 0 to 1.</summary>
        public float Words => Mathf.Max(_title.alpha, _play.alpha * _say.color.a * (_say.text.Length > 0 ? 1f : 0f));

        CanvasGroup _title, _play, _pause;
        Text _say, _flash, _left, _right;
        Image _mark; Image[] _dots = new Image[6];
        string _next = ""; float _wait, _titleA, _hold;
        const float Gauge = 230f;

        public void Build(Camera cam)
        {
            // Falls back through the list; Unity supplies its default font if none is installed.
            _light = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Ultra Light", "AvenirNext-UltraLight", "Avenir Next", "Segoe UI Light", "Helvetica Neue", "Arial" }, 64);
            _bold = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Medium", "AvenirNext-Medium", "Avenir Next", "Segoe UI", "Helvetica Neue", "Arial" }, 32);
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;

            _title = Group("Title");
            Label(_title, "A  N  A", _light, 150, new(0.5f, 0.74f));
            Label(_title, "left, right.   forward, back.   up, down.   and one more.", _bold, 30, new(0.5f, 0.615f));
            Label(_title, "SPACE  walk              T  watch it walk", _bold, 30, new(0.5f, 0.175f));
            Label(_title, "W A S D  walk     mouse  look     E  Q  step ana and kata     right mouse  turn into ana     R  straighten     SHIFT  run     SPACE  jump     P  pause     M  mute", _bold, 21, new(0.5f, 0.085f));

            _play = Group("Play");
            _say = Label(_play, "", _bold, 30, new(0.5f, 0.115f));
            _flash = Label(_play, "", _light, 62, new(0.5f, 0.68f));
            _left = Label(_play, "‹", _light, 110, new(0.035f, 0.5f)); _right = Label(_play, "›", _light, 110, new(0.90f, 0.5f));
            Label(_play, "ana  E", _bold, 23, new(0.955f, 0.5f), Gauge + 28f); Label(_play, "kata  Q", _bold, 23, new(0.955f, 0.5f), -Gauge - 28f);
            Box(_play, new(3f, Gauge * 2f), new(0.955f, 0.5f), new Color(1, 1, 1, 0.35f), 0f);
            Box(_play, new(34f, 4f), new(0.955f, 0.5f), Color.white, 0f);
            _mark = Box(_play, new(17f, 17f), new(0.955f, 0.5f), Color.white, 45f);
            for (int i = 0; i < 6; i++) { _dots[i] = Box(_play, new(13f, 13f), new(0.5f, 0.955f), new Color(1, 1, 1, 0.28f), 45f); _dots[i].rectTransform.anchoredPosition = new((i - 2.5f) * 38f, 0); }

            _pause = Group("Pause");
            Label(_pause, "paused", _light, 80, new(0.5f, 0.55f));
            Label(_pause, "click or  P  to go on        T  let it walk by itself        N  back to the title", _bold, 26, new(0.5f, 0.46f));
        }

        CanvasGroup Group(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)); var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var g = go.GetComponent<CanvasGroup>(); g.alpha = 0f; return g;
        }

        static Text Label(CanvasGroup parent, string text, Font font, int size, Vector2 anchor, float offset = 0f)
        {
            var go = new GameObject("Text", typeof(RectTransform)); var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false); rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new(1700, size * 2.6f); rt.anchoredPosition = new(0, offset);
            var t = go.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = text; t.alignment = TextAnchor.MiddleCenter; t.lineSpacing = 1.15f; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.color = new Color(1f, 0.98f, 0.95f);
            var shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0.04f, 0.75f); shadow.effectDistance = new(0f, -2f);
            var halo = go.AddComponent<Outline>(); halo.effectColor = new Color(0, 0, 0.05f, 0.30f); halo.effectDistance = new(2f, 2f);
            return t;
        }

        static Image Box(CanvasGroup parent, Vector2 size, Vector2 anchor, Color c, float turn)
        {
            var go = new GameObject("Box", typeof(RectTransform)); var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false); rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = size; rt.localRotation = Quaternion.Euler(0, 0, turn);
            var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0.04f, 0.6f); shadow.effectDistance = new(1.5f, -1.5f);
            return i;
        }

        public void Title(bool on) { _titleA = on ? 1f : 0f; if (on) foreach (Image d in _dots) d.color = new Color(1, 1, 1, 0.28f); }
        public void Pause(bool on) => _pause.alpha = on ? 1f : 0f;
        public void Say(string text, float wait = 0f) { _next = text; _wait = wait; }
        public void Flash(string text) { _flash.text = text; _hold = 2.6f; }
        public void Collect(int i, Color c, string name) { _dots[i].color = Color.Lerp(c, Color.white, 0.25f); Flash(name); }

        static void Alpha(Graphic g, float a) { Color c = g.color; c.a = a; g.color = c; }

        public void Tick(float dt, AnaGame game, Vector3 guide)
        {
            _title.alpha = Mathf.MoveTowards(_title.alpha, _titleA, dt * 1.4f);
            _play.alpha = Mathf.MoveTowards(_play.alpha, 1f - _titleA, dt * 1.4f);

            // hints swap by fading out, changing, and fading in
            _wait -= dt;
            bool swap = _say.text != _next;
            Alpha(_say, Mathf.MoveTowards(_say.color.a, swap ? 0f : 1f, dt * 1.6f));
            if (swap && _say.color.a <= 0f && _wait <= 0f) _say.text = _next;
            _hold -= dt; Alpha(_flash, Mathf.MoveTowards(_flash.color.a, _hold > 0f ? 1f : 0f, dt * 1.5f));

            bool on = game.phase == AnaGame.Phase.Walk && game.Found < 6;
            float near = Mathf.Abs(guide.x);
            foreach (Graphic g in _mark.transform.parent.GetComponentsInChildren<Graphic>()) if (Mathf.Approximately(g.rectTransform.anchorMin.x, 0.955f) && g != _mark) Alpha(g, on ? (g is Image && g.rectTransform.sizeDelta.x < 5f ? 0.35f : 1f) : 0f);
            _mark.rectTransform.anchoredPosition = new(0f, Mathf.Sign(guide.x) * Gauge * Mathf.Sqrt(Mathf.Clamp01(near / 120f)));
            Color c = near < 2f ? new Color(1f, 0.95f, 0.7f) : guide.x > 0 ? new Color(0.45f, 0.72f, 1f) : new Color(1f, 0.6f, 0.3f);
            c.a = on ? 1f : 0f; _mark.color = c;
            Alpha(_left, on && guide.y < -38f && guide.z > 3f ? 0.9f : 0f); Alpha(_right, on && guide.y > 38f && guide.z > 3f ? 0.9f : 0f);
        }
    }
}
