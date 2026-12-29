using UnityEngine;

namespace Sunchaser
{
    /// <summary>Nested grid rings that follow the rider, plus the wrapping map of grooves carved in the sand.</summary>
    public class SunchaserTerrain : MonoBehaviour
    {
        public Mesh coreMesh, ringMesh;
        public Material duneMaterial, trailMaterial;

        const int Levels = 7;
        const float BaseCell = 0.5f, TrailSize = 128f;
        const int MaxStamps = 40;

        readonly Renderer[] _rings = new Renderer[Levels];
        MaterialPropertyBlock _mpb;
        RenderTexture _a, _b;
        readonly Vector4[] _stamps = new Vector4[MaxStamps], _shape = new Vector4[MaxStamps];
        int _count;
        Vector3 _prevCenter;

        public Vector3 Origin { get; private set; }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < Levels; i++)
            {
                var go = new GameObject("Dune ring " + i) { layer = gameObject.layer };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = i == 0 ? coreMesh : ringMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = duneMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _rings[i] = r;
            }
            _a = NewMap(); _b = NewMap();
        }

        static RenderTexture NewMap()
        {
            var rt = new RenderTexture(1024, 1024, 0, RenderTextureFormat.RGHalf) { wrapMode = TextureWrapMode.Repeat, name = "Sunchaser trail" };
            rt.Create();
            Graphics.Blit(Texture2D.blackTexture, rt);
            return rt;
        }

        void OnDestroy() { if (_a) _a.Release(); if (_b) _b.Release(); }

        public void Stamp(Vector3 from, Vector3 to, float radius, float strength)
        {
            if (_count >= MaxStamps) return;
            _stamps[_count] = new Vector4(from.x, from.z, to.x, to.z);
            _shape[_count++] = new Vector4(radius, strength);
        }

        public void Follow(Vector3 rider, Vector3 ahead, float dt)
        {
            Origin = new Vector3(Mathf.Floor(rider.x / 512f) * 512f, 0f, Mathf.Floor(rider.z / 512f) * 512f);
            Shader.SetGlobalVector("_ScOrigin", Origin);

            Vector2 inner = Vector2.zero;
            float cell = BaseCell;
            for (int i = 0; i < Levels; i++, cell *= 2f)
            {
                float snap = cell * 2f;
                var c = new Vector2(Mathf.Round(ahead.x / snap) * snap, Mathf.Round(ahead.z / snap) * snap);
                _mpb.SetVector("_Level", new Vector4(cell, c.x, c.y, i == 0 ? 0f : 1f));
                _mpb.SetVector("_Inner", inner);
                _rings[i].SetPropertyBlock(_mpb);
                _rings[i].bounds = new Bounds(new Vector3(c.x, 0f, c.y), new Vector3(256f * cell, 200f, 256f * cell));
                inner = c;
            }

            for (int i = 0; i < _count; i++)
                _stamps[i] -= new Vector4(Origin.x, Origin.z, Origin.x, Origin.z);
            Shader.SetGlobalVector("_ScTrailCenter", rider - Origin);
            trailMaterial.SetVector("_PrevCenter", _prevCenter - Origin);
            trailMaterial.SetVectorArray("_Stamps", _stamps);
            trailMaterial.SetVectorArray("_StampShape", _shape);
            trailMaterial.SetInt("_StampCount", _count);
            trailMaterial.SetFloat("_Dt", dt);
            Graphics.Blit(_a, _b, trailMaterial);
            (_a, _b) = (_b, _a);
            Shader.SetGlobalTexture("_ScTrailTex", _a);
            _prevCenter = rider;
            _count = 0;
        }
    }
}
