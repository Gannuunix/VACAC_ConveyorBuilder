using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// A product carried by conveyors. While on a belt it is kinematic and
    /// positioned by its conveyor; at the end of a line it is released to physics.
    /// </summary>
    public class Product : MonoBehaviour
    {
        public static int ActiveCount { get; private set; }

        public int typeIndex;
        public float distance;      // metres travelled along the current conveyor
        public float halfLength;    // used for spacing on the belt

        Rigidbody rb;
        bool released;
        float releasedAt;
        const float DespawnAfter = 8f;

        public static Product Create(int typeIndex)
        {
            var t = ConveyorCatalog.Instance.products[typeIndex];
            var go = new GameObject(t.displayName);
            var p = go.AddComponent<Product>();
            p.typeIndex = typeIndex;

            // Model is offset so the product's root sits at the bottom-centre of its bounds.
            var holder = new GameObject("Model").transform;
            holder.SetParent(go.transform, false);
            Vector3 bottomCentre = new Vector3(t.bounds.center.x, t.bounds.min.y, t.bounds.center.z);
            holder.localScale = Vector3.one * t.scale;
            holder.localPosition = -bottomCentre * t.scale;
            if (t.model != null) Instantiate(t.model, holder, false);

            Vector3 size = t.bounds.size * t.scale;
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;

            p.halfLength = t.HalfLength;
            p.rb = go.AddComponent<Rigidbody>();
            p.rb.isKinematic = true;
            p.rb.mass = 1f;

            ActiveCount++;
            return p;
        }

        public void AttachTo(Conveyor c, float d)
        {
            released = false;
            rb.isKinematic = true;
            distance = d;
            PlaceOn(c, d);
        }

        public void PlaceOn(Conveyor c, float d)
        {
            Vector3 a = c.InW, b = c.OutW;
            Vector3 dir = b - a;
            float len = dir.magnitude;
            float t = len > 1e-4f ? Mathf.Clamp01(d / len) : 0f;
            Quaternion rot = len > 1e-4f ? Quaternion.LookRotation(dir / len, Vector3.up) : c.transform.rotation;
            transform.SetPositionAndRotation(Vector3.Lerp(a, b, t), rot);
        }

        /// <summary>Hand the product over to physics (falls off the end of a line).</summary>
        public void Release(Vector3 velocity)
        {
            released = true;
            releasedAt = Time.time;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = velocity;
#else
            rb.velocity = velocity;
#endif
        }

        void Update()
        {
            if (released && (Time.time - releasedAt > DespawnAfter || transform.position.y < -20f))
                Destroy(gameObject);
        }

        void OnDestroy()
        {
            ActiveCount--;
        }
    }
}
