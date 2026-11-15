using UnityEngine;

namespace TechCeoDatingSim.DateScene.UI
{
    /// <summary>
    /// Procedurally generated UI sprites (rounded rectangles, soft-edged bands) so the date UI
    /// needs no imported art. Generated once and shared.
    /// </summary>
    public static class UIShapes
    {
        // Pixel radius of the generated rounded-rect corners (also its 9-slice border).
        public const float RoundedRadius = 32f;

        static Sprite s_Rounded;
        static Sprite s_SoftBand;

        /// <summary>White rounded rectangle, 9-sliced. Use <see cref="CornerMultiplier"/> to pick a corner radius.</summary>
        public static Sprite Rounded => s_Rounded != null ? s_Rounded : s_Rounded = BuildRounded(96, (int)RoundedRadius);

        /// <summary>White band whose alpha fades out toward every edge, strongest at the centre.</summary>
        public static Sprite SoftBand => s_SoftBand != null ? s_SoftBand : s_SoftBand = BuildSoftBand(256, 64);

        /// <summary>Image.pixelsPerUnitMultiplier that gives corners of <paramref name="radius"/> canvas units.</summary>
        public static float CornerMultiplier(float radius) => RoundedRadius / Mathf.Max(radius, 0.01f);

        static Sprite BuildRounded(int size, int radius)
        {
            var tex = NewTexture(size, size, "UI Rounded");
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, size - radius);
                float cy = Mathf.Clamp(py, radius, size - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite BuildSoftBand(int width, int height)
        {
            var tex = NewTexture(width, height, "UI Soft Band");
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / width * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / height * 2f - 1f);
                float a = (1f - Mathf.SmoothStep(0.35f, 1f, u)) * (1f - Mathf.SmoothStep(0.2f, 1f, v));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D NewTexture(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
    }
}
