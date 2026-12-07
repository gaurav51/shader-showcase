using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>
    /// Moves this object over the grass on a looping path and publishes its position
    /// to the WindGrass shader (global _GrassInteractor) so blades bend away from it.
    /// </summary>
    [ExecuteAlways]
    public class ShowcaseGrassInteractor : MonoBehaviour
    {
        static readonly int InteractorId = Shader.PropertyToID("_GrassInteractor");

        public Transform center;
        public float pathRadius = 0.9f;
        public float speed = 0.8f;
        public float height = 0.22f;
        public float influenceRadius = 0.5f;

        void Update()
        {
            if (Application.isPlaying && center != null)
            {
                float t = Time.time * speed;
                // Figure-eight path.
                Vector3 offset = new Vector3(Mathf.Sin(t), 0f, Mathf.Sin(t * 2f) * 0.5f) * pathRadius;
                transform.position = center.position + offset + Vector3.up * (height + Mathf.Abs(Mathf.Sin(t * 3f)) * 0.08f);
            }
            Vector3 p = transform.position;
            Shader.SetGlobalVector(InteractorId, new Vector4(p.x, p.y, p.z, influenceRadius));
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(InteractorId, Vector4.zero);
        }
    }
}
