using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// How high the top of your table is. The restaurant's models have no colliders, so looking
    /// down for "something under this spot" can find nothing, or a chair seat, and things put
    /// there end up under the table. The place setting on your table ("Table Setting": the
    /// plates, cutlery and candle) sits right on its top, so its height is the table's.
    /// </summary>
    public static class TableSurface
    {
        static float s_Height = float.NaN;
        static int s_Frame = -1;

        /// <summary>The world height of the table top, or NaN if there's no place setting in the scene.</summary>
        public static float Height()
        {
            if (Time.frameCount == s_Frame)
                return s_Height;
            s_Frame = Time.frameCount;
            var setting = GameObject.Find("Table Setting");
            s_Height = float.NaN;
            if (setting == null)
                return s_Height;
            // the bottom of the plates and cutlery (they rest right on the table)
            foreach (var r in setting.GetComponentsInChildren<Renderer>())
                if (float.IsNaN(s_Height) || r.bounds.min.y < s_Height)
                    s_Height = r.bounds.min.y;
            if (float.IsNaN(s_Height))
                s_Height = setting.transform.position.y;
            return s_Height;
        }

        static Bounds s_Table;
        static bool s_HasTable;
        static UnityEngine.SceneManagement.Scene s_TableScene;

        /// <summary>
        /// Whether a point is over your table (its top, seen from above). The table is the restaurant
        /// table under the place setting; without one, anywhere within 45 cm of the setting.
        /// </summary>
        public static bool OverTable(Vector3 point, float worldScale)
        {
            var setting = GameObject.Find("Table Setting");
            if (setting == null)
                return false;
            var scene = setting.scene;
            if (scene != s_TableScene)
            {
                s_TableScene = scene;
                s_HasTable = false;
                float top = Height();
                var at = setting.transform.position;
                float best = float.MaxValue;
                foreach (var r in Object.FindObjectsByType<MeshRenderer>())
                {
                    if (!r.name.ToLowerInvariant().Contains("table") || r.transform.IsChildOf(setting.transform))
                        continue;
                    var b = r.bounds;
                    if (at.x < b.min.x || at.x > b.max.x || at.z < b.min.z || at.z > b.max.z)
                        continue;
                    if (!float.IsNaN(top) && Mathf.Abs(b.max.y - top) > 0.06f * worldScale)
                        continue;
                    float area = b.size.x * b.size.z;
                    if (area < best)
                    {
                        best = area;
                        s_Table = b;
                        s_HasTable = true;
                    }
                }
            }
            if (s_HasTable)
                return point.x >= s_Table.min.x && point.x <= s_Table.max.x && point.z >= s_Table.min.z && point.z <= s_Table.max.z;
            var c = setting.transform.position;
            return new Vector2(point.x - c.x, point.z - c.z).magnitude < 0.45f * worldScale;
        }

        /// <summary>How high the floor is: where your rig stands (0 if there's no rig).</summary>
        public static float FloorHeight()
        {
            var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            return origin != null ? origin.transform.position.y : 0f;
        }

        /// <summary>
        /// Whether a height is the table top (within a couple of centimetres), given the world's
        /// scale. True if the table's height isn't known.
        /// </summary>
        public static bool IsTableHeight(float y, float worldScale)
        {
            float top = Height();
            return float.IsNaN(top) || Mathf.Abs(y - top) < 0.04f * worldScale;
        }
    }
}
