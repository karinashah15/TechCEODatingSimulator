using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TechCeoDatingSim.DateScene
{
    /// <summary>
    /// Shatters the object into physics shards when it hits something hard enough (thrown,
    /// dropped from a height, or slammed down). Shards use the object's own material, stay in
    /// the scene for good, and can be picked up like any other prop. Children matching
    /// <see cref="m_DetachPrefix"/> (e.g. the food on a plate) don't shatter: they fall loose
    /// as their own pickable props.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Breakable : MonoBehaviour
    {
        [Tooltip("Impact speed (real-world m/s) needed to break when dropped, thrown or knocked. Gently setting it down won't.")]
        [SerializeField] float m_BreakSpeed = 2.2f;
        [Tooltip("While held: how fast your hand must be moving (real-world m/s) when it hits something for it to break. " +
                 "Setting it down is well under this; slamming it is over.")]
        [SerializeField] float m_SlamSpeed = 1.5f;
        [Tooltip("How much breaking this fills the date's anger bar (1 = the whole bar).")]
        [Range(0f, 1f)]
        [SerializeField] float m_Anger = 0.2f;
        [Tooltip("World units per real-world metre (the restaurant is built ~4.255x).")]
        [SerializeField] float m_WorldScale = 4.255f;
        [SerializeField] int m_ShardCount = 14;
        [SerializeField] AudioClip m_BreakSound;
        [Tooltip("Children whose names start with this survive the break and fall loose as " +
                 "their own grabbable props (e.g. \"Food_\" on a plate). Leave empty to shatter everything.")]
        [SerializeField] string m_DetachPrefix = "";
        [Tooltip("Mass of each piece that falls loose.")]
        [SerializeField] float m_DetachedMass = 0.25f;

        // If it's let go while still pressed against something (e.g. set down with the hand
        // dipping into the table), the first moments read as a hard hit; until it comes free of
        // what it was touching, or this much time passes, it takes a much harder impact to break.
        // Throws and drops released in mid-air get no grace.
        const float k_ReleaseGrace = 0.3f;
        const float k_ReleaseGraceMultiplier = 2.5f;

        /// <summary>Raised whenever any breakable object shatters.</summary>
        public static event System.Action<Breakable> broken;

        static Mesh s_ShardMesh;
        bool m_Broken;
        float m_SpawnTime;
        float m_ReleaseTime = float.NegativeInfinity;
        bool m_ReleasedTouching;
        readonly HashSet<Collider> m_Touching = new HashSet<Collider>();
        Collider[] m_OwnColliders;
        XRBaseInteractable m_Interactable;

        void Awake()
        {
            m_SpawnTime = Time.time;
            if (TryGetComponent(out m_Interactable))
                m_Interactable.selectExited.AddListener(OnReleased);
        }

        void OnDestroy()
        {
            if (m_Interactable != null)
                m_Interactable.selectExited.RemoveListener(OnReleased);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Interactable.isSelected)
                return; // the other hand still has it
            m_ReleaseTime = Time.time;
            m_ReleasedTouching = StillTouchingSomething();
        }

        // Contact bookkeeping can go stale (nothing reports the end of a contact when the other
        // object is destroyed or the pair stops colliding), so check what's really still there.
        bool StillTouchingSomething()
        {
            m_OwnColliders ??= GetComponentsInChildren<Collider>();
            float slack = 0.01f * m_WorldScale;
            m_Touching.RemoveWhere(other =>
            {
                if (other == null || !other.enabled || !other.gameObject.activeInHierarchy)
                    return true;
                var theirs = other.bounds;
                theirs.Expand(slack);
                foreach (var own in m_OwnColliders)
                    if (own != null && own.enabled && theirs.Intersects(own.bounds) && !Physics.GetIgnoreCollision(own, other))
                        return false;
                return true;
            });
            return m_Touching.Count > 0;
        }

        void OnCollisionExit(Collision collision)
        {
            m_Touching.Remove(collision.collider);
            if (m_Touching.Count == 0)
                m_ReleasedTouching = false;
        }

        void OnCollisionEnter(Collision collision)
        {
            m_Touching.Add(collision.collider);

            // ignore the first moment while props settle onto the table
            if (m_Broken || Time.time - m_SpawnTime < 1f)
                return;

            // Held objects follow the hand by velocity, so pressing one into the table reads as a
            // violent hit even when the hand is barely moving. For anything involving a held object,
            // judge by how fast the holding hand is actually moving: a slam breaks, setting down doesn't.
            var holder = HeldBy(m_Interactable, out bool held);
            if (!held)
                holder = HeldBy(collision.rigidbody, out held);
            if (held)
            {
                float hand = holder != null ? holder.handSpeed : 0f;
                if (hand >= m_SlamSpeed && collision.relativeVelocity.magnitude >= m_SlamSpeed * 0.5f * m_WorldScale)
                    Break(collision.GetContact(0).point, collision.relativeVelocity);
                return;
            }

            float threshold = m_BreakSpeed * m_WorldScale;
            if (m_ReleasedTouching && Time.time - m_ReleaseTime < k_ReleaseGrace)
                threshold *= k_ReleaseGraceMultiplier;
            if (collision.relativeVelocity.magnitude >= threshold)
                Break(collision.GetContact(0).point, collision.relativeVelocity);
        }

        static GrabDistanceLimit HeldBy(XRBaseInteractable interactable, out bool held)
        {
            held = interactable != null && interactable.isSelected;
            return held && interactable.TryGetComponent(out GrabDistanceLimit limit) ? limit : null;
        }

        static GrabDistanceLimit HeldBy(Rigidbody body, out bool held)
        {
            held = false;
            return body != null && body.TryGetComponent(out XRBaseInteractable interactable) ? HeldBy(interactable, out held) : null;
        }

        public void Break(Vector3 point, Vector3 impactVelocity)
        {
            if (m_Broken)
                return;
            m_Broken = true;
            DateAnger.Report(m_Anger);
            broken?.Invoke(this);

            var rb = GetComponent<Rigidbody>();
            var velocity = rb != null && !rb.isKinematic ? rb.linearVelocity : Vector3.zero;
            var baseVelocity = velocity * 0.3f;

            // Release this object's colliders from the interaction system first, otherwise the
            // loose pieces can't register them for their own grab interactables.
            foreach (var interactable in GetComponents<XRBaseInteractable>())
                interactable.enabled = false;
            DetachLoosePieces(velocity);

            // (not the drink in a glass: the shards are glass)
            var renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(), r => r.name != "Drink");
            if (renderers.Length == 0) { Destroy(gameObject); return; }
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);

            // the smash: this object's own clip if it has one, else glass or china smashing (made
            // on the spot, see PropSounds); its shards tinkle as they land (see DropSound)
            string material = TryGetComponent(out DropSound drop) ? drop.material : DropSound.MaterialOf(gameObject);
            if (m_BreakSound != null)
                AudioSource.PlayClipAtPoint(m_BreakSound, point);
            else
                PropSounds.Play(PropSounds.ShatterFor(material), point, 1f, m_WorldScale);

            if (s_ShardMesh == null)
                s_ShardMesh = BuildShardMesh();

            for (int i = 0; i < m_ShardCount; i++)
            {
                var source = renderers[i % renderers.Length];
                var shard = new GameObject(name + " Shard");
                shard.transform.position = new Vector3(
                    Random.Range(bounds.min.x, bounds.max.x),
                    Random.Range(bounds.min.y, bounds.max.y),
                    Random.Range(bounds.min.z, bounds.max.z));
                shard.transform.rotation = Random.rotation;
                shard.transform.localScale = Vector3.one * size * Random.Range(0.12f, 0.28f);
                shard.AddComponent<MeshFilter>().sharedMesh = s_ShardMesh;
                shard.AddComponent<MeshRenderer>().sharedMaterial = source.sharedMaterial;
                var col = shard.AddComponent<BoxCollider>();
                col.size = new Vector3(1f, 0.15f, 1f);
                var srb = shard.AddComponent<Rigidbody>();
                srb.mass = 0.05f;
                srb.interpolation = RigidbodyInterpolation.Interpolate;
                srb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                var outward = (shard.transform.position - bounds.center).normalized;
                srb.linearVelocity = baseVelocity + outward * Random.Range(0.6f, 1.6f) * m_WorldScale + Vector3.up * Random.Range(0.3f, 1f) * m_WorldScale;
                srb.angularVelocity = Random.insideUnitSphere * 15f;
                MakeGrabbable(shard);
                DropSound.AddTo(shard, m_WorldScale, "shard");
            }

            Destroy(gameObject);
        }

        void DetachLoosePieces(Vector3 velocity)
        {
            if (string.IsNullOrEmpty(m_DetachPrefix))
                return;

            // matching descendants at any depth (food can be parented to the plate mesh),
            // skipping ones nested inside another match so each piece comes off whole
            var pieces = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                if (t == transform || !t.name.StartsWith(m_DetachPrefix))
                    continue;
                bool nested = false;
                for (var p = t.parent; p != null && p != transform; p = p.parent)
                    if (p.name.StartsWith(m_DetachPrefix)) { nested = true; break; }
                if (!nested)
                    pieces.Add(t);
            }

            // each piece keeps passing through the date only if the whole thing still was
            TryGetComponent(out TableProp source);
            var colliders = new List<Collider>();
            foreach (var piece in pieces)
            {
                piece.SetParent(null, true);

                var own = piece.GetComponentsInChildren<Collider>();
                if (own.Length == 0)
                    own = new Collider[] { piece.gameObject.AddComponent<BoxCollider>() };
                foreach (var c in own)
                    if (c is MeshCollider mesh)
                        mesh.convex = true; // a moving Rigidbody can't use a concave mesh collider

                var prb = piece.gameObject.AddComponent<Rigidbody>();
                prb.mass = m_DetachedMass;
                prb.interpolation = RigidbodyInterpolation.Interpolate;
                prb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                // pieces start out touching each other; keep them from springing apart
                prb.maxDepenetrationVelocity = 1f * m_WorldScale;
                prb.linearVelocity = velocity * 0.6f + Random.insideUnitSphere * 0.3f * m_WorldScale + Vector3.up * 0.4f * m_WorldScale;
                prb.angularVelocity = Random.insideUnitSphere * 4f;

                MakeGrabbable(piece.gameObject);
                piece.gameObject.AddComponent<TableProp>().ContinueFrom(source);
                colliders.AddRange(own);
            }

            // food from the same plate overlaps; let those pieces pass through each other
            for (int a = 0; a < colliders.Count; a++)
            for (int b = a + 1; b < colliders.Count; b++)
                Physics.IgnoreCollision(colliders[a], colliders[b]);
        }

        void MakeGrabbable(GameObject shard)
        {
            var grab = shard.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.useDynamicAttach = true;
            GrabDistanceLimit.Apply(grab, DateScenePhysics.instance, m_WorldScale);
        }

        static Mesh BuildShardMesh()
        {
            // a thin, irregular triangular sliver; every face gets its own vertices so it shades
            // flat and sharp, and faces wind clockwise seen from outside (Unity's front side)
            var b = new[] { new Vector3(-0.5f, -0.05f, -0.4f), new Vector3(0.5f, -0.05f, -0.2f), new Vector3(0.05f, -0.05f, 0.5f) };
            var t = new Vector3[3];
            for (int i = 0; i < 3; i++)
                t[i] = new Vector3(b[i].x, 0.05f, b[i].z);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Face(params Vector3[] corners)
            {
                int start = vertices.Count;
                vertices.AddRange(corners);
                for (int i = 1; i + 1 < corners.Length; i++)
                {
                    triangles.Add(start);
                    triangles.Add(start + i);
                    triangles.Add(start + i + 1);
                }
            }

            Face(b[0], b[1], b[2]); // underside
            Face(t[0], t[2], t[1]); // top
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                Face(b[i], t[i], t[j], b[j]); // edges
            }

            var m = new Mesh { name = "Shard" };
            m.SetVertices(vertices);
            m.SetTriangles(triangles, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
