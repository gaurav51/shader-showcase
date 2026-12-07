using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShaderShowcase
{
    /// <summary>Plays whichever shot is active (shots butt against each other as hard cuts).</summary>
    public class ShowcaseShotMixer : PlayableBehaviour
    {
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            var rig = playerData as ShowcaseCinematicRig;
            if (rig == null) return;
            int n = playable.GetInputCount();
            for (int i = 0; i < n; i++)
            {
                if (playable.GetInputWeight(i) <= 0f) continue;
                var input = (ScriptPlayable<ShowcaseShotBehaviour>)playable.GetInput(i);
                input.GetBehaviour().Apply(rig, (float)input.GetTime(), (float)input.GetDuration());
                return;
            }
            rig.textAlpha = 0f;
        }
    }

    [TrackColor(0.45f, 0.85f, 1f)]
    [TrackClipType(typeof(ShowcaseShotClip))]
    [TrackBindingType(typeof(ShowcaseCinematicRig))]
    public class ShowcaseShotTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
            => ScriptPlayable<ShowcaseShotMixer>.Create(graph, inputCount);

        public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
        {
            // Lets Timeline preview restore the camera when you stop scrubbing.
            var rig = director != null ? director.GetGenericBinding(this) as ShowcaseCinematicRig : null;
            if (rig == null) return;
            foreach (var p in new[] { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
                                      "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" })
                driver.AddFromName<Transform>(rig.gameObject, p);
            driver.AddFromName<Camera>(rig.gameObject, "field of view");
            base.GatherProperties(director, driver);
        }
    }
}
