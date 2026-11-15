using System.Collections.Generic;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The sounds of the things on the table, made on the spot (the project has no recordings of
    /// them): a wine glass's ring, a plate's clack, cutlery's clink, a full bottle's dull knock, a
    /// light tap, the tinkle of a shard, and glass or china smashing. Each is built from a few
    /// ringing tones (the object's own pitches, dying away at their own rates) and a burst of
    /// noise for the hit itself, in a few variations so repeats don't sound identical.
    /// <see cref="DropSound"/> and <see cref="Breakable"/> play them.
    /// </summary>
    public static class PropSounds
    {
        public enum Kind { Tap, Glass, Ceramic, Metal, Bottle, Shard, ShatterGlass, ShatterCeramic }

        /// <summary>How loud all of these are (0-1). Turn it down if the table is too loud.</summary>
        public static float volume = 0.8f;

        const int k_Rate = 44100;
        const int k_Variants = 4;
        const int k_MaxVoices = 12;   // at once (a smash throws a lot of shards)

        static readonly Dictionary<Kind, AudioClip[]> s_Clips = new Dictionary<Kind, AudioClip[]>();
        static readonly float[] s_FreeAt = new float[k_MaxVoices];

        /// <summary>The knock for what something's made of (glass, other:ceramic, metal, other:bottle, shard; anything else taps).</summary>
        public static Kind KnockFor(string material)
        {
            switch (material)
            {
                case "glass": return Kind.Glass;
                case "other:ceramic": return Kind.Ceramic;
                case "metal": return Kind.Metal;
                case "other:bottle": return Kind.Bottle;
                case "shard": return Kind.Shard;
                default: return Kind.Tap;
            }
        }

        /// <summary>The smash for what something's made of (china for other:ceramic, else glass).</summary>
        public static Kind ShatterFor(string material) => material == "other:ceramic" ? Kind.ShatterCeramic : Kind.ShatterGlass;

        /// <summary>Plays one at a point in the scene. <paramref name="loudness"/> 0-1 (how hard it hit).</summary>
        public static void Play(Kind kind, Vector3 position, float loudness, float worldScale)
        {
            int slot = FreeSlot();
            if (slot < 0)
                return;
            var clips = Clips(kind);
            var clip = clips[Random.Range(0, clips.Length)];
            float pitch = Random.Range(0.94f, 1.06f);
            var go = new GameObject($"{kind} (sound)");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = Mathf.Clamp01(loudness) * Gain(kind) * volume;
            source.pitch = pitch;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 0.5f * worldScale;
            source.maxDistance = 25f * worldScale;
            source.Play();
            float length = clip.length / pitch + 0.1f;
            s_FreeAt[slot] = Time.realtimeSinceStartup + length;
            Object.Destroy(go, length);
        }

        static AudioClip s_Alert;

        /// <summary>
        /// A short "you've been spotted!" sting (a low hit under two sharp rising notes), played
        /// flat in your ears, not from anywhere in the room.
        /// </summary>
        public static void PlayAlert()
        {
            if (s_Alert == null)
            {
                var d = new float[(int)(k_Rate * 0.9f)];
                // the hit
                Ring(d, 70f, 1f, 9f);
                Ring(d, 140f, 0.5f, 14f);
                var rng = new System.Random(5);
                Noise(d, rng, 0.6f, 30f, 0.25f, 0f);
                // two bright, buzzy notes, the second higher
                foreach (var (start, f) in new[] { (0f, 988f), (0.11f, 1480f) })
                    for (int h = 1; h <= 5; h += 2)
                        Ring(d, f * h, 0.55f / h, 7f, start);
                Normalise(d, 0.9f);
                s_Alert = AudioClip.Create("Alert", d.Length, 1, k_Rate, false);
                s_Alert.SetData(d, 0);
            }
            var go = new GameObject("Alert (sound)");
            var source = go.AddComponent<AudioSource>();
            source.clip = s_Alert;
            source.spatialBlend = 0f;
            source.volume = Mathf.Clamp01(volume * 1.1f);
            source.Play();
            Object.Destroy(go, s_Alert.length + 0.1f);
        }

        static AudioClip s_Pour;

        /// <summary>
        /// A drink being poured, as a seamless loop (a soft rush with little bubbles in it). Play it
        /// looping on the bottle while it pours; raise the pitch as the glass fills.
        /// </summary>
        public static AudioClip PourLoop()
        {
            if (s_Pour != null)
                return s_Pour;
            const float seconds = 2f, overlap = 0.1f;
            int n = (int)(k_Rate * seconds), extra = (int)(k_Rate * overlap);
            var d = new float[n + extra];
            var rng = new System.Random(77);
            float low = 0f, bottom = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                // the stream: a gentle, slightly wobbling rush of filtered noise
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (x - low) * 0.18f;
                bottom += (low - bottom) * 0.02f;
                float wobble = 0.75f + 0.25f * Mathf.Sin(i * 2f * Mathf.PI * 3.1f / k_Rate) * Mathf.Sin(i * 2f * Mathf.PI * 0.7f / k_Rate);
                d[i] += (low - bottom) * 0.6f * wobble;
            }
            // little bubbles: short rising blips
            int bubbles = (int)(seconds * 14f);
            for (int b = 0; b < bubbles; b++)
            {
                int start = rng.Next(0, n);
                float f0 = Range(rng, 350f, 900f), amp = Range(rng, 0.15f, 0.4f);
                float phase = 0f;
                for (int i = 0; i < k_Rate / 25 && start + i < d.Length; i++)
                {
                    float t = i / (float)k_Rate;
                    phase += 2f * Mathf.PI * f0 * (1f + 18f * t) / k_Rate;
                    d[start + i] += amp * Mathf.Sin(phase) * Mathf.Exp(-t * 70f) * Mathf.Min(1f, t / 0.002f);
                }
            }
            // fold the tail over the start so it loops without a click
            var loop = new float[n];
            for (int i = 0; i < n; i++)
                loop[i] = d[i];
            for (int i = 0; i < extra; i++)
            {
                float k = i / (float)extra;
                loop[i] = d[n + i] * (1f - k) + d[i] * k;
            }
            Normalise(loop, 0.8f);
            s_Pour = AudioClip.Create("Pour", n, 1, k_Rate, false);
            s_Pour.SetData(loop, 0);
            return s_Pour;
        }

        static int FreeSlot()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < s_FreeAt.Length; i++)
                if (s_FreeAt[i] <= now || s_FreeAt[i] > now + 5f)
                    return i;
            return -1;
        }

        // some are meant to be quieter than others (the clips themselves are all evened out)
        static float Gain(Kind kind)
        {
            switch (kind)
            {
                case Kind.Shard: return 0.4f;
                case Kind.Tap: return 0.6f;
                case Kind.ShatterGlass:
                case Kind.ShatterCeramic: return 1f;
                default: return 0.85f;
            }
        }

        static AudioClip[] Clips(Kind kind)
        {
            if (s_Clips.TryGetValue(kind, out var clips) && clips[0] != null)
                return clips;
            clips = new AudioClip[k_Variants];
            for (int v = 0; v < k_Variants; v++)
            {
                var rng = new System.Random((int)kind * 101 + v * 7 + 1);
                var data = Make(kind, rng);
                Normalise(data, 0.9f);
                clips[v] = AudioClip.Create($"{kind} {v + 1}", data.Length, 1, k_Rate, false);
                clips[v].SetData(data, 0);
            }
            s_Clips[kind] = clips;
            return clips;
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static float[] Make(Kind kind, System.Random rng)
        {
            switch (kind)
            {
                case Kind.Glass:
                {
                    // a thin wine glass: a high, bell-like ring over a little knock on the table
                    var d = new float[(int)(k_Rate * 0.7f)];
                    float f = Range(rng, 1900f, 2700f);
                    Ring(d, f, 1f, 9f);
                    Ring(d, f * 2.32f, 0.55f, 14f);
                    Ring(d, f * 4.25f, 0.3f, 22f);
                    Ring(d, f * 6.63f, 0.15f, 30f);
                    Ring(d, Range(rng, 200f, 240f), 0.25f, 60f);
                    Noise(d, rng, 0.35f, 400f, 1f, 0.3f);
                    return d;
                }
                case Kind.Ceramic:
                {
                    // a plate set down: a short clack with a hard, dead ring and the table's thud
                    var d = new float[(int)(k_Rate * 0.3f)];
                    float f = Range(rng, 850f, 1250f);
                    Ring(d, f, 0.8f, 35f);
                    Ring(d, f * 1.59f, 0.6f, 45f);
                    Ring(d, f * 2.31f, 0.45f, 55f);
                    Ring(d, f * 3.6f, 0.25f, 70f);
                    Ring(d, Range(rng, 120f, 145f), 0.5f, 45f);
                    Noise(d, rng, 0.6f, 180f, 0.35f, 0.05f);
                    return d;
                }
                case Kind.Metal:
                {
                    // a fork or knife: a bright, high clink (a little metal bar's tones)
                    var d = new float[(int)(k_Rate * 0.55f)];
                    float f = Range(rng, 2200f, 3400f);
                    Ring(d, f, 1f, 14f);
                    Ring(d, f * 2.76f, 0.6f, 18f);
                    Ring(d, f * 5.4f, 0.35f, 26f);
                    Ring(d, f * 8.93f, 0.2f, 34f);
                    Noise(d, rng, 0.3f, 600f, 1f, 0.4f);
                    return d;
                }
                case Kind.Bottle:
                {
                    // a full glass bottle: a heavy, dull knock with a low glassy ring
                    var d = new float[(int)(k_Rate * 0.45f)];
                    Ring(d, Range(rng, 160f, 220f), 0.9f, 35f);
                    float f = Range(rng, 650f, 900f);
                    Ring(d, f, 0.45f, 18f);
                    Ring(d, f * 2.05f, 0.25f, 25f);
                    Ring(d, f * 3.3f, 0.12f, 35f);
                    Noise(d, rng, 0.35f, 150f, 0.25f, 0f);
                    return d;
                }
                case Kind.Shard:
                {
                    // a little piece of glass or china landing: a tiny, high tick
                    var d = new float[(int)(k_Rate * 0.2f)];
                    float f = Range(rng, 3500f, 6000f);
                    Ring(d, f, 0.7f, 40f);
                    Ring(d, f * 2.4f, 0.35f, 60f);
                    Noise(d, rng, 0.4f, 700f, 1f, 0.5f);
                    return d;
                }
                case Kind.ShatterGlass:
                    return Smash(rng, 1.1f, 2500f, 8000f, 25f, 60f, 45, 18f, 1f, 0f);
                case Kind.ShatterCeramic:
                    return Smash(rng, 0.9f, 1200f, 4500f, 45f, 90f, 35, 22f, 0.5f, 0.6f);
                default:
                {
                    // something light (or food) on the table: a soft, short tap
                    var d = new float[(int)(k_Rate * 0.18f)];
                    Ring(d, Range(rng, 260f, 380f), 0.5f, 60f);
                    Noise(d, rng, 0.8f, 250f, 0.3f, 0f);
                    return d;
                }
            }
        }

        // A smash: the crash itself, then a scatter of pieces ringing and landing, thinning out.
        static float[] Smash(System.Random rng, float seconds, float lowPing, float highPing, float fastDecay, float slowDecay,
                             int pieces, float crashDecay, float crashBright, float thud)
        {
            var d = new float[(int)(k_Rate * seconds)];
            Noise(d, rng, 1f, crashDecay, crashBright, 0.1f);
            Noise(d, rng, 0.5f, crashDecay * 2f, 0.3f, 0f);
            if (thud > 0f)
                Ring(d, 110f, thud, 25f);
            for (int i = 0; i < pieces; i++)
            {
                float r = (float)rng.NextDouble();
                float start = 0.65f * seconds * r * r;   // most of them early
                float fade = 1f - start / seconds;
                Ring(d, Range(rng, lowPing, highPing), Range(rng, 0.15f, 0.6f) * fade, Range(rng, fastDecay, slowDecay), start);
            }
            for (int i = 0; i < pieces * 2 / 3; i++)
                Noise(d, rng, 0.25f * Range(rng, 0.3f, 1f), 800f, 1f, 0.3f, Range(rng, 0.05f, 0.8f * seconds));
            return d;
        }

        // A tone dying away: one of the object's own pitches.
        static void Ring(float[] d, float freq, float amp, float decay, float start = 0f)
        {
            int from = (int)(start * k_Rate);
            float w = 2f * Mathf.PI * freq / k_Rate;
            for (int i = from; i < d.Length; i++)
            {
                float t = (i - from) / (float)k_Rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.0005f);
                if (env < 0.0005f && t > 0.01f)
                    break;
                d[i] += amp * env * Mathf.Sin(w * (i - from));
            }
        }

        // A burst of noise: the hit itself. lowpass 1 = bright, smaller = duller; highpass > 0 thins out the bottom.
        static void Noise(float[] d, System.Random rng, float amp, float decay, float lowpass, float highpass, float start = 0f)
        {
            int from = (int)(start * k_Rate);
            float low = 0f, bottom = 0f;
            for (int i = from; i < d.Length; i++)
            {
                float t = (i - from) / (float)k_Rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Min(1f, t / 0.0003f);
                if (env < 0.0005f && t > 0.005f)
                    break;
                float x = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (x - low) * Mathf.Clamp01(lowpass);
                bottom += (low - bottom) * highpass;
                d[i] += amp * env * (low - bottom);
            }
        }

        static void Normalise(float[] d, float peak)
        {
            float max = 0f;
            foreach (float s in d)
                max = Mathf.Max(max, Mathf.Abs(s));
            if (max < 1e-6f)
                return;
            float k = peak / max;
            for (int i = 0; i < d.Length; i++)
                d[i] *= k;
        }
    }
}
