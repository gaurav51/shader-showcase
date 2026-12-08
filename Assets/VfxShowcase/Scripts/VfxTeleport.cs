using UnityEngine;

namespace VfxShowcase
{
    /// <summary>
    /// Drives the Dissolve shader's _Progress from a curve synced to a looping particle system, and
    /// keeps a ring emitter glued to the dissolve front: it rides up and down at the cut height, takes
    /// the figure's radius there, and only emits while the front is moving, so motes stream off exactly
    /// where the figure is coming apart (or knitting back together).
    /// </summary>
    public class VfxTeleport : MonoBehaviour
    {
        public Renderer target;
        public ParticleSystem sync;
        public float period = 7f;
        public AnimationCurve progress = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Must match the Dissolve material")]
        public float height = 2.2f;
        public float noiseAmp = 0.25f;
        public float edgeWidth = 0.08f;

        [Header("Edge emitter")]
        public ParticleSystem edgeEmitter;
        public float edgeRate = 260f;
        public AnimationCurve radiusAtHeight = AnimationCurve.Constant(0f, 1f, 0.4f);

        static readonly int ProgressId = Shader.PropertyToID("_Progress");
        MaterialPropertyBlock _mpb;
        float _last;

        void Awake() { _mpb = new MaterialPropertyBlock(); }

        void LateUpdate()
        {
            float t = sync != null ? sync.time : Time.time % period;
            float p = Mathf.Clamp01(progress.Evaluate(t));

            target.GetPropertyBlock(_mpb);
            _mpb.SetFloat(ProgressId, p);
            target.SetPropertyBlock(_mpb);

            if (edgeEmitter == null) return;
            float thr = Mathf.Lerp(-noiseAmp - edgeWidth, 1f + noiseAmp, p);
            float h01 = Mathf.Clamp01(thr);
            edgeEmitter.transform.position = target.transform.position + Vector3.up * (h01 * height);
            var shape = edgeEmitter.shape;
            shape.radius = Mathf.Max(0.05f, radiusAtHeight.Evaluate(h01));
            bool moving = Mathf.Abs(p - _last) > 1e-4f && p > 0.001f && p < 0.999f;
            var em = edgeEmitter.emission;
            em.rateOverTimeMultiplier = moving ? edgeRate : 0f;
            _last = p;
        }
    }
}
