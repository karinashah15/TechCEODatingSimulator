using System;
using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Posing a humanoid by hand through Unity's muscle space (for characters with no clips for
    /// what they're doing): looking muscles up by name, a relaxed standing pose, and a walk cycle
    /// (hips, knees, ankles, arm swing, and a bob and sway of the body) whose stride matches the
    /// legs, so the feet don't slide. Used for the date getting up and walking, and the waiter.
    /// </summary>
    public static class HumanMuscles
    {
        // ---- walk cycle (one cycle = a step with each foot; 0 = left heel touching down)
        // hip flexion (degrees forward) at heel strike and toe-off; stance is the first 58% of the cycle
        public const float k_HipStrike = 24f, k_HipToeOff = -12f, k_Stance = 0.58f;

        static Dictionary<string, int> s_MuscleIndex;

        /// <summary>How far one walk cycle (a step with each foot) carries a body with legs this long.</summary>
        // the planted foot travels L(sin strike + sin toe-off) under the body during the stance part of the cycle
        public static float StrideLength(float legLength) =>
            legLength * (Mathf.Sin(k_HipStrike * Mathf.Deg2Rad) + Mathf.Sin(-k_HipToeOff * Mathf.Deg2Rad)) / k_Stance;

        /// <summary>Length of the left leg (hip to ankle), in world units.</summary>
        public static float LegLength(Animator animator, float fallback)
        {
            var thigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var knee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            return thigh != null && knee != null && foot != null
                ? Vector3.Distance(thigh.position, knee.position) + Vector3.Distance(knee.position, foot.position)
                : fallback;
        }

        // A relaxed standing pose: straight legs, arms hanging at the sides, head level.
        public static void NeutralStanding(float[] m)
        {
            foreach (var s in new[] { "Left", "Right" })
            {
                Set(m, $"{s} Upper Leg Front-Back", 0.6f);
                Set(m, $"{s} Upper Leg In-Out", 0.06f);
                Set(m, $"{s} Upper Leg Twist In-Out", 0f);
                Set(m, $"{s} Lower Leg Stretch", 0.95f);
                Set(m, $"{s} Lower Leg Twist In-Out", 0f);
                Set(m, $"{s} Foot Up-Down", 0f);
                Set(m, $"{s} Foot Twist In-Out", 0f);
                Set(m, $"{s} Toes Up-Down", 0f);
                Set(m, $"{s} Shoulder Down-Up", 0f);
                Set(m, $"{s} Shoulder Front-Back", 0f);
                Set(m, $"{s} Arm Down-Up", -0.78f);
                Set(m, $"{s} Arm Front-Back", -0.08f);
                Set(m, $"{s} Arm Twist In-Out", 0.3f);
                Set(m, $"{s} Forearm Stretch", 0.7f);
                Set(m, $"{s} Forearm Twist In-Out", 0.2f);
                Set(m, $"{s} Hand Down-Up", 0f);
                Set(m, $"{s} Hand In-Out", 0f);
            }
            foreach (var part in new[] { "Spine", "Chest", "UpperChest" })
            {
                Set(m, $"{part} Left-Right", 0f);
                Set(m, $"{part} Twist Left-Right", 0f);
            }
            Set(m, "Spine Front-Back", 0.04f);
            foreach (var n in new[] { "Neck Nod Down-Up", "Neck Tilt Left-Right", "Neck Turn Left-Right",
                                      "Head Nod Down-Up", "Head Tilt Left-Right", "Head Turn Left-Right" })
                Set(m, n, 0f);
        }

        /// <summary>
        /// Lays the walk cycle (at <paramref name="cycle"/>, 0-1) over a standing pose with weight w,
        /// and moves the hips (in the character's own space) to match. scaleY is the character's
        /// world scale (its lossyScale.y), so the bob and sway come out the right size.
        /// </summary>
        public static void Walk(float[] m, float cycle, float w, float legLength, float scaleY, ref Vector3 hips, ref Quaternion hipsRot)
        {
            float left = cycle, right = Mathf.Repeat(cycle + 0.5f, 1f);
            Leg(m, "Left", left, w);
            Leg(m, "Right", right, w);

            // arms swing with the opposite leg, elbows bending a little more on the way forward
            float swing = Mathf.Cos(left * Mathf.PI * 2f);
            Blend(m, "Left Arm Front-Back", -0.08f + 0.2f * swing, w);
            Blend(m, "Right Arm Front-Back", -0.08f - 0.2f * swing, w);
            Blend(m, "Left Forearm Stretch", 0.7f - 0.16f * Mathf.Max(0f, -swing), w);
            Blend(m, "Right Forearm Stretch", 0.7f - 0.16f * Mathf.Max(0f, swing), w);

            // the hips turn with the leading leg and the chest turns against them
            float yaw = 4f * swing * w;
            Blend(m, "Spine Twist Left-Right", -0.1f * swing, w);
            Blend(m, "Chest Twist Left-Right", -0.08f * swing, w);
            Blend(m, "Spine Front-Back", -0.02f, w);

            // body lowest with both feet down, highest passing over the planted foot,
            // and shifting over whichever foot is planted
            float scale = Mathf.Max(0.01f, scaleY);
            float phase = left * Mathf.PI * 2f;
            float bob = -0.045f * legLength * (1f + Mathf.Cos(2f * phase)) * 0.5f;
            float sway = -0.022f * legLength * Mathf.Sin(phase);
            hips += new Vector3(sway, bob, 0f) * (w / scale);
            hipsRot = Quaternion.AngleAxis(yaw, Vector3.up) * hipsRot;
        }

        /// <summary>One leg through the walk cycle (u, 0-1), with weight w.</summary>
        public static void Leg(float[] m, string side, float u, float w)
        {
            // hip: swings forward and back; knee: a small give as the foot lands, a big bend to
            // swing through; ankle: rolls over the foot and pushes off
            float hip = u < k_Stance
                ? Mathf.Lerp(k_HipStrike, k_HipToeOff, u / k_Stance)
                : Mathf.Lerp(k_HipToeOff, k_HipStrike, Mathf.SmoothStep(0f, 1f, (u - k_Stance) / (1f - k_Stance)));
            float knee = 4f + 12f * Bump(u, 0.14f, 0.12f) + 56f * Bump(u, 0.73f, 0.24f);
            float ankle = 6f * Bump(u, 0.06f, 0.07f) - 8f * Bump(u, 0.4f, 0.18f) + 15f * Bump(u, 0.62f, 0.09f) - 4f * Bump(u, 0.85f, 0.12f);

            // degrees to muscle: (measured from her seated and standing poses) straight = 0.6
            // hip / 0.95 knee, and a 90 degree bend moves them by 1.1 / 0.85
            Blend(m, $"{side} Upper Leg Front-Back", 0.6f - hip * (1.1f / 90f), w);
            Blend(m, $"{side} Lower Leg Stretch", 0.95f - knee * (0.85f / 90f), w);
            Blend(m, $"{side} Foot Up-Down", ankle / 50f, w);
        }

        // a smooth bump (raised cosine) centred on c, half-width h, wrapping around the cycle
        public static float Bump(float u, float c, float h)
        {
            float d = Mathf.Abs(Mathf.Repeat(u - c + 0.5f, 1f) - 0.5f);
            if (d >= h)
                return 0f;
            float k = Mathf.Cos(d / h * Mathf.PI * 0.5f);
            return k * k;
        }

        public static int Muscle(string name)
        {
            if (s_MuscleIndex == null)
            {
                s_MuscleIndex = new Dictionary<string, int>(StringComparer.Ordinal);
                var names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length; i++)
                    s_MuscleIndex[names[i]] = i;
            }
            return s_MuscleIndex.TryGetValue(name, out int index) ? index : -1;
        }

        public static void Set(float[] m, string name, float value)
        {
            int i = Muscle(name);
            if (i >= 0 && i < m.Length)
                m[i] = value;
        }

        public static void Add(float[] m, string name, float value)
        {
            int i = Muscle(name);
            if (i >= 0 && i < m.Length)
                m[i] = Mathf.Clamp(m[i] + value, -1f, 1f);
        }

        public static void Blend(float[] m, string name, float value, float weight)
        {
            int i = Muscle(name);
            if (i >= 0 && i < m.Length)
                m[i] = Mathf.Lerp(m[i], Mathf.Clamp(value, -1f, 1f), weight);
        }
    }
}
