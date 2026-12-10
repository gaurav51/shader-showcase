using UnityEngine;

namespace AfterlifeShowcase
{
    /// <summary>
    /// IMGUI overlay for the Afterlife scene: the realm's name rises in the centre when you arrive
    /// and then settles into a card with its technique notes, plus the realm list, a trip meter
    /// and the controls.
    /// </summary>
    public class AfterlifeHUD : MonoBehaviour
    {
        public AfterlifeRig rig;
        public bool visible = true;
        public string heading = "AFTERLIFE";

        GUIStyle _big, _bigSub, _title, _sub, _body, _item, _itemActive, _hint, _panel;
        Texture2D _panelTex, _barTex;

        void EnsureStyles()
        {
            if (_big != null) return;
            _panelTex = new Texture2D(1, 1);
            _panelTex.SetPixel(0, 0, new Color(0.02f, 0.01f, 0.05f, 0.6f));
            _panelTex.Apply();
            _barTex = new Texture2D(1, 1);
            _barTex.SetPixel(0, 0, Color.white);
            _barTex.Apply();

            _panel = new GUIStyle { normal = { background = _panelTex }, padding = new RectOffset(18, 18, 14, 14) };
            _big = new GUIStyle { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            _bigSub = new GUIStyle { fontSize = 22, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.9f, 0.85f, 1f) } };
            _title = new GUIStyle { fontSize = 24, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sub = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Italic, wordWrap = true, normal = { textColor = new Color(0.8f, 0.75f, 1f) } };
            _body = new GUIStyle { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.9f, 0.9f, 0.95f) } };
            _item = new GUIStyle { fontSize = 14, normal = { textColor = new Color(0.72f, 0.7f, 0.82f) } };
            _itemActive = new GUIStyle(_item) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.86f, 0.55f) } };
            _hint = new GUIStyle { fontSize = 12, normal = { textColor = new Color(0.7f, 0.68f, 0.8f) } };
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) visible = !visible;
#else
            if (Input.GetKeyDown(KeyCode.H)) visible = !visible;
#endif
        }

        void OnGUI()
        {
            if (!visible || rig == null || rig.realms == null || rig.realms.Length == 0) return;
            EnsureStyles();
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            int shown = rig.Next >= 0 ? rig.Next : rig.Current;
            var realm = rig.realms[shown];

            // Arrival title: fades in during the flash, holds, then fades away.
            float age = rig.Next >= 0 ? -1f : rig.RealmAge;
            float a = rig.Next >= 0 ? Mathf.Clamp01((rig.Transition - 0.45f) * 4f) : Mathf.Clamp01(1f - (age - 4f) / 1.5f);
            if (a > 0.01f)
            {
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, a * 0.45f);
                GUI.Label(new Rect(3, h * 0.38f + 3, w, 80), realm.title.ToUpperInvariant(), _big);
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.Label(new Rect(0, h * 0.38f, w, 80), realm.title.ToUpperInvariant(), _big);
                GUI.Label(new Rect(0, h * 0.38f + 78, w, 30), realm.subtitle, _bigSub);
                GUI.color = prev;
            }

            // Realm list.
            GUILayout.BeginArea(new Rect(20, 20, 300, 74 + rig.realms.Length * 21), _panel);
            GUILayout.Label(heading, _title);
            GUILayout.Space(6);
            for (int i = 0; i < rig.realms.Length; i++)
                GUILayout.Label($"{ToRoman(i + 1)}.  {rig.realms[i].title}", i == shown ? _itemActive : _item);
            GUILayout.EndArea();

            // Trip meter.
            GUILayout.BeginArea(new Rect(w - 250, 20, 230, 64), _panel);
            GUILayout.Label($"Trip intensity  {Mathf.RoundToInt(rig.Trip * 100f)}%", _hint);
            GUILayout.Space(6);
            var r = GUILayoutUtility.GetRect(190, 8);
            var prevC = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(r, _barTex);
            GUI.color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.1f, 1f), 0.6f, 1f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * rig.Trip, r.height), _barTex);
            GUI.color = prevC;
            GUILayout.EndArea();

            // Notes card once the title has faded.
            if (a < 0.5f)
            {
                float cw = Mathf.Min(640f, w - 40f);
                GUILayout.BeginArea(new Rect((w - cw) * 0.5f, h - 190, cw, 160), _panel);
                GUILayout.Label(realm.title, _title);
                GUILayout.Label(realm.subtitle, _sub);
                GUILayout.Space(4);
                GUILayout.Label(realm.notes, _body);
                GUILayout.EndArea();
            }

            string journey = rig.AutoJourney ? "ON" : "off";
            GUI.Label(new Rect(20, h - 22, w - 40, 20),
                $"Drag: look   Click/Space: soul pulse   Scroll/↑↓: trip   1-9, 0, Tab/←→: realm   J: journey ({journey})   R: recentre   H: hide UI",
                _hint);
        }

        static string ToRoman(int n)
        {
            switch (n)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                case 7: return "VII";
                case 8: return "VIII";
                case 9: return "IX";
                case 10: return "X";
                case 11: return "XI";
                case 12: return "XII";
                case 13: return "XIII";
                case 14: return "XIV";
                case 15: return "XV";
                default: return n.ToString();
            }
        }

        void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
            if (_barTex != null) Destroy(_barTex);
        }
    }
}
