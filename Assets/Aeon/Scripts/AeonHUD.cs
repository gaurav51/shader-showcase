using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Aeon
{
    /// <summary>Title, the line of all ages with your place on it, and the moments you have found.</summary>
    public class AeonHUD : MonoBehaviour
    {
        const float Wide = 1500f;
        static readonly (float until, string name)[] Ages =
        {
            (1.1f, "the molten age"), (2.1f, "the long rain"), (3f, "the first sea"), (3.75f, "the green tide"), (4.75f, "the age of giants"), (5.75f, "the ice"), (6.55f, "the first fires"),
            (7.65f, "the age of bells"), (8.75f, "the age of glass"), (9.85f, "the age of light"), (10.8f, "the quiet return"), (11.6f, "the amber desert"), (99f, "the last sunset"),
        };
        static readonly (float t, double y)[] Years = { (0, -4.5e9), (1, -4.2e9), (2, -3e9), (3, -3.8e8), (4, -1.5e8), (4.72f, -6.6e7), (5, -2.6e4), (6, -9000), (7, -900), (8, -60), (8.45f, 0), (9, 150), (10, 900), (10.65f, 5000), (11, 9e8), (12, 5e9) };

        Font _light, _bold; CanvasGroup _title, _play, _pause; Text _say, _flash, _name, _year, _hover; Image _mark; readonly Image[] _dots = new Image[8];
        string _next = ""; float _wait, _titleA, _hold, _stay;

        public void Build(Camera cam)
        {
            // Falls back through the list; Unity supplies its default font if none is installed.
            _light = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Ultra Light", "AvenirNext-UltraLight", "Avenir Next", "Segoe UI Light", "Helvetica Neue", "Arial" }, 64);
            _bold = Font.CreateDynamicFontFromOSFont(new[] { "Avenir Next Medium", "AvenirNext-Medium", "Avenir Next", "Segoe UI", "Helvetica Neue", "Arial" }, 32);
            var canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;

            _title = Group("Title");
            Label(_title, "A  E  O  N", _light, 150, new(0.5f, 0.87f)); Label(_title, "time is not a line.  it is paint.", _bold, 32, new(0.5f, 0.765f));
            Label(_title, "CLICK  to begin            T  watch it paint itself", _bold, 30, new(0.5f, 0.135f));
            Label(_title, "left mouse  forward     right mouse  back     wheel  zoom     A D W S  turn     Q E  brush     SPACE  age everything     V  all ages at once     P  pause     M  mute", _bold, 21, new(0.5f, 0.065f));

            _play = Group("Play");
            _name = Label(_play, "", _light, 50, new(0.5f, 0.165f)); _year = Label(_play, "", _bold, 25, new(0.5f, 0.118f));
            for (int i = 0; i < 48; i++) Box(_play, new(Wide / 48f + 0.6f, 5f), new((i + 0.5f - 24f) * Wide / 48f, 0f), Color.Lerp(AeonGame.Tint((i + 0.5f) / 4f), Color.white, 0.1f), 0f);
            for (int i = 0; i < 8; i++) _dots[i] = Box(_play, new(15f, 15f), Vector2.zero, Color.white, 45f);
            _mark = Box(_play, new(4f, 34f), Vector2.zero, Color.white, 0f);
            _say = Label(_play, "", _bold, 30, new(0.5f, 0.915f)); _flash = Label(_play, "", _light, 60, new(0.5f, 0.80f)); _hover = Label(_play, "", _bold, 27, new(0.5f, 0.235f));

            _pause = Group("Pause"); Label(_pause, "paused", _light, 90, new(0.5f, 0.56f)); Label(_pause, "P  go on          N  begin again", _bold, 28, new(0.5f, 0.47f));
        }

        CanvasGroup Group(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)); var rt = (RectTransform)go.transform; rt.SetParent(transform, false); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var g = go.GetComponent<CanvasGroup>(); g.alpha = 0f; return g;
        }
        static Text Label(CanvasGroup parent, string text, Font font, int size, Vector2 anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent.transform, false); rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new(1800, size * 2.6f);
            var t = go.AddComponent<Text>(); t.font = font; t.fontSize = size; t.text = text; t.alignment = TextAnchor.MiddleCenter; t.lineSpacing = 1.15f; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.color = new Color(1f, 0.98f, 0.94f);
            var shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0.03f, 0.8f); shadow.effectDistance = new(0f, -2f); var halo = go.AddComponent<Outline>(); halo.effectColor = new Color(0, 0, 0.04f, 0.32f); halo.effectDistance = new(2f, 2f); return t;
        }
        static Image Box(CanvasGroup parent, Vector2 size, Vector2 at, Color c, float turn)
        {
            var go = new GameObject("Box", typeof(RectTransform)); var rt = (RectTransform)go.transform; rt.SetParent(parent.transform, false); rt.anchorMin = rt.anchorMax = new(0.5f, 0.066f); rt.sizeDelta = size; rt.anchoredPosition = at; rt.localRotation = Quaternion.Euler(0, 0, turn);
            var i = go.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }

        public void Title(bool on) => _titleA = on ? 1f : 0f;
        public void Pause(bool on) => _pause.alpha = on ? 1f : 0f;
        public void Say(string text, float wait = 0f, float stay = 1e9f) { _next = text; _wait = wait; _stay = stay; }
        public void Flash(string text) { _flash.text = text; _hold = 3.2f; }
        public void Clear() { foreach (Image d in _dots) if (d) d.color = new Color(1, 1, 1, 0.45f); }
        public void Remember(int i, string name, Color c) { _dots[i].color = Color.Lerp(c, Color.white, 0.3f); Flash(name); }
        static void Alpha(Graphic g, float a) { Color c = g.color; c.a = a; g.color = c; }

        public static string Year(float t)
        {
            int i = 0; while (i < Years.Length - 2 && Years[i + 1].t < t) i++; double a = Years[i].y, b = Years[i + 1].y, k = System.Math.Min(1.0, System.Math.Max(0.0, (t - Years[i].t) / (Years[i + 1].t - Years[i].t)));
            double y = a * b > 0 ? System.Math.Sign(a) * System.Math.Exp(System.Math.Log(System.Math.Abs(a)) * (1 - k) + System.Math.Log(System.Math.Abs(b)) * k) : a + (b - a) * k, n = System.Math.Abs(y); if (n < 6) return "today";
            string s = n >= 1e9 ? (n / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + " billion" : n >= 1e6 ? System.Math.Round(n / 1e6).ToString("0", CultureInfo.InvariantCulture) + " million" : n >= 1000 ? (System.Math.Round(n / 100) * 100).ToString("N0", CultureInfo.InvariantCulture) : (System.Math.Round(n / 10) * 10).ToString("0", CultureInfo.InvariantCulture);
            return y < 0 ? s + " years ago" : s + " years from now";
        }

        public void Tick(float dt, AeonGame game, float age, string hover)
        {
            _title.alpha = Mathf.MoveTowards(_title.alpha, _titleA, dt * 1.6f); _play.alpha = Mathf.MoveTowards(_play.alpha, 1f - _titleA, dt * 1.6f); _wait -= dt; if ((_stay -= dt) < 0f) _next = ""; bool swap = _say.text != _next;
            Alpha(_say, Mathf.MoveTowards(_say.color.a, swap ? 0f : 1f, dt * 1.6f)); if (swap && _say.color.a <= 0f && _wait <= 0f) _say.text = _next;
            _hold -= dt; Alpha(_flash, Mathf.MoveTowards(_flash.color.a, _hold > 0f ? 1f : 0f, dt * 1.4f));
            bool on = game.phase == AeonGame.Phase.Paint; int i = 0; while (age > Ages[i].until) i++; _name.text = on ? Ages[i].name : ""; _year.text = on ? Year(age) : ""; _hover.text = hover;
            _mark.rectTransform.anchoredPosition = new((age / 12f - 0.5f) * Wide, 0f); Alpha(_mark, on ? 1f : 0f);
            for (int k = 0; k < 8; k++) _dots[k].rectTransform.anchoredPosition = new((game.memories[k].when / 12f - 0.5f) * Wide, 20f);
        }
    }
}
