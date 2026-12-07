using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShaderShowcase
{
    /// <summary>One camera shot: an eased orbit/dolly around a pivot, plus its title card.</summary>
    [Serializable]
    public class ShowcaseShotBehaviour : PlayableBehaviour
    {
        public Vector3 pivot;
        public float yawFrom, yawTo;
        public float pitchFrom, pitchTo;
        public float distFrom = 8f, distTo = 6f;
        public float fovFrom = 50f, fovTo = 50f;
        [Tooltip("0 = lower third, 1 = big centred card")] public int titleStyle;
        public string title;
        [TextArea] public string subtitle;
        public string counter;
        public Color accent = new Color(0.45f, 0.85f, 1f);
        [Tooltip("Seconds of dip-from-black at the start / to black at the end")]
        public float fadeIn = 0.18f, fadeOut = 0.18f;

        public void Apply(ShowcaseCinematicRig rig, float time, float duration)
        {
            float t = duration > 0f ? Mathf.Clamp01(time / duration) : 0f;
            float e = Mathf.Lerp(t, t * t * (3f - 2f * t), 0.6f); // gentle ease
            float yaw = Mathf.LerpAngle(yawFrom, yawTo, e);
            float pitch = Mathf.Lerp(pitchFrom, pitchTo, e);
            float dist = Mathf.Lerp(distFrom, distTo, e);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            rig.transform.SetPositionAndRotation(pivot + rot * new Vector3(0f, 0f, -dist), rot);
            var cam = rig.GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = Mathf.Lerp(fovFrom, fovTo, e);

            rig.title = title;
            rig.subtitle = subtitle;
            rig.counter = counter;
            rig.style = titleStyle;
            rig.accent = accent;
            float inA = Mathf.SmoothStep(0f, 1f, (time - 0.35f) / 0.6f);
            float outA = Mathf.SmoothStep(0f, 1f, (duration - time - 0.1f) / 0.45f);
            rig.textAlpha = Mathf.Min(inA, outA);
            float bIn = fadeIn > 0f ? 1f - Mathf.Clamp01(time / fadeIn) : 0f;
            float bOut = fadeOut > 0f ? 1f - Mathf.Clamp01((duration - time) / fadeOut) : 0f;
            rig.blackAlpha = Mathf.Max(bIn, bOut);
        }
    }

    public class ShowcaseShotClip : PlayableAsset, ITimelineClipAsset
    {
        public ShowcaseShotBehaviour template = new ShowcaseShotBehaviour();
        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
            => ScriptPlayable<ShowcaseShotBehaviour>.Create(graph, template);
    }
}
