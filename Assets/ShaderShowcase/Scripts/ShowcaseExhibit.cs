using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>Marks a display in the showcase so the camera and HUD can find and describe it.</summary>
    public class ShowcaseExhibit : MonoBehaviour
    {
        public int order;
        public string title;
        public string technique;
        [TextArea] public string description;
        [Tooltip("Camera distance when focused on this exhibit.")]
        public float focusDistance = 5f;
        [Tooltip("Camera pitch when focused (negative looks up).")]
        public float focusPitch = 8f;
        [Tooltip("World-space point the camera looks at, relative to this transform.")]
        public Vector3 focusOffset = Vector3.zero;

        public Vector3 FocusPoint => transform.position + focusOffset;
    }
}
