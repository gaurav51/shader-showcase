using UnityEngine;
using UnityEngine.Rendering;

namespace VfxShowcase
{
    /// <summary>
    /// Gives a MeshFilter a mesh of <see cref="count"/> blank quads. The shader places each one from
    /// SV_VertexID (quad = id / 4, corner = id % 4), so swarms of 100k+ particles cost no CPU per frame.
    /// The mesh is made on enable and never saved.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class VfxQuadCloud : MonoBehaviour
    {
        public int count = 100000;
        [Tooltip("Local-space radius used for culling; must cover everything the shader draws.")]
        public float boundsRadius = 1f;

        Mesh _mesh;

        void OnEnable()
        {
            int verts = count * 4;
            var indices = new int[count * 6];
            for (int q = 0, i = 0, v = 0; q < count; q++, v += 4)
            {
                indices[i++] = v; indices[i++] = v + 1; indices[i++] = v + 2;
                indices[i++] = v; indices[i++] = v + 2; indices[i++] = v + 3;
            }
            _mesh = new Mesh { name = "Quad Cloud", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            _mesh.vertices = new Vector3[verts];
            _mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (boundsRadius * 2f));
            _mesh.UploadMeshData(true);
            GetComponent<MeshFilter>().sharedMesh = _mesh;
        }

        void OnDisable()
        {
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }
    }
}
