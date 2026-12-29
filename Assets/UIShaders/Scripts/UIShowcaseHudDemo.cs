using UnityEngine;
using UnityEngine.UI;

namespace UIShaders
{
    /// <summary>
    /// Fakes a fight for the second showcase scene, so the HUD shaders react the way they would
    /// in a game: random hits drain the shield and then health, the damage overlay closes in and
    /// flashes from the side the hit came from, a heal lands near death, the shield recharges
    /// when the hits stop, and the ultimate charges, flares while ready, then fires.
    /// </summary>
    [AddComponentMenu("UI/Game Shader HUD Demo")]
    public class UIShowcaseHudDemo : MonoBehaviour
    {
        public UIBarTrail health;
        public UIBarTrail shield;

        [Tooltip("Image using UI/Game/Screen Damage.")]
        public Graphic damageOverlay;

        [Tooltip("Image using UI/Game/Ring Progress.")]
        public Graphic ultRing;

        [Tooltip("Image using UI/Game/Aura, lit while the ultimate is ready.")]
        public Graphic ultIcon;

        public Vector2 hitInterval = new Vector2(1f, 1.9f);
        public float ultChargeSeconds = 6f;
        public float ultReadySeconds = 3f;

        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int HitId = Shader.PropertyToID("_Hit");
        static readonly int DirAngleId = Shader.PropertyToID("_DirAngle");
        static readonly int DirAmountId = Shader.PropertyToID("_DirAmount");
        static readonly int FillId = Shader.PropertyToID("_Fill");

        Material _overlay;
        Material _ring;
        Material _icon;
        float _hp = 1f;
        float _shield = 1f;
        float _nextHit;
        float _lastHit = -10f;
        float _healAt = -1f;
        float _hit;
        float _hitAngle;
        float _ult = 0.5f;
        float _readyTime;
        float _aura;

        void Start()
        {
            _overlay = Instance(damageOverlay);
            _ring = Instance(ultRing);
            _icon = Instance(ultIcon);
            _nextHit = Time.time + 1f;
        }

        static Material Instance(Graphic g)
        {
            if (g == null || g.material == null) return null;
            var m = Instantiate(g.material);
            m.name = g.material.name + " (runtime)";
            g.material = m;
            return m;
        }

        void Update()
        {
            float now = Time.time;
            float dt = Time.deltaTime;

            if (_healAt < 0f && now >= _nextHit)
            {
                float damage = Random.Range(0.08f, 0.2f);
                float absorbed = Mathf.Min(_shield, damage);
                _shield -= absorbed;
                float spill = (damage - absorbed) * 1.4f;
                if (spill > 0f)
                {
                    _hp = Mathf.Max(0f, _hp - spill);
                    _hit = 1f;
                    _hitAngle = Random.Range(-180f, 180f);
                }
                _lastHit = now;
                _nextHit = now + Random.Range(hitInterval.x, hitInterval.y);
                if (_hp < 0.25f) _healAt = now + 1.6f;
            }
            if (_healAt > 0f && now >= _healAt)
            {
                _hp = 1f;
                _healAt = -1f;
                _nextHit = now + 2f;
            }
            if (now - _lastHit > 2.2f) _shield = 1f;
            _hit = Mathf.MoveTowards(_hit, 0f, dt * 2.2f);

            if (health != null) health.value = _hp;
            if (shield != null) shield.value = _shield;
            if (_overlay != null)
            {
                _overlay.SetFloat(IntensityId, Mathf.InverseLerp(0.55f, 0.12f, _hp));
                _overlay.SetFloat(HitId, _hit);
                _overlay.SetFloat(DirAngleId, _hitAngle);
                _overlay.SetFloat(DirAmountId, _hit * 0.8f);
            }

            if (_ult < 1f)
            {
                _ult = Mathf.Min(1f, _ult + dt / Mathf.Max(ultChargeSeconds, 0.01f));
                _readyTime = 0f;
            }
            else
            {
                _readyTime += dt;
                if (_readyTime > ultReadySeconds) _ult = 0f;
            }
            _aura = Mathf.MoveTowards(_aura, _ult >= 1f ? 1f : 0f, dt * 3f);
            if (_ring != null) _ring.SetFloat(FillId, _ult);
            if (_icon != null) _icon.SetFloat(IntensityId, _aura);
        }

        void OnDestroy()
        {
            if (_overlay != null) Destroy(_overlay);
            if (_ring != null) Destroy(_ring);
            if (_icon != null) Destroy(_icon);
        }
    }
}
