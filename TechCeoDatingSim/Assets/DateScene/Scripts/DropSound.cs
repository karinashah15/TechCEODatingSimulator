using TechCeoDatingSim.Shared;
using UnityEngine;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// The knock of something landing or being bumped: the things on the table (added by
    /// <see cref="TableProp"/>), what comes out of her purse (<see cref="PurseSearch"/>) and the
    /// shards of anything that breaks (<see cref="Breakable"/>), louder the harder it hits.
    /// Things with a material (glass, other:ceramic, metal, other:bottle, shard) play
    /// <see cref="PropSounds"/>' knock for it. Small light things (no material: what's in her
    /// purse, food) play the scene's Satie drop sound if it has one (on wood up on the table, on
    /// tile down on the floor), else a light tap.
    /// </summary>
    public class DropSound : MonoBehaviour
    {
        [Tooltip("How fast it has to hit something to make a sound (real metres per second).")]
        [SerializeField] float m_MinSpeed = 0.3f;
        [Tooltip("Below this height (real metres) it's the floor.")]
        [SerializeField] float m_FloorHeight = 0.3f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;
        [Tooltip("What it's made of, for its knock: glass, other:ceramic, metal, other:bottle, shard, or empty for something small and light.")]
        [SerializeField] string m_Material = "";

        float m_Quiet;

        /// <summary>What it's made of (see the tooltip on the field).</summary>
        public string material => m_Material;

        /// <summary>Gives <paramref name="go"/> a knock (or updates the one it has).</summary>
        public static DropSound AddTo(GameObject go, float worldScale, string material = null)
        {
            if (!go.TryGetComponent(out DropSound drop))
                drop = go.AddComponent<DropSound>();
            drop.m_WorldScale = worldScale;
            if (material != null)
                drop.m_Material = material;
            return drop;
        }

        /// <summary>A guess at what a prop is made of, from its name and its mesh's name.</summary>
        public static string MaterialOf(GameObject go)
        {
            string n = go.name.ToLowerInvariant();
            if (n.StartsWith("food"))
                return "";
            var filter = go.GetComponentInChildren<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
                n += " " + filter.sharedMesh.name.ToLowerInvariant();
            if (Any(n, "bottle"))
                return "other:bottle";
            if (Any(n, "glass", "goblet"))
                return "glass";
            if (Any(n, "fork", "knife", "spoon", "cutlery", "candle"))
                return "metal";
            if (Any(n, "plate", "dinner", "bowl", "salt", "pepper", "cup", "mug", "saucer", "sugar", "vase", "pot"))
                return "other:ceramic";
            return "";
        }

        static bool Any(string text, params string[] words)
        {
            foreach (var word in words)
                if (text.Contains(word))
                    return true;
            return false;
        }

        void OnCollisionEnter(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude / m_WorldScale;   // real metres per second
            if (Time.time < m_Quiet || speed < m_MinSpeed)
                return;
            m_Quiet = Time.time + 0.12f;
            var point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            if (string.IsNullOrEmpty(m_Material) && GameSound.Has("item_drop"))
            {
                GameSound.EventAt("item_drop", point, point.y < m_FloorHeight * m_WorldScale ? "tile" : "wood");
                return;
            }
            // a gentle set-down is soft; a drop or a knock-over is full
            float loudness = Mathf.Clamp01(0.3f + (speed - m_MinSpeed) * 0.6f);
            PropSounds.Play(PropSounds.KnockFor(m_Material), point, loudness, m_WorldScale);
        }
    }
}
