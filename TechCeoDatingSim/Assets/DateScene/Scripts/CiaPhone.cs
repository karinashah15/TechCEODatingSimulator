using System;
using TechCeoDatingSim.DateScene.UI;
using TechCeoDatingSim.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// A phone that turns up on the table in front of you, ringing: it buzzes on the table, glows,
    /// and plays a ringtone, with "Unknown number" on its screen. Pick it up to answer
    /// (<see cref="answered"/>); its screen then shows who's calling and how long you've been on.
    /// Made with <see cref="Create"/>.
    /// </summary>
    public class CiaPhone : MonoBehaviour
    {
        static readonly Color k_Glow = new Color(0.45f, 1f, 0.6f, 1f);
        static AudioClip s_Ring, s_Pickup;

        float m_WorldScale = 4.255f;
        XRGrabInteractable m_Grab;
        AudioSource m_Audio;
        Renderer m_GlowRenderer;
        Material m_GlowMaterial;
        TextMeshPro m_Top, m_Middle, m_Bottom;
        SpeechBubble m_Label;
        Vector3 m_RestPosition;
        Quaternion m_RestRotation;
        bool m_Resting = true;
        float m_AnsweredAt = -1f;
        string m_Caller = "CIA";
        string m_CallerLine = "Secure line";

        public event Action answered;
        public bool isAnswered => m_AnsweredAt >= 0f;

        /// <summary>
        /// Puts a ringing phone on the table in front of you. <paramref name="caller"/> and
        /// <paramref name="callerLine"/> show on its screen once it's answered.
        /// </summary>
        public static CiaPhone Create(TMP_FontAsset font, float worldScale, string caller, string callerLine)
        {
            var go = new GameObject("Your Phone (ringing)");
            go.transform.localScale = Vector3.one * worldScale;
            go.AddComponent<MeshFilter>().sharedMesh = PropMeshes.Phone();
            go.AddComponent<MeshRenderer>().sharedMaterials = PropMeshes.PhoneMaterials();
            var phone = go.AddComponent<CiaPhone>();
            phone.m_WorldScale = worldScale;
            phone.m_Caller = caller;
            phone.m_CallerLine = callerLine;
            phone.Build(font);
            return phone;
        }

        void Build(TMP_FontAsset font)
        {
            // a dark call screen
            var screen = new GameObject("Screen");
            screen.transform.SetParent(transform, false);
            screen.AddComponent<MeshFilter>().sharedMesh = PropMeshes.PhoneScreen();
            var screenRenderer = screen.AddComponent<MeshRenderer>();
            screenRenderer.sharedMaterial = PropMeshes.Unlit(new Color(0.03f, 0.07f, 0.06f));
            screenRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Top = Label("Top", font, 44f, 56f, 6f, FontStyles.Bold, new Color(0.45f, 1f, 0.6f));
            m_Middle = Label("Caller", font, 26f, 60f, 11f, FontStyles.Bold, Color.white);
            m_Bottom = Label("Hint", font, -55f, 56f, 5f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.7f));
            m_Top.text = "INCOMING CALL";
            m_Middle.text = "Unknown";
            m_Bottom.text = "Pick up to answer";

            // on the table in front of you
            Place();
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = PropMeshes.phoneBounds.center;
            box.size = PropMeshes.phoneBounds.size;
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            m_Grab = DateScenePhysics.MakeHoldable(gameObject, m_WorldScale);
            rb.isKinematic = true; // held still where it lies until it's picked up
            m_Grab.selectEntered.AddListener(OnGrabbed);
            m_Grab.selectExited.AddListener(OnReleased);
            m_RestPosition = transform.position;
            m_RestRotation = transform.rotation;

            m_GlowMaterial = PropMeshes.Outline(k_Glow);
            m_GlowRenderer = PutBack.MakeGlow(GetComponent<MeshFilter>(), 0.006f, m_WorldScale, m_GlowMaterial);
            if (m_GlowRenderer != null)
                m_GlowRenderer.enabled = true;

            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.clip = Ring();
            m_Audio.loop = true;
            m_Audio.spatialBlend = 1f;
            m_Audio.minDistance = 0.6f * m_WorldScale;
            m_Audio.maxDistance = 15f * m_WorldScale;
            m_Audio.volume = 0.7f;
            // the scene's Satie ring (it rings while the sound is in its cia_ringing state), else the made-up one
            if (GameSound.Has("cia_phone_answer"))
            {
                GameSound.Follow("cia_phone", transform);
                GameSound.State("cia_ringing");
            }
            else
                m_Audio.Play();

            m_Label = SpeechBubble.Create("Your phone", transform, 0.1f, font, m_WorldScale, k_Glow);
            m_Label.Say("It's ringing. Pick it up!", 1000f);
        }

        // A line of text lying on the display, centred across it at 'along' mm from the middle (toward the top).
        TextMeshPro Label(string name, TMP_FontAsset font, float along, float width, float height, FontStyles style, Color colour)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, PropMeshes.phoneScreenHeight + 0.0001f, along * 0.001f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.001f;
            var text = go.AddComponent<TextMeshPro>();
            if (font != null)
                text.font = font;
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 1f;
            text.fontSizeMax = 200f;
            text.fontStyle = style;
            text.color = colour;
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        // A little in front of you on the table and to one side of your plate, top pointing away from you.
        void Place()
        {
            var cam = Camera.main;
            var head = cam != null ? cam.transform.position : Vector3.zero;
            var forward = SeatedPlay.instance != null && SeatedPlay.instance.seatForward.sqrMagnitude > 0.5f
                ? SeatedPlay.instance.seatForward
                : Vector3.ProjectOnPlane(cam != null ? cam.transform.forward : Vector3.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 12f, 0f);
            float ws = m_WorldScale;
            var candidates = new[]
            {
                head + (forward * 0.3f + right * 0.14f) * ws,
                head + (forward * 0.3f - right * 0.14f) * ws,
                head + (forward * 0.36f + right * 0.24f) * ws,
                head + (forward * 0.36f - right * 0.24f) * ws,
                head + forward * (0.42f * ws),
            };
            foreach (var c in candidates)
                if (TryRestOnTable(c, rotation, out var rest))
                {
                    transform.SetPositionAndRotation(rest, rotation);
                    return;
                }
            // nowhere clear: on the table top in front of you anyway (never below it)
            float table = TableSurface.Height();
            var spot = candidates[0];
            spot.y = float.IsNaN(table) ? spot.y - 0.45f * ws : table;
            transform.SetPositionAndRotation(spot, rotation);
        }

        // Finds the table top under a point, and checks the phone fits there without touching anything.
        bool TryRestOnTable(Vector3 point, Quaternion rotation, out Vector3 rest)
        {
            rest = default;
            float ws = m_WorldScale;
            bool found = false;
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(point + Vector3.up * (0.1f * ws), Vector3.down, 1f * ws, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // the table itself, not the plates and cutlery on it
                if (hit.collider.attachedRigidbody != null || hit.point.y <= top)
                    continue;
                top = hit.point.y;
                found = true;
            }
            // only the table top itself (not a chair seat, or the floor where there's no table)
            if (!found || !TableSurface.IsTableHeight(top, ws))
                return false;
            rest = new Vector3(point.x, top, point.z);
            var size = PropMeshes.phoneBounds.size * ws;
            var centre = rest + Vector3.up * (size.y * 0.5f + 0.004f * ws);
            var half = new Vector3(size.x * 0.5f + 0.01f * ws, size.y * 0.5f, size.z * 0.5f + 0.01f * ws);
            foreach (var other in Physics.OverlapBox(centre, half, rotation, ~0, QueryTriggerInteraction.Ignore))
                if (other.attachedRigidbody != null)
                    return false;
            return true;
        }

        void Update()
        {
            if (isAnswered)
            {
                // how long you've been on the call
                int seconds = Mathf.FloorToInt(Time.time - m_AnsweredAt);
                m_Bottom.text = $"{seconds / 60:00}:{seconds % 60:00}";
                return;
            }
            // ringing: it buzzes against the table in bursts, and glows
            float t = Time.time % 2.6f;
            bool buzzing = t < 0.45f || (t > 0.65f && t < 1.1f);
            if (m_Resting)
            {
                float jitter = buzzing ? Mathf.Sin(Time.time * 95f) * 2.5f : 0f;
                transform.SetPositionAndRotation(m_RestPosition, m_RestRotation * Quaternion.Euler(0f, jitter, 0f));
            }
            if (m_GlowMaterial != null)
            {
                var colour = Color.Lerp(k_Glow * 0.4f, k_Glow, buzzing ? 1f : 0.5f + 0.5f * Mathf.Sin(Time.time * 4f));
                colour.a = 1f;
                m_GlowMaterial.color = colour;
                m_GlowMaterial.SetColor("_BaseColor", colour);
            }
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            m_Resting = false;
            if (isAnswered)
                return;
            m_AnsweredAt = Time.time;
            // the music drops right down for the call
            SceneMusic.Duck(0.3f, 1f);
            if (GameSound.Has("cia_phone_answer"))
            {
                // the ringing stops and the restaurant drops back for the call
                GameSound.State("call");
                GameSound.Event("cia_phone_answer", "cia_phone");
            }
            else
            {
                m_Audio.Stop();
                m_Audio.loop = false;
                m_Audio.PlayOneShot(Pickup(), 0.8f);
            }
            if (m_GlowRenderer != null)
                m_GlowRenderer.enabled = false;
            if (m_Label != null)
                m_Label.Stop();
            m_Top.text = m_CallerLine.ToUpperInvariant();
            m_Middle.text = m_Caller;
            m_Bottom.text = "00:00";
            if (args.interactorObject is XRBaseInputInteractor hand)
                hand.SendHapticImpulse(0.4f, 0.08f);
            answered?.Invoke();
        }

        // put down anywhere, it just drops
        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Grab.isSelected)
                return;
            if (TryGetComponent(out Rigidbody rb))
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.WakeUp();
            }
        }

        void OnDestroy()
        {
            if (m_Grab != null)
            {
                m_Grab.selectEntered.RemoveListener(OnGrabbed);
                m_Grab.selectExited.RemoveListener(OnReleased);
            }
            if (m_Label != null)
                Destroy(m_Label.gameObject);
        }

        // A bright electronic trill, twice, then quiet (2.6 seconds, looped), made on the spot.
        static AudioClip Ring()
        {
            if (s_Ring != null)
                return s_Ring;
            const int rate = 44100;
            int count = (int)(rate * 2.6f);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                bool on = t < 0.45f || (t > 0.65f && t < 1.1f);
                if (!on)
                    continue;
                // alternating between two notes, 20 times a second
                float f = ((int)(t * 20f) % 2 == 0) ? 1318.5f : 1661.2f;
                float local = t < 0.45f ? t : t - 0.65f;
                float envelope = Mathf.Clamp01(local / 0.01f) * Mathf.Clamp01((0.45f - local) / 0.02f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * 0.35f * envelope;
            }
            s_Ring = AudioClip.Create("Ringtone", count, 1, rate, false);
            s_Ring.SetData(data, 0);
            return s_Ring;
        }

        // a soft click as the call connects
        static AudioClip Pickup()
        {
            if (s_Pickup != null)
                return s_Pickup;
            const int rate = 44100;
            int count = (int)(rate * 0.15f);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                data[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 30f) * 0.4f;
            }
            s_Pickup = AudioClip.Create("Call Connected", count, 1, rate, false);
            s_Pickup.SetData(data, 0);
            return s_Pickup;
        }
    }
}
