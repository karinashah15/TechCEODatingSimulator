using System;
using System.Globalization;
using TechCeoDatingSim.DateScene;
using TMPro;
using UnityEngine;

namespace TechCeoDatingSim.Jessica
{
    /// <summary>
    /// One of Jessica's own purse items (the team's purse has no gun, tampon or US licences).
    /// Sits on a tiny prefab; when the purse spawns the prefab, this builds the item in code at
    /// real-world size (scaled by the restaurant's world scale), like the team's PurseItems.
    /// Licence text comes from jessica_dialogue.json. This lives outside the Jessica assembly on
    /// purpose, because it uses the team's DateScene code.
    /// </summary>
    [DisallowMultipleComponent]
    public class JessicaPurseProp : MonoBehaviour
    {
        public enum PropKind { Gun, Tampon, DriversLicenseUS, CarryLicense }

        [SerializeField] PropKind m_Kind = PropKind.Tampon;
        [Tooltip("Purse item id in jessica_dialogue.json (licences read their name, birthday and address from it).")]
        [SerializeField] string m_ItemId = "";
        [Tooltip("Scale on top of real-world size, to match the team's purse items (Date Setup > Purse Item Size).")]
        [SerializeField] float m_Size = 1.35f;

        const string k_FontResource = "Fonts & Materials/LiberationSans SDF - Fallback";
        const float k_DefaultWorldScale = 4.255f;

        static Mesh s_Cube;
        static Mesh s_Cylinder;
        static JessicaCharacterData s_Data;
        bool m_Built;

        public PropKind kind { get { return m_Kind; } }

        /// <summary>Used by the build tool when it makes the prefabs.</summary>
        public void Configure(PropKind kind, string itemId)
        {
            m_Kind = kind;
            m_ItemId = itemId;
        }

        void Awake()
        {
            Build();
        }

        public void Build()
        {
            if (m_Built) return;
            m_Built = true;

            float ws = DateScenePhysics.instance != null ? DateScenePhysics.instance.worldScale : k_DefaultWorldScale;
            transform.localScale = Vector3.one * ws * Mathf.Max(0.1f, m_Size);
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>(k_FontResource);

            switch (m_Kind)
            {
                case PropKind.Gun: BuildGun(); break;
                case PropKind.Tampon: BuildTampon(); break;
                case PropKind.DriversLicenseUS: BuildDriversLicense(font); break;
                case PropKind.CarryLicense: BuildCarryLicense(font); break;
            }

            // Cards come out standing on edge, face toward you (like the team's flat items).
            if (IsFlat && Camera.main != null)
            {
                Vector3 toYou = Camera.main.transform.position - transform.position;
                toYou.y = 0f;
                if (toYou.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(Vector3.up, toYou.normalized);
            }
        }

        bool IsFlat { get { return m_Kind == PropKind.DriversLicenseUS || m_Kind == PropKind.CarryLicense; } }

        // ------------------------------------------------------------------ the gun

        void BuildGun()
        {
            // A compact pistol seen side-on: x along the barrel, y up. Sizes in metres.
            Material slide = PropMeshes.Lit(new Color(0.16f, 0.16f, 0.18f), 0.7f, 0.8f);
            Material frame = PropMeshes.Lit(new Color(0.07f, 0.07f, 0.08f), 0.35f, 0.1f);
            Material muzzle = PropMeshes.Lit(new Color(0.02f, 0.02f, 0.02f), 0.2f, 0.5f);
            Box("Slide", new Vector3(0.01f, 0.095f, 0f), new Vector3(0.165f, 0.03f, 0.024f), 0f, slide);
            Box("Frame", new Vector3(0.015f, 0.073f, 0f), new Vector3(0.13f, 0.016f, 0.022f), 0f, frame);
            Box("Grip", new Vector3(-0.045f, 0.035f, 0f), new Vector3(0.034f, 0.08f, 0.026f), 14f, frame);
            Box("Trigger Guard", new Vector3(0.012f, 0.054f, 0f), new Vector3(0.036f, 0.005f, 0.012f), 0f, frame);
            Box("Trigger Guard Front", new Vector3(0.029f, 0.061f, 0f), new Vector3(0.005f, 0.016f, 0.012f), 0f, frame);
            Box("Trigger", new Vector3(0.008f, 0.062f, 0f), new Vector3(0.004f, 0.012f, 0.006f), 10f, slide);
            Box("Muzzle", new Vector3(0.0935f, 0.093f, 0f), new Vector3(0.002f, 0.012f, 0.012f), 0f, muzzle);
            Box("Rear Sight", new Vector3(-0.065f, 0.112f, 0f), new Vector3(0.008f, 0.004f, 0.014f), 0f, frame);
            Box("Front Sight", new Vector3(0.085f, 0.112f, 0f), new Vector3(0.004f, 0.004f, 0.004f), 0f, frame);
            Collider(new Vector3(0.01f, 0.06f, 0f), new Vector3(0.17f, 0.12f, 0.026f));
        }

        // ------------------------------------------------------------------ a tampon

        void BuildTampon()
        {
            // A wrapped tampon standing up: 45 mm long, 13 mm across.
            Material wrapper = PropMeshes.Lit(new Color(0.96f, 0.72f, 0.82f), 0.75f, 0f);
            Material ends = PropMeshes.Lit(new Color(0.98f, 0.95f, 0.96f), 0.6f, 0f);
            Cylinder("Wrapper", new Vector3(0f, 0.0225f, 0f), 0.013f, 0.045f, wrapper);
            Cylinder("Twist Top", new Vector3(0f, 0.0465f, 0f), 0.009f, 0.004f, ends);
            Cylinder("Twist Bottom", new Vector3(0f, -0.0015f, 0f), 0.009f, 0.004f, ends);
            Collider(new Vector3(0f, 0.0225f, 0f), new Vector3(0.013f, 0.05f, 0.013f));
        }

        // ------------------------------------------------------------------ licences (cards)

        const float k_CardW = 0.0856f, k_CardH = 0.054f, k_CardThick = 0.00076f;

        void BuildDriversLicense(TMP_FontAsset font)
        {
            JessicaLicense lic = LicenseData();
            string first, last;
            SplitName(lic.fullName, out first, out last);
            Card(new Color(0.96f, 0.96f, 0.93f));
            Band(new Color(0.12f, 0.24f, 0.55f), 20.5f, 13f);
            Text(font, "California", -18f, 20.5f, 40f, 7f, new Color(1f, 0.84f, 0.3f), FontStyles.Bold | FontStyles.Italic, TextAlignmentOptions.Left);
            Text(font, "DRIVER LICENSE   USA", 20f, 20.5f, 40f, 4f, Color.white, FontStyles.Bold, TextAlignmentOptions.Right);
            Photo(-27f, -4f);
            Color ink = new Color(0.08f, 0.08f, 0.12f), label = new Color(0.6f, 0.15f, 0.15f);
            Field(font, "DL", "D4821936", 8.5f, label, ink);
            Field(font, "LN", last.ToUpperInvariant(), 3.5f, label, ink);
            Field(font, "FN", first.ToUpperInvariant(), -1.5f, label, ink);
            Field(font, "DOB", UsDate(lic.dateOfBirth), -6.5f, label, ink);
            Field(font, "ADDR", "1450 PARK AVE, " + Upper(lic.hometown), -11.5f, label, ink);
            Field(font, "EXP", "03/08/2030   SEX F   EYES BRN", -16.5f, label, ink);
            Text(font, lic.fullName, -27f, -22.5f, 26f, 4f, new Color(0.06f, 0.08f, 0.32f), FontStyles.Italic, TextAlignmentOptions.Center);
            Collider(new Vector3(0f, k_CardThick * 0.5f, 0f), new Vector3(k_CardW, 0.003f, k_CardH));
        }

        void BuildCarryLicense(TMP_FontAsset font)
        {
            JessicaLicense lic = LicenseData();
            Card(new Color(0.95f, 0.93f, 0.86f));
            Band(new Color(0.42f, 0.27f, 0.12f), 20.5f, 13f);
            Text(font, "CCW LICENSE", -20f, 20.5f, 40f, 6f, new Color(1f, 0.84f, 0.3f), FontStyles.Bold, TextAlignmentOptions.Left);
            Text(font, Upper(lic.issuingRegion), 20f, 20.5f, 38f, 3.4f, Color.white, FontStyles.Bold, TextAlignmentOptions.Right);
            Photo(-27f, -4f);
            Color ink = new Color(0.1f, 0.07f, 0.04f), label = new Color(0.42f, 0.27f, 0.12f);
            Field(font, "LICENSEE", Upper(lic.fullName), 8.5f, label, ink);
            Field(font, "DOB", UsDate(lic.dateOfBirth), 3.5f, label, ink);
            Field(font, "ADDR", Upper(lic.hometown), -1.5f, label, ink);
            Field(font, "WEAPON", "9MM COMPACT PISTOL", -6.5f, label, ink);
            Field(font, "VALID", "03/2026 - 03/2028", -11.5f, label, ink);
            Text(font, "Concealed carry license. Carry this license with the weapon at all times.",
                12f, -18f, 58f, 3f, ink, FontStyles.Italic, TextAlignmentOptions.Left);
            Text(font, lic.fullName, -27f, -22.5f, 26f, 4f, new Color(0.06f, 0.08f, 0.32f), FontStyles.Italic, TextAlignmentOptions.Center);
            Collider(new Vector3(0f, k_CardThick * 0.5f, 0f), new Vector3(k_CardW, 0.003f, k_CardH));
        }

        JessicaLicense LicenseData()
        {
            try
            {
                if (s_Data == null) s_Data = JessicaDataLoader.LoadFromResources();
                JessicaPurseItem item = new JessicaEvidence(s_Data).GetPurseItem(m_ItemId);
                if (item != null && item.HasLicense) return item.license;
                Debug.LogWarning("[Jessica] Purse item \"" + m_ItemId + "\" has no license details in jessica_dialogue.json.", this);
            }
            catch (Exception e)
            {
                Debug.LogError("[Jessica] Could not read licence details: " + e.Message, this);
            }
            JessicaLicense fallback = new JessicaLicense();
            fallback.fullName = "Jessica Brown";
            fallback.dateOfBirth = "1999-03-08";
            fallback.hometown = "San Jose, CA";
            fallback.issuingRegion = "California, USA";
            return fallback;
        }

        // ------------------------------------------------------------------ building blocks

        void Card(Color colour)
        {
            // Lies face-up: x across, z along the card, the printed face is +y.
            Box("Card", new Vector3(0f, k_CardThick * 0.5f, 0f), new Vector3(k_CardW, k_CardThick, k_CardH), 0f,
                PropMeshes.Unlit(colour));
        }

        void Band(Color colour, float zMm, float heightMm)
        {
            Box("Header", new Vector3(0f, k_CardThick + 0.00005f, zMm * 0.001f), new Vector3(k_CardW - 0.002f, 0.00002f, heightMm * 0.001f),
                0f, PropMeshes.Unlit(colour));
        }

        void Photo(float xMm, float zMm)
        {
            Box("Photo", new Vector3(xMm * 0.001f, k_CardThick + 0.00005f, zMm * 0.001f), new Vector3(0.024f, 0.00002f, 0.03f), 0f,
                PropMeshes.Unlit(new Color(0.62f, 0.66f, 0.74f)));
            Box("Photo Head", new Vector3(xMm * 0.001f, k_CardThick + 0.0001f, (zMm + 4f) * 0.001f), new Vector3(0.011f, 0.00002f, 0.013f), 0f,
                PropMeshes.Unlit(new Color(0.35f, 0.25f, 0.22f)));
        }

        void Field(TMP_FontAsset font, string label, string value, float zMm, Color labelColour, Color ink)
        {
            string text = "<size=70%><color=#" + ColorUtility.ToHtmlStringRGB(labelColour) + ">" + label + "</color></size> " + value;
            Text(font, text, 12f, zMm, 58f, 3.6f, ink, FontStyles.Bold, TextAlignmentOptions.Left);
        }

        // Lettering flat on the card's face, positioned in millimetres from its centre (x across, z along).
        void Text(TMP_FontAsset font, string text, float xMm, float zMm, float widthMm, float heightMm, Color colour,
            FontStyles style, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(xMm * 0.001f, k_CardThick + 0.00015f, zMm * 0.001f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.001f;
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.text = text;
            t.rectTransform.sizeDelta = new Vector2(widthMm, heightMm);
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.5f;
            t.fontSizeMax = 300f;
            t.fontStyle = style;
            t.color = colour;
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Box(string name, Vector3 centre, Vector3 size, float tiltDegrees, Material material)
        {
            Part(name, CubeMesh(), centre, size, Quaternion.Euler(0f, 0f, tiltDegrees), material);
        }

        void Cylinder(string name, Vector3 centre, float diameter, float length, Material material)
        {
            // Unity's cylinder is 1 across and 2 tall.
            Part(name, CylinderMesh(), centre, new Vector3(diameter, length * 0.5f, diameter), Quaternion.identity, material);
        }

        void Part(string name, Mesh mesh, Vector3 centre, Vector3 scale, Quaternion rotation, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // One box collider on the item itself, never thinner than 3 mm, so the purse doesn't add mesh colliders.
        void Collider(Vector3 centre, Vector3 size)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            size.y = Mathf.Max(size.y, 0.003f);
            box.center = centre;
            box.size = size;
        }

        static Mesh CubeMesh()
        {
            if (s_Cube == null) s_Cube = PrimitiveMesh(PrimitiveType.Cube);
            return s_Cube;
        }

        static Mesh CylinderMesh()
        {
            if (s_Cylinder == null) s_Cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
            return s_Cylinder;
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp); // at once, so its collider never touches anything
            return mesh;
        }

        static void SplitName(string full, out string first, out string last)
        {
            string[] parts = (full ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            first = parts.Length > 0 ? parts[0] : "";
            last = parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : "";
        }

        static string UsDate(string iso)
        {
            DateTime date;
            return DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture)
                : iso;
        }

        static string Upper(string s) { return (s ?? "").ToUpperInvariant(); }
    }
}
