using UnityEngine;

namespace Vertigo
{
    /// <summary>A pane only a dash gets through. It grows back once it is out of reach of the player.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class GlassGate : MonoBehaviour
    {
        public ParticleSystem shards;
        public Transform player;
        BoxCollider _box;
        Renderer _pane;
        float _broken;

        void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _pane = GetComponent<Renderer>();
        }

        public void Shatter()
        {
            _broken = 3f;
            _box.enabled = _pane.enabled = false;
            if (shards == null) return;
            Vector3 size = transform.lossyScale;
            for (int i = 0; i < 140; i++)
            {
                Vector3 local = new Vector3(Random.value - 0.5f, Random.value - 0.5f, 0f);
                var p = new ParticleSystem.EmitParams { position = transform.TransformPoint(local) };
                Vector3 side = transform.right * (local.x * size.x) + transform.up * (local.y * size.y);
                Vector3 through = player != null ? Vector3.Project(transform.position - player.position, transform.forward).normalized : transform.forward;
                p.velocity = through * Random.Range(4f, 17f) + side * Random.Range(0.6f, 2f) + Vector3.up * Random.Range(0f, 4f);
                p.rotation3D = Random.insideUnitSphere * 180f;
                p.startSize = Random.Range(0.08f, 0.4f);
                shards.Emit(p, 1);
            }
        }

        public void Restore()
        {
            _broken = 0f;
            _box.enabled = _pane.enabled = true;
        }

        void Update()
        {
            if (_broken <= 0f) return;
            _broken -= Time.deltaTime;
            if (_broken > 0f) return;
            if (player != null && Vector3.Distance(player.position, transform.position) < 9f) _broken = 0.5f;
            else Restore();
        }
    }
}
