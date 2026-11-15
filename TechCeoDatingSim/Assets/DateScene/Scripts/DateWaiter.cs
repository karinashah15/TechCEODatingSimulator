using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using TechCeoDatingSim.Shared;
using static TechCeoDatingSim.DateScene.HumanMuscles;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// A waiter: any humanoid character model, walked along a route and stood at a table, holding
    /// a little notepad (hands still) while he takes an order. The character pack has no walking or standing
    /// clips, so he's posed through Unity's humanoid muscles (the same walk as the date's).
    /// Made with <see cref="Spawn"/>.
    /// </summary>
    public class DateWaiter : MonoBehaviour
    {
        Animator m_Animator;
        HumanPoseHandler m_Handler;
        HumanPose m_Pose;
        float[] m_Stand, m_Muscles;
        Vector3 m_StandHips;
        Quaternion m_StandHipsRot;
        Transform m_Hips;
        float m_WorldScale = 4.255f;
        float m_WalkSpeed = 1.2f;
        const float k_TurnSpeed = 200f;
        float m_Cycle, m_Speed, m_WalkWeight, m_WalkTarget, m_LegLength, m_Stride;
        float m_StepCycle;   // m_Cycle when the last footstep check ran
        float m_Pad, m_PadTarget;
        Transform m_Notepad;
        bool m_Posing;

        /// <summary>While true he gets wherever he's walking to at once (for skipping ahead).</summary>
        public bool fastForward { get; set; }
        /// <summary>Walking speed multiplier (1 = his normal pace).</summary>
        public float pace { get; set; } = 1f;
        public Transform head => m_Animator != null ? m_Animator.GetBoneTransform(HumanBodyBones.Head) : transform;

        /// <summary>
        /// Puts a copy of <paramref name="prefab"/> (a humanoid model; <paramref name="avatar"/>
        /// is its avatar if the model doesn't have an Animator) at a spot, standing.
        /// <paramref name="standingClip"/> (optional) gives his standing posture.
        /// </summary>
        public static DateWaiter Spawn(GameObject prefab, Avatar avatar, AnimationClip standingClip, float scale,
                                       Vector3 position, Quaternion rotation, float worldScale, float walkSpeed)
        {
            if (prefab == null)
                return null;
            var go = Instantiate(prefab, position, rotation);
            go.name = "Waiter";
            go.transform.localScale = Vector3.one * scale;
            var animator = go.GetComponentInChildren<Animator>();
            if (animator == null)
                animator = go.AddComponent<Animator>();
            if (avatar != null)
                animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (animator.avatar == null || !animator.isHuman)
            {
                Debug.LogWarning($"Waiter: '{prefab.name}' needs a humanoid avatar to walk.", go);
                return go.AddComponent<DateWaiter>();
            }
            var waiter = go.AddComponent<DateWaiter>();
            waiter.Init(animator, standingClip, worldScale, walkSpeed);
            return waiter;
        }

        void Init(Animator animator, AnimationClip standingClip, float worldScale, float walkSpeed)
        {
            m_Animator = animator;
            m_WorldScale = worldScale;
            m_WalkSpeed = walkSpeed;
            var t = transform;
            m_Hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            m_Handler = new HumanPoseHandler(animator.avatar, animator.transform);

            // his stance: from the standing clip if there is one, otherwise his model's own pose
            if (standingClip != null)
            {
                var graph = PlayableGraph.Create("Waiter standing pose");
                var output = AnimationPlayableOutput.Create(graph, "Pose", animator);
                output.SetSourcePlayable(AnimationClipPlayable.Create(graph, standingClip));
                graph.Evaluate(0f);
                m_Handler.GetHumanPose(ref m_Pose);
                graph.Destroy();
            }
            else
                m_Handler.GetHumanPose(ref m_Pose);
            m_StandHips = t.InverseTransformPoint(m_Hips.position);
            m_StandHipsRot = Quaternion.Inverse(t.rotation) * m_Hips.rotation;
            m_Stand = (float[])m_Pose.muscles.Clone();
            NeutralStanding(m_Stand);
            m_Muscles = new float[m_Stand.Length];
            animator.enabled = false;

            m_LegLength = LegLength(animator, 0.85f * worldScale);
            m_Stride = StrideLength(m_LegLength);
            m_Notepad = MakeNotepad();
            m_Posing = true;
            ApplyPose();
        }

        void OnDestroy() => m_Handler?.Dispose();

        /// <summary>Holds his notepad up and writes (taking an order), or puts it away.</summary>
        public void SetTakingOrder(bool taking) => m_PadTarget = taking ? 1f : 0f;

        /// <summary>Walks through the points in order, stopping at the last.</summary>
        public IEnumerator WalkPath(IList<Vector3> points)
        {
            for (int i = 0; i < points.Count; i++)
                yield return WalkTo(points[i], i == points.Count - 1);
        }

        IEnumerator WalkTo(Vector3 target, bool stop)
        {
            var t = transform;
            target.y = t.position.y;
            float arrive = 0.04f * m_WorldScale;
            while (true)
            {
                float speed = m_WalkSpeed * pace * m_WorldScale;
                var to = target - t.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance <= arrive)
                    break;
                var direction = to / distance;
                var facing = Quaternion.LookRotation(direction, Vector3.up);
                if (fastForward)
                {
                    t.SetPositionAndRotation(target, facing);
                    m_Speed = 0f;
                    m_WalkTarget = 0f;
                    yield return null;
                    break;
                }
                float before = t.eulerAngles.y;
                t.rotation = Quaternion.RotateTowards(t.rotation, facing, k_TurnSpeed * Time.deltaTime);
                float turned = Mathf.Abs(Mathf.DeltaAngle(before, t.eulerAngles.y));
                // ease in and out of walking, slow right down for sharp turns, and halt where he stops
                float off = Quaternion.Angle(t.rotation, facing);
                float wanted = speed * Mathf.Clamp01((100f - off) / 70f);
                if (stop)
                    wanted *= Mathf.Clamp01(distance / (0.4f * m_WorldScale) + 0.2f);
                m_Speed = Mathf.MoveTowards(m_Speed, wanted, speed * 2.2f * Time.deltaTime);
                float step = Mathf.Min(distance, m_Speed * Time.deltaTime);
                t.position += direction * step;
                m_Cycle = Mathf.Repeat(m_Cycle + step / Mathf.Max(0.01f, m_Stride) + turned / 360f, 1f);
                m_WalkTarget = Mathf.Clamp01(m_Speed / speed * 1.6f + (turned > 0.01f ? 0.45f : 0f));
                yield return null;
            }
            if (stop)
            {
                m_Speed = 0f;
                m_WalkTarget = 0f;
            }
        }

        /// <summary>Turns on the spot to face a point.</summary>
        public IEnumerator TurnTowards(Vector3 point)
        {
            var t = transform;
            var to = point - t.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-6f)
                yield break;
            var target = Quaternion.LookRotation(to, Vector3.up);
            if (fastForward)
                t.rotation = target;
            while (Quaternion.Angle(t.rotation, target) > 0.5f)
            {
                float before = t.eulerAngles.y;
                t.rotation = Quaternion.RotateTowards(t.rotation, target, k_TurnSpeed * Time.deltaTime);
                m_Cycle = Mathf.Repeat(m_Cycle + Mathf.Abs(Mathf.DeltaAngle(before, t.eulerAngles.y)) / 360f, 1f);
                m_WalkTarget = 0.45f;
                yield return null;
            }
            t.rotation = target;
            m_WalkTarget = 0f;
        }

        void LateUpdate()
        {
            if (!m_Posing)
                return;
            m_WalkWeight = Mathf.MoveTowards(m_WalkWeight, m_WalkTarget, 3f * Time.deltaTime);
            m_Pad = Mathf.MoveTowards(m_Pad, m_PadTarget, 2.5f * Time.deltaTime);
            ApplyPose();
        }

        void ApplyPose()
        {
            System.Array.Copy(m_Stand, m_Muscles, m_Stand.Length);
            var hips = m_StandHips;
            var hipsRot = m_StandHipsRot;
            if (m_WalkWeight > 0.001f)
                Walk(m_Muscles, m_Cycle, m_WalkWeight, m_LegLength, transform.lossyScale.y, ref hips, ref hipsRot);
            // a footstep each time a foot comes down: twice a cycle
            float before = m_StepCycle;
            m_StepCycle = m_Cycle;
            if (m_WalkWeight > 0.3f && (m_Cycle < before || (before < 0.5f && m_Cycle >= 0.5f)))
                GameSound.EventAt("footstep", transform.position, "tile");
            float pad = Mathf.SmoothStep(0f, 1f, m_Pad);
            if (pad > 0.001f)
                Writing(pad);

            m_Pose.muscles = m_Muscles;
            m_Pose.bodyPosition = Vector3.zero;
            m_Pose.bodyRotation = Quaternion.identity;
            m_Handler.SetHumanPose(ref m_Pose);
            m_Hips.SetPositionAndRotation(transform.TransformPoint(hips), transform.rotation * hipsRot);
            PlaceNotepad(pad);
        }

        // Notepad held up in his left hand, pen hand over it, held still; looking down at it a little.
        void Writing(float w)
        {
            Blend(m_Muscles, "Left Arm Down-Up", -0.42f, w);
            Blend(m_Muscles, "Left Arm Front-Back", 0.42f, w);
            Blend(m_Muscles, "Left Arm Twist In-Out", 0.1f, w);
            Blend(m_Muscles, "Left Forearm Stretch", -0.15f, w);
            Blend(m_Muscles, "Left Forearm Twist In-Out", 0.55f, w);
            Blend(m_Muscles, "Right Arm Down-Up", -0.5f, w);
            Blend(m_Muscles, "Right Arm Front-Back", 0.4f, w);
            Blend(m_Muscles, "Right Arm Twist In-Out", -0.1f, w);
            Blend(m_Muscles, "Right Forearm Stretch", -0.05f, w);
            Blend(m_Muscles, "Right Forearm Twist In-Out", 0.3f, w);
            Blend(m_Muscles, "Head Nod Down-Up", -0.2f, w);
        }

        Transform MakeNotepad()
        {
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "Notepad";
            Destroy(pad.GetComponent<Collider>());
            pad.GetComponent<MeshRenderer>().sharedMaterial = PropMeshes.Lit(new Color(0.95f, 0.94f, 0.9f), 0.2f, 0f);
            pad.transform.localScale = new Vector3(0.08f, 0.11f, 0.008f) * m_WorldScale;
            pad.SetActive(false);
            return pad.transform;
        }

        // the pad sits in his left hand, tipped up toward his face
        void PlaceNotepad(float w)
        {
            if (m_Notepad == null)
                return;
            bool show = w > 0.5f;
            if (m_Notepad.gameObject.activeSelf != show)
                m_Notepad.gameObject.SetActive(show);
            if (!show)
                return;
            var left = m_Animator.GetBoneTransform(HumanBodyBones.LeftHand);
            var right = m_Animator.GetBoneTransform(HumanBodyBones.RightHand);
            var headBone = head;
            if (left == null || headBone == null)
                return;
            var at = right != null ? Vector3.Lerp(left.position, right.position, 0.25f) : left.position;
            var toFace = headBone.position - at;
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            // facing up and back toward his eyes, its top away from him
            var normal = Vector3.Slerp(Vector3.up, toFace.normalized, 0.5f);
            m_Notepad.SetPositionAndRotation(at, Quaternion.LookRotation(-normal, forward));
        }

        /// <summary>Removes him (and his notepad).</summary>
        public void Remove()
        {
            if (m_Notepad != null)
                Destroy(m_Notepad.gameObject);
            Destroy(gameObject);
        }
    }
}
