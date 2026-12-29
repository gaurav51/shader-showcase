using UnityEngine;

namespace Vertigo
{
    /// <summary>
    /// A humanoid model's bones, measured once in its T or A pose, and the IK that moves them. The avatar uses it to
    /// plant feet and hands over the animation, the clip builder to pose the moves nobody recorded.
    /// </summary>
    public class RunnerSkeleton
    {
        public const float HipHeight = 0.947f;      // models are scaled so the hip joints are this high

        public readonly Transform[] bone = new Transform[(int)HumanBodyBones.LastBone];
        public readonly Vector3 hipsOffset;         // from between the hip joints to the hips bone
        public readonly float thigh, shin, upperArm, forearm, toeHeight;
        readonly Quaternion[] _rest = new Quaternion[(int)HumanBodyBones.LastBone], _restLocal = new Quaternion[(int)HumanBodyBones.LastBone];
        readonly Quaternion[] _straight = new Quaternion[(int)HumanBodyBones.LastBone];     // takes the rest direction of a limb to the axis the poses use
        readonly Vector3[] _curlAxis = new Vector3[(int)HumanBodyBones.LastBone];

        public Transform this[HumanBodyBones b] => bone[(int)b];

        public RunnerSkeleton(Animator model)
        {
            var t = model.transform;
            t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            for (int i = 0; i < bone.Length; i++)
            {
                _straight[i] = Quaternion.identity;
                if ((bone[i] = model.GetBoneTransform((HumanBodyBones)i)) == null) continue;
                _rest[i] = bone[i].rotation;
                _restLocal[i] = bone[i].localRotation;
                _curlAxis[i] = Quaternion.Inverse(_rest[i]) * Vector3.forward;
            }
            Vector3 P(HumanBodyBones b) => bone[(int)b].position;
            t.localScale *= HipHeight / P(HumanBodyBones.LeftUpperLeg).y;
            hipsOffset = P(HumanBodyBones.Hips) - (P(HumanBodyBones.LeftUpperLeg) + P(HumanBodyBones.RightUpperLeg)) * 0.5f;
            thigh = Vector3.Distance(P(HumanBodyBones.LeftUpperLeg), P(HumanBodyBones.LeftLowerLeg));
            shin = Vector3.Distance(P(HumanBodyBones.LeftLowerLeg), P(HumanBodyBones.LeftFoot));
            upperArm = Vector3.Distance(P(HumanBodyBones.LeftUpperArm), P(HumanBodyBones.LeftLowerArm));
            forearm = Vector3.Distance(P(HumanBodyBones.LeftLowerArm), P(HumanBodyBones.LeftHand));
            toeHeight = P(HumanBodyBones.LeftToes).y;
            for (int k = 0; k < 2; k++)
            {
                void Straighten(HumanBodyBones a, HumanBodyBones b, Vector3 axis) => _straight[(int)a + k] = Quaternion.FromToRotation(P(b + k) - P(a + k), axis);
                Vector3 outward = k == 0 ? Vector3.left : Vector3.right;
                Straighten(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, Vector3.down);
                Straighten(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, Vector3.down);
                Straighten(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, outward);
                Straighten(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, outward);
            }
        }

        /// <summary>Puts a bone where the turn would carry it from the rest pose.</summary>
        public void Turn(HumanBodyBones b, Quaternion turn) { if (bone[(int)b] != null) bone[(int)b].rotation = turn * _straight[(int)b] * _rest[(int)b]; }

        /// <summary>Points a limb, given the way it and its hint point in the pose the turns are relative to.</summary>
        public void Aim(HumanBodyBones b, Vector3 rest, Vector3 restHint, Vector3 to, Vector3 hint) =>
            Turn(b, Quaternion.LookRotation(to, hint) * Quaternion.Inverse(Quaternion.LookRotation(rest, restHint)));

        public void Curl(int hand, float degrees)
        {
            for (int i = 0; i < 12; i++)        // index to little, three joints each
            {
                int b = (int)(hand == 0 ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal) + i;
                if (bone[b] != null) bone[b].localRotation = _restLocal[b] * Quaternion.AngleAxis(hand == 0 ? degrees : -degrees, _curlAxis[b]);
            }
        }

        /// <summary>Middle joint of a two-bone chain. Pulls the end in when it is out of reach.</summary>
        public static Vector3 Bend(Vector3 a, ref Vector3 end, float l1, float l2, Vector3 pole)
        {
            Vector3 d = end - a;
            float len = Mathf.Clamp(d.magnitude, 0.12f, (l1 + l2) * 0.995f);
            Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.down;
            end = a + dir * len;
            float along = (l1 * l1 - l2 * l2 + len * len) / (2f * len);
            Vector3 side = Vector3.ProjectOnPlane(pole, dir).normalized;
            return a + dir * along + side * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
        }

        public void ReachLeg(int k, Vector3 target, Vector3 pole) => Reach(this[HumanBodyBones.LeftUpperLeg + k], this[HumanBodyBones.LeftLowerLeg + k], this[HumanBodyBones.LeftFoot + k], target, pole, thigh, shin);
        public void ReachArm(int k, Vector3 target, Vector3 pole) => Reach(this[HumanBodyBones.LeftUpperArm + k], this[HumanBodyBones.LeftLowerArm + k], this[HumanBodyBones.LeftHand + k], target, pole, upperArm, forearm);

        // Bends a limb that is already posed, keeping its own bending plane and twist, and the rotation of its end.
        static void Reach(Transform a, Transform b, Transform c, Vector3 target, Vector3 pole, float l1, float l2)
        {
            Quaternion end = c.rotation;
            Vector3 p = a.position, side = Vector3.ProjectOnPlane(b.position - p, target - p);
            Vector3 bent = Bend(p, ref target, l1, l2, side.sqrMagnitude > 4e-4f ? side : pole);
            a.rotation = Quaternion.FromToRotation(b.position - p, bent - p) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, target - b.position) * b.rotation;
            c.rotation = end;
        }
    }
}
