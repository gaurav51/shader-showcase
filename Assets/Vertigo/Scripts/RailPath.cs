using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    /// <summary>A rail to grind along, or a line to hang from: a line of points, close enough together to treat as a curve. It has no collider.</summary>
    public class RailPath : MonoBehaviour
    {
        public static readonly List<RailPath> All = new List<RailPath>();

        [Tooltip("Local space")] public Vector3[] points;
        [Tooltip("A zipline: hung from by the hands instead of stood on")] public bool hang;
        Vector3[] _at;
        float[] _along;

        public float Length => _along[^1];

        void OnEnable()
        {
            _at = new Vector3[points.Length];
            _along = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                _at[i] = transform.TransformPoint(points[i]);
                if (i > 0) _along[i] = _along[i - 1] + Vector3.Distance(_at[i - 1], _at[i]);
            }
            All.Add(this);
        }

        void OnDisable() => All.Remove(this);

        /// <summary>The nearest point of the rail, as a distance along it.</summary>
        public Vector3 Nearest(Vector3 p, out float along)
        {
            float best = float.MaxValue;
            Vector3 at = _at[0];
            along = 0f;
            for (int i = 1; i < _at.Length; i++)
            {
                Vector3 d = _at[i] - _at[i - 1];
                float t = Mathf.Clamp01(Vector3.Dot(p - _at[i - 1], d) / d.sqrMagnitude);
                Vector3 q = _at[i - 1] + d * t;
                float far = (p - q).sqrMagnitude;
                if (far >= best) continue;
                best = far;
                at = q;
                along = Mathf.Lerp(_along[i - 1], _along[i], t);
            }
            return at;
        }

        public Vector3 At(float along, out Vector3 tangent)
        {
            int i = 1;
            while (i < _at.Length - 1 && _along[i] < along) i++;
            tangent = (_at[i] - _at[i - 1]).normalized;
            return Vector3.Lerp(_at[i - 1], _at[i], Mathf.InverseLerp(_along[i - 1], _along[i], along));
        }
    }
}
