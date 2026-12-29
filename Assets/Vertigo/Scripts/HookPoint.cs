using System.Collections.Generic;
using UnityEngine;

namespace Vertigo
{
    /// <summary>Something the grapple can catch. Swells and brightens while it is the one a press would pick.</summary>
    public class HookPoint : MonoBehaviour
    {
        public static readonly List<HookPoint> All = new List<HookPoint>();

        public Renderer ring;
        [System.NonSerialized] public bool hot;
        float _heat;
        MaterialPropertyBlock _block;
        static readonly int Heat = Shader.PropertyToID("_Heat");

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (ring == null) return;
            _heat = Mathf.MoveTowards(_heat, hot ? 1f : 0f, Time.deltaTime * 6f);
            var cam = Camera.main;
            if (cam != null) ring.transform.rotation = Quaternion.LookRotation(ring.transform.position - cam.transform.position) * Quaternion.Euler(0f, 0f, Time.time * 40f);
            ring.transform.localScale = Vector3.one * (1f + 0.35f * _heat + 0.05f * Mathf.Sin(Time.time * 3f));
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(Heat, _heat);
            ring.SetPropertyBlock(_block);
        }
    }
}
