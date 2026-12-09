using UnityEngine;

namespace Shader2DShowcase
{
    /// <summary>
    /// IMGUI overlay for the 2D gallery: a title bar, a caption under every panel in the
    /// overview, and when focused an exhibit list plus a card with the technique notes.
    /// </summary>
    public class Shader2DHUD : MonoBehaviour
    {
        public Shader2DGalleryCamera galleryCamera;
        public bool visible = true;
        public string heading = "2D SHADERS";
        public string subheading = "Eighteen hand-written HLSL effects for sprites and quads";

        GUIStyle _title, _sub, _body, _hintStyle, _item, _itemActive, _caption, _captionActive, _panel, _interact, _header;
        Texture2D _panelTex;

        void EnsureStyles()
        {
            if (_title != null) return;
            _panelTex = new Texture2D(1, 1);
            _panelTex.SetPixel(0, 0, new Color(0.03f, 0.02f, 0.08f, 0.78f));
            _panelTex.Apply();

            _panel = new GUIStyle { normal = { background = _panelTex }, padding = new RectOffset(18, 18, 14, 14) };
            _header = new GUIStyle { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } };
            _title = new GUIStyle { fontSize = 26, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _sub = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Italic, wordWrap = true, normal = { textColor = new Color(0.65f, 0.85f, 1f) } };
            _body = new GUIStyle { fontSize = 14, wordWrap = true, normal = { textColor = new Color(0.88f, 0.88f, 0.95f) } };
            _interact = new GUIStyle { fontSize = 14, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = new Color(1f, 0.8f, 0.4f) } };
            _item = new GUIStyle { fontSize = 14, normal = { textColor = new Color(0.7f, 0.7f, 0.8f) } };
            _itemActive = new GUIStyle(_item) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.8f, 0.4f) } };
            _caption = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, normal = { textColor = new Color(0.8f, 0.82f, 0.95f) } };
            _captionActive = new GUIStyle(_caption) { normal = { textColor = new Color(1f, 0.8f, 0.4f) } };
            _hintStyle = new GUIStyle { fontSize = 12, normal = { textColor = new Color(0.6f, 0.6f, 0.7f) } };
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
            if (!visible || galleryCamera == null || galleryCamera.Panels == null) return;
            EnsureStyles();
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            var panels = galleryCamera.Panels;
            int focus = galleryCamera.FocusIndex;
            var cam = galleryCamera.Cam;

            // Captions under each panel (only while they are big enough to read).
            float pxPerUnit = Screen.height / (cam.orthographicSize * 2f) / scale;
            if (pxPerUnit > 18f)
            {
                for (int i = 0; i < panels.Length; i++)
                {
                    var p = panels[i];
                    Vector3 world = p.transform.position - new Vector3(0f, p.contentSize.y * 0.5f + 0.42f, 0f);
                    Vector3 sp = cam.WorldToScreenPoint(world);
                    if (sp.z < 0f) continue;
                    var style = (i == focus || p == galleryCamera.HoveredPanel) ? _captionActive : _caption;
                    GUI.Label(new Rect(sp.x / scale - 160f, h - sp.y / scale, 320f, 24f), $"{i + 1}. {p.title}", style);
                }
            }

            if (focus < 0)
            {
                GUI.Label(new Rect(0, 18, w, 40), heading, _header);
                GUI.Label(new Rect(0, 60, w, 22), subheading, new GUIStyle(_sub) { alignment = TextAnchor.UpperCenter });
            }
            else
            {
                // Exhibit list.
                GUILayout.BeginArea(new Rect(20, 20, 300, 60 + panels.Length * 21), _panel);
                GUILayout.Label(heading, _title);
                GUILayout.Space(6);
                for (int i = 0; i < panels.Length; i++)
                    GUILayout.Label($"{i + 1}.  {panels[i].title}", i == focus ? _itemActive : _item);
                GUILayout.EndArea();

                // Focused card.
                var ex = panels[focus];
                float cw = Mathf.Min(680f, w - 40f);
                GUILayout.BeginArea(new Rect((w - cw) * 0.5f, h - 200, cw, 176), _panel);
                GUILayout.Label(ex.title, _title);
                GUILayout.Label(ex.technique, _sub);
                GUILayout.Space(4);
                GUILayout.Label(ex.description, _body);
                if (!string.IsNullOrEmpty(ex.interaction))
                {
                    GUILayout.Space(4);
                    GUILayout.Label("▶ " + ex.interaction, _interact);
                }
                GUILayout.EndArea();
            }

            string tour = galleryCamera.AutoTour ? "ON" : "off";
            GUI.Label(new Rect(20, h - 22, w - 40, 20),
                $"Click: focus / interact   1-9, Tab/←→: next/prev   Space/Esc: overview   T: tour ({tour})   Right-drag: pan   Scroll: zoom   H: hide UI",
                _hintStyle);
        }

        void OnDestroy()
        {
            if (_panelTex != null) Destroy(_panelTex);
        }
    }
}
