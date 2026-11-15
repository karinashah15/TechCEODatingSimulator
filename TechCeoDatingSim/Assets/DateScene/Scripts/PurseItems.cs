using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The things in her purse, built in code (the project has no models for them): a driver's
    /// license, British banknotes, a note written in Italian, a pack of gum, a lipstick, a hair
    /// tie and a photo of her childhood home. Each is made at real-world size in metres (scaled up
    /// by the world scale), with its own box collider; the caller adds physics and grabbing.
    /// Lettering is real text, so it stays sharp up close.
    /// </summary>
    public static class PurseItems
    {
        public enum Kind
        {
            Prefab,
            DriversLicense,
            Money,
            Note,
            Gum,
            Lipstick,
            HairTie,
            Photo,
        }

        public const string DefaultName = "Emily Smith";
        // "Meeting on Thursday at 21:00. Tell no one."
        public const string DefaultNote = "Incontro gioved\u00EC alle 21:00.\nNon dirlo a nessuno.";
        public const string DefaultCaption = "Home - Geneva, Switzerland";

        const string k_FontResource = "Fonts & Materials/LiberationSans SDF - Fallback";

        /// <summary>Whether an item of this kind lies flat (cards, paper), so it should come out standing up, face toward you.</summary>
        public static bool IsFlat(Kind kind) => kind != Kind.Lipstick && kind != Kind.Prefab;

        /// <summary>
        /// Builds an item. <paramref name="text"/> is its writing, where it has any (the name on
        /// the license, the note, the photo's caption). <paramref name="size"/> scales it up from
        /// real life, so its print is easier to read in the headset.
        /// </summary>
        public static GameObject Create(Kind kind, string text, float worldScale, TMP_FontAsset font, float size = 1f)
        {
            if (font == null)
                font = Resources.Load<TMP_FontAsset>(k_FontResource);
            GameObject go;
            switch (kind)
            {
                case Kind.DriversLicense: go = License(string.IsNullOrWhiteSpace(text) ? DefaultName : text, worldScale, font); break;
                case Kind.Money: go = Money(worldScale, font); break;
                case Kind.Note: go = Note(string.IsNullOrWhiteSpace(text) ? DefaultNote : text, worldScale, font); break;
                case Kind.Gum: go = Gum(worldScale, font); break;
                case Kind.Lipstick: go = Lipstick(worldScale); break;
                case Kind.HairTie: go = HairTie(worldScale); break;
                case Kind.Photo: go = Photo(string.IsNullOrWhiteSpace(text) ? DefaultCaption : text, worldScale, font); break;
                default: return null;
            }
            go.transform.localScale *= Mathf.Max(0.1f, size);
            return go;
        }

        // ------------------------------------------------------------------ driver's license

        static GameObject License(string fullName, float ws, TMP_FontAsset font)
        {
            const float w = 0.0856f, h = 0.054f, thick = 0.00076f;
            var go = Card("Her Driving Licence", w, h, thick, 0.003f, ws,
                PropMeshes.Lit(new Color(0.95f, 0.95f, 0.96f), 0.6f, 0f),
                Textured(LicenseFront(), 0.65f),
                Textured(LicenseBack(), 0.4f));

            SplitName(fullName, out string first, out string last);
            var ink = new Color(0.07f, 0.05f, 0.1f);
            var label = new Color(0.5f, 0.15f, 0.32f);
            // front (sizes and positions in millimetres from the card's centre; +z is up the card).
            // A UK licence that matches her cover story exactly: nothing on it gives her away.
            Text(go, font, "DRIVING LICENCE", 0f, 22.4f, 74f, 5.8f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Text(go, font, "UNITED KINGDOM", 0f, 17.2f, 60f, 3f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            Field(go, font, "1.", last.ToUpperInvariant(), 10.6f, 4.6f, label, ink, true);
            Field(go, font, "2.", first.ToUpperInvariant(), 5.3f, 4.6f, label, ink, true);
            // a clue: two days off the birthday she tells you (14 June 1998)
            Field(go, font, "3.", "16.06.1998  UNITED KINGDOM", 0.6f, 3.4f, label, ink, true);
            Field(go, font, "4b.", "02.07.2031", -3.9f, 3.4f, label, ink, true);
            Field(go, font, "5.", LicenceNumber(first, last), -8.5f, 3.8f, label, ink, true);
            Field(go, font, "8.", "12 LINDEN COURT, LONDON", -13.1f, 3.4f, label, ink, true);
            Field(go, font, "9.", "B", -17.6f, 3.4f, label, ink, true);
            Text(go, font, fullName, -29.5f, -16.4f, 24f, 4.6f, new Color(0.06f, 0.08f, 0.32f), FontStyles.Italic, TextAlignmentOptions.Center);
            // back
            var back = Text(go, font, "This licence remains the property of the issuing authority. If found, please return it.",
                0f, -18f, 72f, 8f, ink, FontStyles.Bold, TextAlignmentOptions.Center, back: true);
            back.textWrappingMode = TextWrappingModes.Normal;
            back.fontSizeMax = 32f;
            return go;
        }

        // A UK-format licence number for a woman born 16 June 1998 (the date printed on the
        // licence): SMITH 9 56 16 8 E9 9 AB
        // (surname, decade, month + 50 for women, day, year, initials, a digit, check letters)
        static string LicenceNumber(string first, string last)
        {
            var surname = (last.ToUpperInvariant() + "99999").Substring(0, 5);
            char initial = first.Length > 0 ? char.ToUpperInvariant(first[0]) : '9';
            return $"{surname}956168{initial}99AB";
        }

        static void SplitName(string full, out string first, out string last)
        {
            var parts = full.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            first = parts.Length > 0 ? parts[0] : full;
            last = parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : "";
        }

        // one line of the licence's details column (to the right of her photo), with its small field number
        static void Field(GameObject card, TMP_FontAsset font, string label, string value, float z, float size,
                          Color labelColour, Color ink, bool bold)
        {
            string text = $"<size=72%><color=#{ColorUtility.ToHtmlStringRGB(labelColour)}>{label}</color></size> {value}";
            Text(card, font, text, 12f, z, 58f, size, ink, bold ? FontStyles.Bold : FontStyles.Normal, TextAlignmentOptions.Left);
        }

        static Texture2D LicenseFront()
        {
            var p = new Painter(512, 323);
            p.Gradient(new Color(0.97f, 0.86f, 0.9f), new Color(0.94f, 0.9f, 0.97f));
            // fine security pattern
            for (int i = 0; i < 26; i++)
                p.Wave(0.06f + i * 0.036f, 0.012f, 9f + i * 0.4f, i * 0.7f, 0.0025f, new Color(0.75f, 0.45f, 0.62f, 0.07f));
            p.Rect(0f, 0.76f, 1f, 1f, new Color(0.55f, 0.2f, 0.36f));
            p.Rect(0f, 0.745f, 1f, 0.76f, new Color(0.2f, 0.25f, 0.5f));
            // her photo
            p.Rect(0.04f, 0.2f, 0.27f, 0.7f, new Color(0.78f, 0.78f, 0.84f));
            Silhouette(p, 0.155f, 0.2f, 0.23f, 0.5f, new Color(0.3f, 0.32f, 0.4f), new Color(0.38f, 0.24f, 0.18f));
            p.Frame(0.04f, 0.2f, 0.27f, 0.7f, 0.004f, new Color(0.35f, 0.3f, 0.45f));
            // a faint hologram in the corner, clear of the print
            p.Ring(0.9f, 0.62f, 0.05f, 0.008f, new Color(0.7f, 0.85f, 0.9f, 0.35f));
            p.Ring(0.9f, 0.62f, 0.032f, 0.006f, new Color(0.9f, 0.75f, 0.9f, 0.3f));
            // signature line
            p.Rect(0.05f, 0.155f, 0.26f, 0.159f, new Color(0.3f, 0.3f, 0.4f));
            return p.ToTexture("License Front");
        }

        static Texture2D LicenseBack()
        {
            var p = new Painter(256, 162);
            p.Gradient(new Color(0.93f, 0.94f, 0.96f), new Color(0.96f, 0.95f, 0.95f));
            // 2D barcode block
            var rng = new System.Random(7);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 64; x++)
                if (rng.NextDouble() < 0.5)
                    p.Rect(0.08f + x * 0.013f, 0.42f + y * 0.025f, 0.08f + (x + 1) * 0.013f, 0.42f + (y + 1) * 0.025f, new Color(0.08f, 0.08f, 0.1f));
            return p.ToTexture("License Back");
        }

        // a head-and-shoulders silhouette standing on (cu, v0), w wide and h tall (in texture fractions)
        static void Silhouette(Painter p, float cu, float v0, float w, float h, Color body, Color hair)
        {
            float aspect = p.width / (float)p.height;
            p.Ellipse(cu, v0, w * 0.5f, h * 0.32f, body, aspect);                          // shoulders
            p.Rect(cu - w * 0.09f, v0, cu + w * 0.09f, v0 + h * 0.5f, body);             // neck
            p.Ellipse(cu, v0 + h * 0.62f, w * 0.27f, h * 0.27f, hair, aspect);            // hair
            p.Ellipse(cu, v0 + h * 0.58f, w * 0.2f, h * 0.22f, body, aspect);             // face
        }

        // ------------------------------------------------------------------ money

        static GameObject Money(float ws, TMP_FontAsset font)
        {
            var go = new GameObject("Her Money (British Pounds)");
            go.transform.localScale = Vector3.one * ws;
            // a loose, slightly fanned stack: a fiver under a tenner under a twenty
            Banknote(go.transform, font, 5, "FIVE", 0.125f, 0.065f, new Color(0.25f, 0.55f, 0.55f), -9f, new Vector3(-0.006f, 0f, -0.004f), 0f);
            Banknote(go.transform, font, 10, "TEN", 0.132f, 0.069f, new Color(0.78f, 0.45f, 0.22f), 5f, new Vector3(0.004f, 0f, 0.003f), 0.0004f);
            Banknote(go.transform, font, 20, "TWENTY", 0.139f, 0.073f, new Color(0.5f, 0.3f, 0.62f), -1.5f, Vector3.zero, 0.0008f);
            AddBox(go, new Bounds(new Vector3(0f, 0.0008f, 0f), new Vector3(0.15f, 0.0016f, 0.085f)));
            return go;
        }

        static void Banknote(Transform parent, TMP_FontAsset font, int value, string words, float w, float h, Color colour,
                             float yaw, Vector3 offset, float lift)
        {
            var note = new GameObject($"£{value} note");
            note.transform.SetParent(parent, false);
            note.transform.localPosition = offset + Vector3.up * lift;
            note.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var tex = BanknoteTexture(colour);
            Body(note, Slab(w, h, 0.00035f, 0.001f), new[] { Textured(tex, 0.25f), Textured(tex, 0.25f), PropMeshes.Lit(colour * 0.9f, 0.2f, 0f) });

            var ink = Color.Lerp(colour, Color.black, 0.78f);
            float mw = w * 1000f, mh = h * 1000f;
            Text(note, font, "BANK OF ENGLAND", -mw * 0.12f, mh * 0.36f, mw * 0.6f, mh * 0.12f, ink, FontStyles.Bold, TextAlignmentOptions.Center, height: 0.00035f);
            Text(note, font, $"£{value}", mw * 0.33f, -mh * 0.2f, mw * 0.3f, mh * 0.3f, ink, FontStyles.Bold, TextAlignmentOptions.Center, height: 0.00035f);
            Text(note, font, value.ToString(), -mw * 0.43f, mh * 0.34f, mw * 0.12f, mh * 0.16f, ink, FontStyles.Bold, TextAlignmentOptions.Center, height: 0.00035f);
            Text(note, font, $"I promise to pay the bearer on demand the sum of {words.ToLowerInvariant()} pounds",
                -mw * 0.12f, mh * 0.19f, mw * 0.62f, mh * 0.065f, ink, FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center, height: 0.00035f);
            Text(note, font, $"{words} POUNDS", -mw * 0.12f, -mh * 0.37f, mw * 0.55f, mh * 0.11f, ink, FontStyles.Bold, TextAlignmentOptions.Center, height: 0.00035f);
            Text(note, font, $"£{value}", 0f, 0f, mw * 0.3f, mh * 0.3f, ink, FontStyles.Bold, TextAlignmentOptions.Center, back: true, height: 0.00035f);
        }

        static Texture2D BanknoteTexture(Color colour)
        {
            var p = new Painter(280, 147);
            p.Gradient(Color.Lerp(colour, Color.white, 0.68f), Color.Lerp(colour, Color.white, 0.5f));
            for (int i = 0; i < 18; i++)
                p.Wave(0.05f + i * 0.053f, 0.03f, 6f + i * 0.3f, i, 0.004f, new Color(colour.r, colour.g, colour.b, 0.14f));
            // a decorative medallion where a portrait would be, and a clear window strip
            float aspect = p.width / (float)p.height;
            p.Ellipse(0.72f, 0.58f, 0.16f, 0.32f, Color.Lerp(colour, Color.white, 0.7f), aspect);
            p.Ring(0.72f, 0.58f, 0.16f, 0.006f, Color.Lerp(colour, Color.black, 0.3f), 0.5f);
            p.Rect(0.9f, 0f, 0.94f, 1f, new Color(0.85f, 0.88f, 0.9f, 0.7f));
            p.Frame(0.015f, 0.03f, 0.985f, 0.97f, 0.006f, Color.Lerp(colour, Color.black, 0.35f));
            return p.ToTexture("Banknote");
        }

        // ------------------------------------------------------------------ note

        static GameObject Note(string text, float ws, TMP_FontAsset font)
        {
            const float w = 0.092f, h = 0.076f;
            var paper = new Color(0.97f, 0.95f, 0.88f);
            var go = new GameObject("Her Note");
            go.transform.localScale = Vector3.one * ws;
            Body(go, Slab(w, h, 0.0003f, 0.0005f), new[] { Textured(NotePaper(), 0.1f), PropMeshes.Lit(paper, 0.1f, 0f), PropMeshes.Lit(paper, 0.1f, 0f) });
            AddBox(go, new Bounds(new Vector3(0f, 0.00015f, 0f), new Vector3(w, 0.0003f, h)));
            // written in blue ink, between the ruled lines
            var t = Text(go, font, text, 4f, 2f, 78f, 54f, new Color(0.05f, 0.08f, 0.36f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.TopLeft, height: 0.0003f);
            // handwriting-sized (it shrinks to fit if the note is long)
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontSizeMax = 72f;
            t.lineSpacing = 20f;
            return go;
        }

        static Texture2D NotePaper()
        {
            var p = new Painter(240, 198);
            p.Gradient(new Color(0.96f, 0.94f, 0.86f), new Color(0.98f, 0.96f, 0.9f));
            for (int i = 1; i < 11; i++)
                p.Rect(0f, i * 0.085f, 1f, i * 0.085f + 0.006f, new Color(0.45f, 0.6f, 0.85f, 0.45f));
            p.Rect(0.12f, 0f, 0.126f, 1f, new Color(0.85f, 0.35f, 0.35f, 0.5f));
            // where it was folded
            p.Rect(0f, 0.497f, 1f, 0.503f, new Color(0.7f, 0.68f, 0.6f, 0.6f));
            p.Rect(0f, 0.503f, 1f, 0.51f, new Color(1f, 1f, 1f, 0.35f));
            return p.ToTexture("Note Paper");
        }

        // ------------------------------------------------------------------ gum

        static GameObject Gum(float ws, TMP_FontAsset font)
        {
            const float len = 0.077f, wid = 0.021f, thick = 0.013f;
            var go = new GameObject("Her Gum");
            go.transform.localScale = Vector3.one * ws;
            var b = new PropMeshes.Builder(2);
            b.Box(0, new Vector3(0f, thick * 0.5f, 0f), new Vector3(wid, thick, len));
            b.Box(1, new Vector3(0f, thick * 0.5f, 0f), new Vector3(wid + 0.0004f, thick + 0.0004f, len * 0.34f));
            Body(go, b.Build("Gum Pack"), new[]
            {
                PropMeshes.Lit(new Color(0.2f, 0.62f, 0.45f), 0.55f, 0f),
                PropMeshes.Lit(new Color(0.96f, 0.97f, 0.95f), 0.55f, 0f),
            });
            AddBox(go, new Bounds(new Vector3(0f, thick * 0.5f, 0f), new Vector3(wid, thick, len)));
            // lettering runs along the pack
            var along = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 90f);
            Text(go, font, "FRESHMINT", 0f, 25f, 26f, 8f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center, rotation: along, height: thick);
            Text(go, font, "MINT", 0f, 0f, 24f, 9f, new Color(0.15f, 0.5f, 0.35f), FontStyles.Bold, TextAlignmentOptions.Center, rotation: along, height: thick + 0.0002f);
            Text(go, font, "SUGAR FREE GUM", 0f, -25f, 26f, 4f, Color.white, FontStyles.Normal, TextAlignmentOptions.Center, rotation: along, height: thick);
            return go;
        }

        // ------------------------------------------------------------------ lipstick

        static GameObject Lipstick(float ws)
        {
            var go = new GameObject("Her Lipstick");
            go.transform.localScale = Vector3.one * ws;
            var b = new PropMeshes.Builder(2); // 0 gold, 1 black lacquer
            const int sides = 24;
            Lathe(b, 0, sides, new[] { V(0f, 0f), V(0.0092f, 0f), V(0.0095f, 0.002f), V(0.0095f, 0.044f), V(0.0098f, 0.0445f), V(0.0098f, 0.047f), V(0f, 0.047f) });
            Lathe(b, 1, sides, new[] { V(0f, 0.047f), V(0.0101f, 0.047f), V(0.0101f, 0.08f), V(0.0094f, 0.0828f), V(0f, 0.0832f) });
            Body(go, b.Build("Lipstick"), new[]
            {
                PropMeshes.Lit(new Color(0.85f, 0.66f, 0.33f), 0.82f, 1f),
                PropMeshes.Lit(new Color(0.05f, 0.04f, 0.05f), 0.9f, 0.1f),
            });
            AddBox(go, new Bounds(new Vector3(0f, 0.0416f, 0f), new Vector3(0.0202f, 0.0832f, 0.0202f)));
            return go;
        }

        static Vector2 V(float r, float y) => new Vector2(r, y);

        // revolves a profile of (radius, height) points about the y axis
        static void Lathe(PropMeshes.Builder b, int submesh, int sides, Vector2[] profile)
        {
            for (int i = 0; i + 1 < profile.Length; i++)
            for (int s = 0; s < sides; s++)
            {
                float a0 = Mathf.PI * 2f * s / sides, a1 = Mathf.PI * 2f * (s + 1) / sides;
                var p0 = profile[i];
                var p1 = profile[i + 1];
                var quad = new List<Vector3>
                {
                    new Vector3(Mathf.Cos(a0) * p0.x, p0.y, Mathf.Sin(a0) * p0.x),
                    new Vector3(Mathf.Cos(a1) * p0.x, p0.y, Mathf.Sin(a1) * p0.x),
                    new Vector3(Mathf.Cos(a1) * p1.x, p1.y, Mathf.Sin(a1) * p1.x),
                    new Vector3(Mathf.Cos(a0) * p1.x, p1.y, Mathf.Sin(a0) * p1.x),
                };
                // drop the doubled point where the profile meets the axis
                if (p0.x < 1e-6f) quad.RemoveAt(1);
                else if (p1.x < 1e-6f) quad.RemoveAt(3);
                // The profile runs out along the bottom, up the side and back in over the top, so
                // its outward side is the segment turned a quarter clockwise: (dy, -dr) in (radius, height).
                float am = (a0 + a1) * 0.5f;
                var radial = new Vector3(Mathf.Cos(am), 0f, Mathf.Sin(am));
                var outward = radial * (p1.y - p0.y) + Vector3.up * (p0.x - p1.x);
                b.Face(submesh, outward, quad);
            }
        }

        // ------------------------------------------------------------------ hair tie

        static GameObject HairTie(float ws)
        {
            const float ring = 0.016f, tube = 0.0033f;
            const int around = 32, sides = 10;
            var go = new GameObject("Her Hair Tie");
            go.transform.localScale = Vector3.one * ws;
            var b = new PropMeshes.Builder(1);
            for (int i = 0; i < around; i++)
            for (int s = 0; s < sides; s++)
            {
                Vector3 P(int a, int c)
                {
                    float t = Mathf.PI * 2f * a / around, f = Mathf.PI * 2f * c / sides;
                    var radial = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                    // a slightly wavy elastic
                    float r = ring + 0.0004f * Mathf.Sin(t * 9f);
                    return radial * (r + tube * Mathf.Cos(f)) + Vector3.up * (tube * Mathf.Sin(f) + tube);
                }
                var quad = new[] { P(i, s), P(i + 1, s), P(i + 1, s + 1), P(i, s + 1) };
                float tm = Mathf.PI * 2f * (i + 0.5f) / around;
                var centre = new Vector3(Mathf.Cos(tm), 0f, Mathf.Sin(tm)) * ring + Vector3.up * tube;
                b.Face(0, (quad[0] + quad[1] + quad[2] + quad[3]) * 0.25f - centre, quad);
            }
            Body(go, b.Build("Hair Tie"), new[] { PropMeshes.Lit(new Color(0.13f, 0.09f, 0.08f), 0.18f, 0f) });
            AddBox(go, new Bounds(new Vector3(0f, tube, 0f), new Vector3((ring + tube) * 2f, tube * 2f, (ring + tube) * 2f)));
            return go;
        }

        // ------------------------------------------------------------------ photo

        static GameObject Photo(string caption, float ws, TMP_FontAsset font)
        {
            const float w = 0.088f, h = 0.107f;
            var go = Card("Photo of Her Childhood Home", w, h, 0.0009f, 0.0015f, ws,
                PropMeshes.Lit(new Color(0.94f, 0.93f, 0.9f), 0.3f, 0f),
                Textured(PhotoFront(), 0.55f),
                PropMeshes.Lit(new Color(0.85f, 0.84f, 0.82f), 0.15f, 0f));
            // written underneath the picture
            Text(go, font, caption, 0f, -42.3f, 78f, 8f, new Color(0.06f, 0.08f, 0.26f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Center);
            return go;
        }

        // a faded snapshot: the house, a tree, a lake and the Alps, in an instant-photo frame
        static Texture2D PhotoFront()
        {
            const int w = 264, h = 321;
            var p = new Painter(w, h);
            p.Gradient(new Color(0.95f, 0.94f, 0.91f), new Color(0.95f, 0.94f, 0.91f));
            // picture area (fractions of the card)
            float u0 = 0.068f, u1 = 0.932f, v0 = 0.206f, v1 = 0.925f;
            var pic = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fu = x / (w - 1f), fv = y / (h - 1f);
                if (fu < u0 || fu > u1 || fv < v0 || fv > v1)
                    continue;
                float u = (fu - u0) / (u1 - u0), v = (fv - v0) / (v1 - v0);
                var c = Scene(u, v);
                // faded, warm, darker at the corners
                float grey = c.grayscale;
                c = Color.Lerp(c, new Color(grey, grey, grey), 0.18f);
                c = Color.Lerp(c, new Color(0.95f, 0.82f, 0.6f), 0.14f);
                float vig = Mathf.Clamp01(1f - 0.55f * ((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2.2f);
                c *= Mathf.Lerp(0.78f, 1f, vig);
                c.a = 1f;
                p.Set(x, y, c);
            }
            return p.ToTexture("Childhood Home Photo");
        }

        static Color Scene(float u, float v)
        {
            // sky
            var c = Color.Lerp(new Color(0.8f, 0.88f, 0.95f), new Color(0.45f, 0.65f, 0.88f), Mathf.InverseLerp(0.5f, 1f, v));
            // the Alps, snow on the peaks
            float ridge = 0.56f + 0.13f * Mathf.Abs(Mathf.Sin(u * 5.3f + 0.4f)) * (0.65f + 0.35f * Mathf.Sin(u * 13f + 1f));
            if (v < ridge)
                c = v > ridge - 0.04f ? new Color(0.93f, 0.95f, 0.98f) : new Color(0.46f, 0.53f, 0.63f);
            // the lake and the grass
            if (v < 0.47f)
                c = Color.Lerp(new Color(0.3f, 0.5f, 0.7f), new Color(0.45f, 0.65f, 0.8f), Mathf.InverseLerp(0.4f, 0.47f, v) + 0.08f * Mathf.Sin(u * 60f));
            if (v < 0.4f)
                c = Color.Lerp(new Color(0.25f, 0.45f, 0.22f), new Color(0.4f, 0.62f, 0.32f), v / 0.4f);
            // path up to the door
            float pathHalf = Mathf.Lerp(0.09f, 0.025f, v / 0.13f);
            if (v < 0.13f && Mathf.Abs(u - 0.54f) < pathHalf)
                c = new Color(0.8f, 0.72f, 0.58f);
            // the house
            if (u > 0.38f && u < 0.7f && v > 0.12f && v < 0.38f)
                c = new Color(0.94f, 0.87f, 0.72f);
            if (InTriangle(u, v, 0.34f, 0.38f, 0.74f, 0.38f, 0.54f, 0.56f))
                c = new Color(0.56f, 0.2f, 0.16f);
            if (u > 0.62f && u < 0.66f && v > 0.44f && v < 0.54f)
                c = new Color(0.45f, 0.18f, 0.15f);
            foreach (float wu in new[] { 0.42f, 0.59f })
                if (u > wu && u < wu + 0.075f && v > 0.24f && v < 0.33f)
                    c = Mathf.Abs(u - (wu + 0.0375f)) < 0.005f || Mathf.Abs(v - 0.285f) < 0.005f
                        ? Color.white : new Color(0.55f, 0.72f, 0.85f);
            if (u > 0.51f && u < 0.57f && v > 0.12f && v < 0.26f)
                c = new Color(0.42f, 0.27f, 0.17f);
            // a tree beside it
            if (u > 0.185f && u < 0.215f && v > 0.12f && v < 0.27f)
                c = new Color(0.36f, 0.24f, 0.15f);
            if ((u - 0.2f) * (u - 0.2f) + (v - 0.33f) * (v - 0.33f) * 1.3f < 0.0085f)
                c = new Color(0.18f, 0.38f, 0.2f) * (0.9f + 0.1f * Mathf.Sin(u * 90f + v * 70f));
            return c;
        }

        static bool InTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
            float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
            float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        // ------------------------------------------------------------------ building blocks

        // a flat card lying face-up: edge, front face (textured), back face
        static GameObject Card(string name, float w, float h, float thick, float corner, float ws, Material edge, Material front, Material back)
        {
            var go = new GameObject(name);
            go.transform.localScale = Vector3.one * ws;
            Body(go, Slab(w, h, thick, corner), new[] { front, back, edge });
            AddBox(go, new Bounds(new Vector3(0f, thick * 0.5f, 0f), new Vector3(w, thick, h)));
            return go;
        }

        // A thin rounded slab, x across, z along, standing on y = 0. Submeshes: 0 top (UV-mapped 0-1), 1 bottom, 2 edge.
        static Mesh Slab(float w, float h, float thick, float corner)
        {
            var b = new PropMeshes.Builder(3);
            var outline = PropMeshes.RoundedRect(w * 0.5f, h * 0.5f, Mathf.Max(0.0002f, corner), 4);
            b.Cap(0, outline, thick, up: true);
            b.Cap(1, outline, 0f, up: false);
            b.Loft(2, outline, 0f, outline, thick);
            return b.Build("Slab", planarUV: true);
        }

        static void Body(GameObject go, Mesh mesh, Material[] materials)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        // A box collider, never thinner than 3 mm, so small flat things don't slip through the table.
        static void AddBox(GameObject go, Bounds b)
        {
            var box = go.AddComponent<BoxCollider>();
            var size = b.size;
            size.y = Mathf.Max(size.y, 0.003f);
            box.center = b.center;
            box.size = size;
        }

        // Printed surfaces are drawn unlit, so the print stays easy to read however dim the room is.
        static Material Textured(Texture2D texture, float smoothness)
        {
            var m = PropMeshes.Unlit(new Color(0.92f, 0.92f, 0.92f));
            m.mainTexture = texture;
            m.SetTexture("_BaseMap", texture);
            return m;
        }

        // Lettering lying on top of an item (or on its underside), positioned in millimetres from
        // its centre: x across, z along. 'height' is the surface's height in metres.
        static TextMeshPro Text(GameObject item, TMP_FontAsset font, string text, float xMm, float zMm, float widthMm, float heightMm,
                                Color colour, FontStyles style, TextAlignmentOptions align, bool back = false, float height = -1f,
                                Quaternion? rotation = null)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(item.transform, false);
            var bounds = item.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null ? mf.sharedMesh.bounds : default;
            float surface = height >= 0f ? height : bounds.max.y;
            go.transform.localPosition = new Vector3(xMm * 0.001f, back ? -0.0001f : surface + 0.0001f, zMm * 0.001f);
            // flat on the face, reading up the item; on the back, readable once it's flipped over
            go.transform.localRotation = rotation ?? Quaternion.Euler(back ? -90f : 90f, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.001f;
            var t = go.AddComponent<TextMeshPro>();
            if (font != null)
                t.font = font;
            t.text = text;
            t.rectTransform.sizeDelta = new Vector2(widthMm, heightMm);
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.5f;
            t.fontSizeMax = 300f;
            t.fontStyle = style;
            t.color = colour;
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        /// <summary>A small software canvas for drawing item textures (u right, v up, both 0-1).</summary>
        class Painter
        {
            public readonly int width, height;
            readonly Color[] m_Pixels;

            public Painter(int w, int h)
            {
                width = w;
                height = h;
                m_Pixels = new Color[w * h];
            }

            public void Set(int x, int y, Color c) => m_Pixels[y * width + x] = c;

            void Blend(int x, int y, Color c, float coverage = 1f)
            {
                if (x < 0 || y < 0 || x >= width || y >= height)
                    return;
                int i = y * width + x;
                float a = c.a * coverage;
                var under = m_Pixels[i];
                m_Pixels[i] = new Color(Mathf.Lerp(under.r, c.r, a), Mathf.Lerp(under.g, c.g, a), Mathf.Lerp(under.b, c.b, a), 1f);
            }

            public void Gradient(Color bottom, Color top)
            {
                for (int y = 0; y < height; y++)
                {
                    var c = Color.Lerp(bottom, top, y / (height - 1f));
                    for (int x = 0; x < width; x++)
                        m_Pixels[y * width + x] = c;
                }
            }

            public void Rect(float u0, float v0, float u1, float v1, Color c)
            {
                int x0 = Mathf.RoundToInt(u0 * width), x1 = Mathf.RoundToInt(u1 * width);
                int y0 = Mathf.RoundToInt(v0 * height), y1 = Mathf.RoundToInt(v1 * height);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, Mathf.Max(y1, y0 + 1)); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++)
                    Blend(x, y, c);
            }

            public void Frame(float u0, float v0, float u1, float v1, float t, Color c)
            {
                float ty = t * width / height;
                Rect(u0, v0, u1, v0 + ty, c);
                Rect(u0, v1 - ty, u1, v1, c);
                Rect(u0, v0, u0 + t, v1, c);
                Rect(u1 - t, v0, u1, v1, c);
            }

            // an ellipse with radii in fractions of the width (ru) and height (rv), anti-aliased
            public void Ellipse(float cu, float cv, float ru, float rv, Color c, float aspect)
            {
                int x0 = Mathf.FloorToInt((cu - ru) * width) - 1, x1 = Mathf.CeilToInt((cu + ru) * width) + 1;
                int y0 = Mathf.FloorToInt((cv - rv) * height) - 1, y1 = Mathf.CeilToInt((cv + rv) * height) + 1;
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float du = (x / (float)width - cu) / ru, dv = (y / (float)height - cv) / rv;
                    float d = (Mathf.Sqrt(du * du + dv * dv) - 1f) * ru * width;
                    if (d < 1f)
                        Blend(x, y, c, Mathf.Clamp01(1f - d));
                }
            }

            // a circle outline: radius and thickness in fractions of the width; squash < 1 flattens it
            public void Ring(float cu, float cv, float r, float t, Color c, float squash = 1f)
            {
                float aspect = width / (float)height;
                int x0 = Mathf.FloorToInt((cu - r - t) * width), x1 = Mathf.CeilToInt((cu + r + t) * width);
                int y0 = Mathf.FloorToInt((cv - (r + t) * aspect / squash) * height), y1 = Mathf.CeilToInt((cv + (r + t) * aspect / squash) * height);
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float du = x / (float)width - cu, dv = (y / (float)height - cv) / aspect * squash;
                    float d = Mathf.Abs(Mathf.Sqrt(du * du + dv * dv) - r) - t * 0.5f;
                    if (d * width < 1f)
                        Blend(x, y, c, Mathf.Clamp01(1f - d * width));
                }
            }

            // a wavy line across the whole width
            public void Wave(float v, float amplitude, float frequency, float phase, float thickness, Color c)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)width;
                    float vy = v + amplitude * Mathf.Sin(u * frequency * Mathf.PI * 2f + phase);
                    int yc = Mathf.RoundToInt(vy * height);
                    int half = Mathf.Max(1, Mathf.RoundToInt(thickness * height * 0.5f));
                    for (int y = yc - half; y <= yc + half; y++)
                        Blend(x, y, c);
                }
            }

            public Texture2D ToTexture(string name)
            {
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, true)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 4,
                };
                tex.SetPixels(m_Pixels);
                tex.Apply(true, true);
                return tex;
            }
        }
    }
}
