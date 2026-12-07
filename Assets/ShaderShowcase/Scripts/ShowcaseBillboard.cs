using UnityEngine;

namespace ShaderShowcase
{
    /// <summary>Keeps a world-space label facing the camera (yaw only) so it is never mirrored.</summary>
    public class ShowcaseBillboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = transform.position - cam.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.LookRotation(dir);
        }
    }
}
