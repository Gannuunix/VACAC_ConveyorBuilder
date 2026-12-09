using System.Collections.Generic;
using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// A placed conveyor. Each conveyor has an input and output snap point on its
    /// belt surface. Products travel in a straight line from input to output and
    /// are handed to the next conveyor if one is snapped on; otherwise they fall off.
    ///
    /// Root transform convention: origin = bottom-centre of the model's bounds,
    /// +Z = direction of travel. This makes placement and snapping simple.
    /// </summary>
    public class Conveyor : MonoBehaviour
    {
        public static readonly List<Conveyor> All = new List<Conveyor>();
        static bool quitting;

        public int typeIndex;
        public bool isGhost;
        public float speedMultiplier = 1f;

        [HideInInspector] public Vector3 localIn;
        [HideInInspector] public Vector3 localOut;
        [HideInInspector] public Vector3 footCenter;
        [HideInInspector] public Vector3 footSize;

        public Conveyor next;
        public Conveyor prev;

        // Products on this belt, ordered front (closest to output) first.
        readonly List<Product> items = new List<Product>();
        float spawnTimer;

        public Vector3 InW => transform.TransformPoint(localIn);
        public Vector3 OutW => transform.TransformPoint(localOut);
        public float Length => Vector3.Distance(InW, OutW);
        public int ItemCount => items.Count;
        public string DisplayName => ConveyorCatalog.Instance.conveyors[typeIndex].displayName;

        public Vector3 FlatDir
        {
            get
            {
                Vector3 d = OutW - InW;
                d.y = 0f;
                return d.sqrMagnitude > 1e-6f ? d.normalized : transform.forward;
            }
        }

        // ------------------------------------------------------------------ creation

        public static Conveyor Create(int typeIndex, bool ghost)
        {
            var t = ConveyorCatalog.Instance.conveyors[typeIndex];
            var go = new GameObject(ghost ? "Ghost - " + t.displayName : t.displayName);
            var c = go.AddComponent<Conveyor>();
            c.typeIndex = typeIndex;
            c.isGhost = ghost;
            c.speedMultiplier = t.speedMultiplier;
            c.Build(t);
            if (!ghost) All.Add(c);
            return c;
        }

        void Build(ConveyorType t)
        {
            // Rotate the model so its in->out direction faces +Z, and offset it so the
            // root sits at the bottom-centre of its bounds.
            Vector3 dirM = t.calibOut - t.calibIn;
            dirM.y = 0f;
            float yaw = dirM.sqrMagnitude > 1e-8f ? Mathf.Atan2(dirM.x, dirM.z) * Mathf.Rad2Deg : 0f;
            Quaternion r = Quaternion.Euler(0f, -yaw, 0f);
            Vector3 bc = new Vector3(t.bounds.center.x, t.bounds.min.y, t.bounds.center.z);
            float s = t.scale;

            var holder = new GameObject("Model").transform;
            holder.SetParent(transform, false);
            holder.localRotation = r;
            holder.localScale = Vector3.one * s;
            holder.localPosition = -(r * (bc * s));
            if (t.model != null) Instantiate(t.model, holder, false);

            localIn = r * ((t.calibIn - bc) * s);
            localOut = r * ((t.calibOut - bc) * s);

            // Box collider around the whole model (trigger: used for mouse selection only,
            // so falling products never get shoved by it).
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = new Vector3(
                    (i & 1) == 0 ? t.bounds.min.x : t.bounds.max.x,
                    (i & 2) == 0 ? t.bounds.min.y : t.bounds.max.y,
                    (i & 4) == 0 ? t.bounds.min.z : t.bounds.max.z);
                Vector3 q = r * ((p - bc) * s);
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = (min + max) * 0.5f;
            box.size = max - min;
            box.enabled = !isGhost;

            footCenter = box.center;
            footSize = box.size;
        }

        // ------------------------------------------------------------------ linking

        /// <summary>Re-link every conveyor whose output meets another conveyor's input.</summary>
        public static void Relink()
        {
            foreach (var c in All) { c.next = null; c.prev = null; c.RefreshSupports(); }
            const float tol = 0.05f;
            foreach (var a in All)
            {
                foreach (var b in All)
                {
                    if (a == b || a.next != null || b.prev != null) continue;
                    if ((a.OutW - b.InW).sqrMagnitude < tol * tol && Vector3.Dot(a.FlatDir, b.FlatDir) > 0.95f)
                    {
                        a.next = b;
                        b.prev = a;
                    }
                }
            }
        }

        Transform supports;
        static Material supportMat;

        /// <summary>Adds simple steel legs under conveyors that sit above the floor (e.g. after an incline).</summary>
        public void RefreshSupports()
        {
            if (supports != null) Destroy(supports.gameObject);
            supports = null;
            float h = transform.position.y;
            if (isGhost || h < 0.05f) return;

            supports = new GameObject("Supports").transform;
            supports.SetParent(transform, false);
            for (int end = 0; end < 2; end++)
            {
                float z = Mathf.Lerp(localIn.z, localOut.z, end == 0 ? 0.15f : 0.85f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(leg.GetComponent<Collider>());
                    leg.name = "Leg";
                    leg.transform.SetParent(supports, false);
                    leg.transform.localPosition = new Vector3(footCenter.x + side * footSize.x * 0.38f, -h * 0.5f + 0.02f, z);
                    leg.transform.localScale = new Vector3(0.07f, h + 0.04f, 0.07f);
                    var r = leg.GetComponent<Renderer>();
                    if (supportMat == null)
                    {
                        supportMat = new Material(r.sharedMaterial) { color = new Color(0.35f, 0.37f, 0.4f) };
                    }
                    r.sharedMaterial = supportMat;
                }
            }
        }

        /// <summary>Remove a conveyor from the world; products on it fall off.</summary>
        public static void Remove(Conveyor c)
        {
            if (c == null) return;
            All.Remove(c);
            c.ReleaseAll();
            Destroy(c.gameObject);
        }

        public void ReleaseAll()
        {
            Vector3 v = FlatDir * 0.5f;
            foreach (var p in items)
                if (p != null) p.Release(v);
            items.Clear();
        }

        // ------------------------------------------------------------------ products

        float Spacing(float halfA, float halfB)
        {
            var sim = SimulationManager.Instance;
            return halfA + halfB + (sim != null ? sim.gap : 0.15f);
        }

        /// <summary>Is there room at the start of this belt for a product of the given half-length?</summary>
        public bool CanAccept(float halfLength, float atDistance = 0f)
        {
            if (items.Count == 0) return true;
            Product back = items[items.Count - 1];
            return back.distance - atDistance >= Spacing(back.halfLength, halfLength);
        }

        public void Accept(Product p, float atDistance)
        {
            p.AttachTo(this, atDistance);
            items.Add(p); // newest product is always at the back
        }

        void Update()
        {
            if (isGhost) return;
            var sim = SimulationManager.Instance;
            if (sim == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed = sim.speed * speedMultiplier;
            float len = Length;

            for (int i = 0; i < items.Count; i++)
            {
                Product p = items[i];
                if (p == null) { items.RemoveAt(i); i--; continue; }

                float target = p.distance + speed * dt;

                // Queue behind the product in front.
                if (i > 0)
                    target = Mathf.Min(target, items[i - 1].distance - Spacing(items[i - 1].halfLength, p.halfLength));

                // Front product reaching the end of the belt.
                if (i == 0 && target >= len)
                {
                    float overflow = target - len;
                    if (next != null)
                    {
                        if (next.CanAccept(p.halfLength, overflow))
                        {
                            items.RemoveAt(i); i--;
                            next.Accept(p, overflow);
                            continue;
                        }
                        target = len; // wait for space on the next belt
                    }
                    else
                    {
                        items.RemoveAt(i); i--;
                        Vector3 dir = (OutW - InW).normalized;
                        p.Release(dir * speed);
                        sim.RegisterDelivered();
                        continue;
                    }
                }

                p.distance = Mathf.Max(p.distance, target);
                p.PlaceOn(this, p.distance);
            }

            // The head of every line spawns products.
            if (prev == null && sim.spawning)
            {
                spawnTimer += dt;
                if (spawnTimer >= sim.spawnInterval)
                {
                    int type = sim.PickProductType();
                    if (type >= 0 && CanAccept(ConveyorCatalog.Instance.products[type].HalfLength))
                    {
                        var prod = Product.Create(type);
                        Accept(prod, 0f);
                        sim.RegisterSpawned();
                        spawnTimer = 0f;
                    }
                }
            }
        }

        void OnApplicationQuit() => quitting = true;

        void OnDestroy()
        {
            All.Remove(this);
            if (!quitting) ReleaseAll();
        }
    }
}
