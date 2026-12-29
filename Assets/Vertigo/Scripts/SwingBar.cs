using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    /// <summary>A horizontal bar to swing on. It runs along local x.</summary>
    public class SwingBar : MonoBehaviour
    {
        public static readonly List<SwingBar> All = new List<SwingBar>();

        public float half = 1.6f;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public Vector3 Nearest(Vector3 p) => transform.position + transform.right * Mathf.Clamp(Vector3.Dot(p - transform.position, transform.right), -half, half);
    }
}
