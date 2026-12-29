using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    /// <summary>A column of rising air. Only an open glider feels it. The origin is the bottom.</summary>
    public class Updraft : MonoBehaviour
    {
        public static readonly List<Updraft> All = new List<Updraft>();

        public float radius = 4.5f, height = 45f;
        [Tooltip("How fast it carries a glider up, m/s")] public float lift = 8f;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static float LiftAt(Vector3 p)
        {
            float best = 0f;
            foreach (var u in All)
            {
                Vector3 d = p - u.transform.position;
                if (d.y > 0f && d.y < u.height && d.x * d.x + d.z * d.z < u.radius * u.radius) best = Mathf.Max(best, u.lift);
            }
            return best;
        }
    }
}
