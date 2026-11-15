using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Gives a humanoid character a solid body: capsule colliders on the torso, head, arms and legs
    /// that follow the animation, on a kinematic Rigidbody. Thrown or held objects bump off her
    /// instead of passing through. Sizes come from her own bone lengths, so it fits any rig scale.
    /// The colliders are on the Ignore Raycast layer so they don't block the grab ray.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class DateBodyColliders : MonoBehaviour
    {
        const string k_Prefix = "Body Collider - ";
        // The XR grab/UI rays don't hit "Ignore Raycast", so her body never blocks pointing at
        // things on her side of the table, but it still physically stops thrown objects.
        const int k_BodyLayer = 2;

        Animator m_Animator;
        float m_Height;
        readonly List<Collider> m_Colliders = new List<Collider>();

        /// <summary>The body colliders built for her (empty if the rig isn't humanoid).</summary>
        public IReadOnlyList<Collider> bodyColliders => m_Colliders;

        void Awake()
        {
            m_Animator = GetComponent<Animator>();
            if (!m_Animator.isHuman)
            {
                Debug.LogWarning($"{name}: DateBodyColliders needs a Humanoid rig.", this);
                return;
            }

            if (!TryGetComponent(out Rigidbody rb))
                rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            // Replace any colliders placed by hand so there is one consistent set.
            foreach (var c in GetComponentsInChildren<Collider>(true))
                c.enabled = false;

            var thigh = Bone(HumanBodyBones.LeftUpperLeg);
            var knee = Bone(HumanBodyBones.LeftLowerLeg);
            if (thigh == null || knee == null)
                return;
            // A thigh is roughly a quarter of standing height.
            m_Height = Vector3.Distance(thigh.position, knee.position) / 0.245f;

            var chestEnd = Bone(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Segment(HumanBodyBones.Hips, HumanBodyBones.Spine, 0.095f, "Hips");
            Segment(HumanBodyBones.Spine, chestEnd, 0.09f, "Spine");
            Segment(chestEnd, HumanBodyBones.Neck, 0.095f, "Chest");
            Segment(HumanBodyBones.Neck, HumanBodyBones.Head, 0.035f, "Neck");
            Extend(HumanBodyBones.Head, HumanBodyBones.Neck, 0.13f, 0.065f, "Head");

            foreach (var left in new[] { true, false })
            {
                var side = left ? "Left " : "Right ";
                Segment(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                        left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, 0.03f, side + "Upper Arm");
                Segment(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                        left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, 0.026f, side + "Forearm");
                Extend(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                       left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, 0.09f, 0.025f, side + "Hand");
                Segment(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg,
                        left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg, 0.05f, side + "Thigh");
                Segment(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg,
                        left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot, 0.035f, side + "Shin");
                Segment(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot,
                        left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes, 0.028f, side + "Foot");
            }
        }

        Transform Bone(HumanBodyBones bone) => m_Animator.GetBoneTransform(bone);

        // Capsule from one bone to the next, attached to the first so it follows the animation.
        void Segment(HumanBodyBones from, HumanBodyBones to, float radius, string label)
        {
            var a = Bone(from);
            var b = Bone(to);
            if (a != null && b != null)
                Capsule(a, a.position, b.position, radius * m_Height, label);
        }

        // Capsule continuing past an end bone (head, hand) in the direction away from its parent.
        void Extend(HumanBodyBones bone, HumanBodyBones parent, float length, float radius, string label)
        {
            var a = Bone(bone);
            var p = Bone(parent);
            if (a == null || p == null)
                return;
            var dir = (a.position - p.position).normalized;
            Capsule(a, a.position, a.position + dir * length * m_Height, radius * m_Height, label);
        }

        void Capsule(Transform bone, Vector3 start, Vector3 end, float radius, string label)
        {
            var axis = end - start;
            var length = axis.magnitude;
            if (length < 1e-4f)
                return;

            var go = new GameObject(k_Prefix + label) { layer = k_BodyLayer };
            go.transform.SetPositionAndRotation((start + end) * 0.5f, Quaternion.FromToRotation(Vector3.up, axis / length));
            go.transform.SetParent(bone, true);

            // Collider sizes are local; undo whatever scale the bone chain carries.
            var scale = go.transform.lossyScale.y;
            if (Mathf.Approximately(scale, 0f))
                scale = 1f;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius / scale;
            capsule.height = (length + 2f * radius) / scale;
            m_Colliders.Add(capsule);
        }
    }
}
