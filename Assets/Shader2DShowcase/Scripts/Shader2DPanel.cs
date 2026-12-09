using UnityEngine;

namespace Shader2DShowcase
{
    /// <summary>
    /// One exhibit in the 2D shader gallery. Holds its description for the HUD and feeds the
    /// pointer to its content renderers every frame through per-renderer material instances
    /// (property blocks are not reliable on SpriteRenderers, instances work everywhere):
    ///   _Pointer = (uv.x, uv.y, smoothed hover, button held)
    ///   _Click   = (click uv.x, click uv.y, seconds since click, click count)
    /// </summary>
    public class Shader2DPanel : MonoBehaviour
    {
        public int order;
        public string title;
        public string technique;
        [TextArea] public string description;
        [Tooltip("What the pointer does on this exhibit, shown on the HUD card.")]
        public string interaction;

        [Tooltip("Size of the shader content area in world units, centred on this transform.")]
        public Vector2 contentSize = new Vector2(3.6f, 3.6f);
        public Renderer[] contentRenderers;
        public Renderer frameRenderer;

        static readonly int PointerId = Shader.PropertyToID("_Pointer");
        static readonly int ClickId = Shader.PropertyToID("_Click");
        static readonly int HighlightId = Shader.PropertyToID("_Highlight");

        MaterialPropertyBlock _mpb;
        Material[] _instances;
        Vector2 _pointerUV = new Vector2(0.5f, 0.5f);
        Vector2 _clickUV = new Vector2(0.5f, 0.5f);
        float _hover, _hoverTarget, _highlight;
        bool _down;
        float _clickTime = -1000f;
        int _clicks;

        public bool Focused { get; set; }
        public Vector2 PointerUV => _pointerUV;
        public float Hover => _hover;
        public int Clicks => _clicks;
        public float SecondsSinceClick => _clicks > 0 ? Time.time - _clickTime : 1000f;

        public Rect WorldRect
        {
            get
            {
                Vector2 c = transform.position;
                return new Rect(c - contentSize * 0.5f, contentSize);
            }
        }

        public Vector2 WorldToUV(Vector2 world)
        {
            var r = WorldRect;
            return new Vector2((world.x - r.xMin) / r.width, (world.y - r.yMin) / r.height);
        }

        public bool Contains(Vector2 world, float margin = 0f)
        {
            var r = WorldRect;
            r.xMin -= margin; r.yMin -= margin; r.xMax += margin; r.yMax += margin;
            return r.Contains(world);
        }

        /// <summary>Called by the gallery camera each frame with the pointer state.</summary>
        public void SetPointer(Vector2 world, bool over, bool down)
        {
            if (over) _pointerUV = WorldToUV(world);
            _hoverTarget = over ? 1f : 0f;
            _down = over && down;
        }

        public void Click(Vector2 world)
        {
            _clickUV = WorldToUV(world);
            _clickTime = Time.time;
            _clicks++;
        }

        void Awake()
        {
            if (contentRenderers == null) return;
            _instances = new Material[contentRenderers.Length];
            for (int i = 0; i < contentRenderers.Length; i++)
                if (contentRenderers[i] != null) _instances[i] = contentRenderers[i].material; // instantiates
        }

        void OnDestroy()
        {
            if (_instances == null) return;
            foreach (var m in _instances) if (m != null) Destroy(m);
        }

        void LateUpdate()
        {
            _hover = Mathf.MoveTowards(_hover, _hoverTarget, Time.deltaTime * 4f);
            _highlight = Mathf.MoveTowards(_highlight, Mathf.Max(_hoverTarget * 0.6f, Focused ? 1f : 0f), Time.deltaTime * 3f);

            _mpb ??= new MaterialPropertyBlock();
            var pointer = new Vector4(_pointerUV.x, _pointerUV.y, Mathf.SmoothStep(0f, 1f, _hover), _down ? 1f : 0f);
            var click = new Vector4(_clickUV.x, _clickUV.y, SecondsSinceClick, _clicks);
            if (_instances != null)
            {
                foreach (var m in _instances)
                {
                    if (m == null) continue;
                    m.SetVector(PointerId, pointer);
                    m.SetVector(ClickId, click);
                }
            }

            if (frameRenderer != null)
            {
                frameRenderer.GetPropertyBlock(_mpb);
                _mpb.SetFloat(HighlightId, _highlight);
                frameRenderer.SetPropertyBlock(_mpb);
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireCube(transform.position, new Vector3(contentSize.x, contentSize.y, 0f));
        }
    }
}
