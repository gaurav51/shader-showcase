using System.Collections.Generic;
using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Feeds real particle impacts to the HexShield shader. Particle systems whose collision module
    /// has "Send Collision Messages" on call OnParticleCollision here when they hit this object's
    /// collider; each intersection point becomes a ripple (position + age) in a ring buffer of eight
    /// that is pushed to the renderer through a MaterialPropertyBlock every frame.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class VfxShieldHits : MonoBehaviour
    {
        const int MaxHits = 8;
        readonly Vector4[] _hits = new Vector4[MaxHits];
        readonly List<ParticleCollisionEvent> _events = new List<ParticleCollisionEvent>();
        MaterialPropertyBlock _mpb;
        Renderer _renderer;
        int _next;

        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < MaxHits; i++) _hits[i] = new Vector4(0f, -1000f, 0f, 99f);
        }

        void OnParticleCollision(GameObject other)
        {
            var ps = other.GetComponent<ParticleSystem>();
            if (ps == null) return;
            int n = ps.GetCollisionEvents(gameObject, _events);
            for (int i = 0; i < n; i++) AddHit(_events[i].intersection);
        }

        public void AddHit(Vector3 worldPos)
        {
            _hits[_next] = new Vector4(worldPos.x, worldPos.y, worldPos.z, 0f);
            _next = (_next + 1) % MaxHits;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < MaxHits; i++) _hits[i].w = Mathf.Min(_hits[i].w + dt, 99f);
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetVectorArray("_Hits", _hits);
            _renderer.SetPropertyBlock(_mpb);
        }
    }
}
