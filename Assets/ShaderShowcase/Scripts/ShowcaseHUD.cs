using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>Minimal IMGUI overlay: title, exhibit list, focused exhibit card and controls.</summary>
    public class ShowcaseHUD : MonoBehaviour
    {
        public ShowcaseCamera showcaseCamera;
        public bool visible = true;
        public string heading = "SHADER SHOWCASE";

        GUIStyle _title, _sub, _body, _item, _itemActive, _hint, _panel;
        Texture2D _panelTex;

        void EnsureStyles()
        {
            if (_title != null) return;
            _panelTex = new Texture2D(1, 1);
            _panelTex.SetPixel(0, 0, new Color(0.03f, 0.02f, 0.08f, 0.72f));
            _panelTex.Apply();

            _panel = new GUIStyle { normal = { background = _panelTex }, padding = new RectOffset(18, 18, 14, 14) };
            _title = new GUIStyle { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sub = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Italic, normal = { textColor = new Color(0.65f, 0.85f, 1f) } };
            _body = new GUIStyle { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.88f, 0.88f, 0.95f) } };
            _item = new GUIStyle { fontSize = 14, normal = { textColor = new Color(0.7f, 0.7f, 0.8f) } };
            _itemActive = new GUIStyle(_item) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.8f, 0.4f) } };
            _hint = new GUIStyle { fontSize = 12, normal = { textColor = new Color(0.6f, 0.6f, 0.7f) } };
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.hKey.wasPressedThisFrame) visible = !visible;
#else
            if (Input.GetKeyDown(KeyCode.H)) visible = !visible;
#endif
        }

        void OnGUI()
        {
            if (!visible || showcaseCamera == null || showcaseCamera.Exhibits == null) return;
            EnsureStyles();
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            // Exhibit list.
            var exhibits = showcaseCamera.Exhibits;
            GUILayout.BeginArea(new Rect(20, 20, 330, 60 + exhibits.Length * 22), _panel);
            GUILayout.Label(heading, _title);
            GUILayout.Space(6);
            for (int i = 0; i < exhibits.Length; i++)
                GUILayout.Label($"{i + 1}.  {exhibits[i].title}", i == showcaseCamera.FocusIndex ? _itemActive : _item);
            GUILayout.EndArea();

            // Focused exhibit card.
            int idx = showcaseCamera.FocusIndex;
            if (idx >= 0 && idx < exhibits.Length)
            {
                var ex = exhibits[idx];
                float cw = Mathf.Min(620f, w - 40f);
                GUILayout.BeginArea(new Rect((w - cw) * 0.5f, h - 175, cw, 150), _panel);
                GUILayout.Label(ex.title, _title);
                GUILayout.Label(ex.technique, _sub);
                GUILayout.Space(4);
                GUILayout.Label(ex.description, _body);
                GUILayout.EndArea();
            }

            string tour = showcaseCamera.AutoTour ? "ON" : "off";
            GUI.Label(new Rect(20, h - 22, w - 40, 20),
                $"1-9: focus   Tab/←→: next/prev   Space/0: overview   T: auto tour ({tour})   Drag: orbit   Scroll: zoom   H: hide UI",
                _hint);
        }

        void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
        }
    }
}
