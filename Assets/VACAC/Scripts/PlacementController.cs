using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// Selecting, placing, snapping, rotating and deleting conveyors,
    /// plus save/load and undo of the layout.
    /// </summary>
    public class PlacementController : MonoBehaviour
    {
        public static PlacementController Instance { get; private set; }

        public Camera cam;
        [Tooltip("Grid size in metres for free placement.")]
        public float gridSize = 0.25f;
        [Tooltip("How close (metres) a ghost must be to an open end to snap. 0 = auto.")]
        public float snapRadius = 0f;

        public Conveyor Ghost { get; private set; }
        public int GhostType { get; private set; } = -1;
        public bool Snapped { get; private set; }
        public Conveyor Selected { get; private set; }
        public string LastMessage { get; private set; } = "";

        float ghostYaw;
        Transform ghostMarker, selectMarker;
        Renderer ghostMarkerR, selectMarkerR;
        readonly Stack<string> undo = new Stack<string>();

        static readonly Color FreeColor = new Color(0.85f, 0.85f, 0.85f);
        static readonly Color SnapColor = new Color(0.2f, 0.85f, 0.3f);
        static readonly Color SelectColor = new Color(1f, 0.8f, 0.1f);

        string LayoutPath => Path.Combine(Application.persistentDataPath, "conveyor_layout.json");

        void Awake()
        {
            Instance = this;
            if (cam == null) cam = Camera.main;
            ghostMarker = MakeMarker("GhostMarker", out ghostMarkerR);
            selectMarker = MakeMarker("SelectionMarker", out selectMarkerR);
        }

        void Start()
        {
            var cat = ConveyorCatalog.Instance;
            if (snapRadius <= 0f && cat != null && cat.conveyors.Count > 0)
            {
                // Auto: 40% of the first conveyor's length.
                var probe = Conveyor.Create(0, true);
                snapRadius = Mathf.Max(0.5f, probe.Length * 0.4f);
                Destroy(probe.gameObject);
            }
            BuildDemoLine();
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var cat = ConveyorCatalog.Instance;
            if (cat == null) return;

            Vector2 mp = InputBridge.MousePosition;
            bool overUI = ConveyorUI.Instance != null && ConveyorUI.Instance.IsOverUI(mp);

            // Hotkeys 1..9 pick a conveyor type.
            int n = Mathf.Min(9, cat.conveyors.Count);
            for (int i = 0; i < n; i++)
                if (InputBridge.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) BeginPlacing(i);

            if (InputBridge.GetKeyDown(KeyCode.Escape) || (InputBridge.MouseDown(1) && !overUI))
            {
                if (Ghost != null) CancelPlacing();
                else Selected = null;
            }

            if (InputBridge.Ctrl && InputBridge.GetKeyDown(KeyCode.Z)) Undo();

            if (InputBridge.GetKeyDown(KeyCode.Space) && SimulationManager.Instance != null)
                SimulationManager.Instance.SetPaused(!SimulationManager.Instance.Paused);

            if (Ghost != null) UpdateGhost(mp, overUI);
            else UpdateSelection(mp, overUI);

            UpdateMarkers();
        }

        // ------------------------------------------------------------------ placing

        public void BeginPlacing(int type)
        {
            CancelPlacing();
            Selected = null;
            GhostType = type;
            Ghost = Conveyor.Create(type, true);
        }

        public void CancelPlacing()
        {
            if (Ghost != null) Destroy(Ghost.gameObject);
            Ghost = null;
            GhostType = -1;
            Snapped = false;
        }

        void UpdateGhost(Vector2 mp, bool overUI)
        {
            if (InputBridge.GetKeyDown(KeyCode.R)) ghostYaw = (ghostYaw + 90f) % 360f;
            if (!GroundPoint(mp, out Vector3 gp)) return;

            gp.x = Mathf.Round(gp.x / gridSize) * gridSize;
            gp.z = Mathf.Round(gp.z / gridSize) * gridSize;
            gp.y = 0f;

            Quaternion rot = Quaternion.Euler(0f, ghostYaw, 0f);
            Vector3 pos = gp;

            // Try snapping: ghost input -> open output, or ghost output -> open input.
            Snapped = false;
            float best = snapRadius;
            Vector3 gIn = pos + rot * Ghost.localIn;
            Vector3 gOut = pos + rot * Ghost.localOut;
            Vector3 bestPos = pos;
            Quaternion bestRot = rot;

            foreach (var c in Conveyor.All)
            {
                if (c.next == null)
                {
                    float d = FlatDistance(gIn, c.OutW);
                    if (d < best)
                    {
                        Quaternion r = Quaternion.LookRotation(c.FlatDir, Vector3.up);
                        best = d;
                        bestRot = r;
                        bestPos = c.OutW - r * Ghost.localIn;
                        Snapped = true;
                    }
                }
                if (c.prev == null)
                {
                    float d = FlatDistance(gOut, c.InW);
                    if (d < best)
                    {
                        Quaternion r = Quaternion.LookRotation(c.FlatDir, Vector3.up);
                        Vector3 p = c.InW - r * Ghost.localOut;
                        if (p.y < -0.05f) continue; // would sink below the floor
                        best = d;
                        bestRot = r;
                        bestPos = p;
                        Snapped = true;
                    }
                }
            }

            Ghost.transform.SetPositionAndRotation(bestPos, bestRot);

            if (InputBridge.MouseDown(0) && !overUI)
            {
                PushUndo();
                var placed = Conveyor.Create(GhostType, false);
                placed.transform.SetPositionAndRotation(bestPos, bestRot);
                Conveyor.Relink();
                LastMessage = Snapped ? "Placed and snapped " + placed.DisplayName : "Placed " + placed.DisplayName;
                // Ghost stays active so lines can be chained quickly.
            }
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        bool GroundPoint(Vector2 screen, out Vector3 point)
        {
            point = Vector3.zero;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        // ------------------------------------------------------------------ selection

        void UpdateSelection(Vector2 mp, bool overUI)
        {
            if (InputBridge.MouseDown(0) && !overUI && cam != null)
            {
                Selected = null;
                Ray ray = cam.ScreenPointToRay(mp);
                var hits = Physics.RaycastAll(ray, 1000f, ~0, QueryTriggerInteraction.Collide);
                float bestDist = float.MaxValue;
                foreach (var h in hits)
                {
                    var c = h.collider.GetComponentInParent<Conveyor>();
                    if (c != null && !c.isGhost && h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        Selected = c;
                    }
                }
            }

            if (Selected != null)
            {
                if (InputBridge.GetKeyDown(KeyCode.Delete) || InputBridge.GetKeyDown(KeyCode.Backspace))
                    DeleteSelected();
                else if (InputBridge.GetKeyDown(KeyCode.R))
                    RotateSelected();
            }
        }

        public void Select(Conveyor c)
        {
            CancelPlacing();
            Selected = c;
        }

        public void DeleteSelected()
        {
            if (Selected == null) return;
            PushUndo();
            Conveyor.Remove(Selected);
            Selected = null;
            Conveyor.Relink();
            LastMessage = "Conveyor deleted";
        }

        public void RotateSelected()
        {
            if (Selected == null) return;
            PushUndo();
            Vector3 pivot = Selected.transform.TransformPoint(Selected.footCenter);
            Selected.transform.RotateAround(pivot, Vector3.up, 90f);
            Conveyor.Relink();
        }

        // ------------------------------------------------------------------ markers

        Transform MakeMarker(string name, out Renderer r)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Destroy(g.GetComponent<Collider>());
            r = g.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.SetActive(false);
            return g.transform;
        }

        void UpdateMarkers()
        {
            ShowMarker(ghostMarker, ghostMarkerR, Ghost, Snapped ? SnapColor : FreeColor);
            ShowMarker(selectMarker, selectMarkerR, Ghost == null ? Selected : null, SelectColor);
        }

        static void ShowMarker(Transform m, Renderer r, Conveyor c, Color col)
        {
            if (c == null) { m.gameObject.SetActive(false); return; }
            m.gameObject.SetActive(true);
            Vector3 centre = c.transform.TransformPoint(c.footCenter);
            m.position = new Vector3(centre.x, 0.012f, centre.z);
            m.rotation = Quaternion.Euler(0f, c.transform.eulerAngles.y, 0f);
            m.localScale = new Vector3(c.footSize.x + 0.2f, 0.02f, c.footSize.z + 0.2f);
            r.material.color = col;
        }

        // ------------------------------------------------------------------ layouts

        [Serializable] class LayoutItem { public int type; public Vector3 pos; public float yaw; }
        [Serializable] class Layout { public List<LayoutItem> items = new List<LayoutItem>(); }

        string SerializeLayout()
        {
            var layout = new Layout();
            foreach (var c in Conveyor.All)
                layout.items.Add(new LayoutItem { type = c.typeIndex, pos = c.transform.position, yaw = c.transform.eulerAngles.y });
            return JsonUtility.ToJson(layout, true);
        }

        void ApplyLayout(string json)
        {
            ClearAll(false);
            var layout = JsonUtility.FromJson<Layout>(json);
            if (layout == null) return;
            int count = ConveyorCatalog.Instance.conveyors.Count;
            foreach (var it in layout.items)
            {
                if (it.type < 0 || it.type >= count) continue;
                var c = Conveyor.Create(it.type, false);
                c.transform.SetPositionAndRotation(it.pos, Quaternion.Euler(0f, it.yaw, 0f));
            }
            Conveyor.Relink();
        }

        void PushUndo()
        {
            undo.Push(SerializeLayout());
            if (undo.Count > 50)
            {
                // Trim oldest entries.
                var arr = undo.ToArray();
                undo.Clear();
                for (int i = 49; i >= 0; i--) undo.Push(arr[i]);
            }
        }

        public bool CanUndo => undo.Count > 0;

        public void Undo()
        {
            if (undo.Count == 0) return;
            CancelPlacing();
            Selected = null;
            ApplyLayout(undo.Pop());
            LastMessage = "Undo";
        }

        public void SaveLayout()
        {
            try
            {
                File.WriteAllText(LayoutPath, SerializeLayout());
                LastMessage = "Layout saved";
            }
            catch (Exception e) { LastMessage = "Save failed: " + e.Message; }
        }

        public void LoadLayout()
        {
            if (!File.Exists(LayoutPath)) { LastMessage = "No saved layout yet"; return; }
            PushUndo();
            ApplyLayout(File.ReadAllText(LayoutPath));
            LastMessage = "Layout loaded";
        }

        public void ClearAll(bool recordUndo = true)
        {
            if (recordUndo && Conveyor.All.Count > 0) PushUndo();
            Selected = null;
            var copy = new List<Conveyor>(Conveyor.All);
            foreach (var c in copy) Conveyor.Remove(c);
        }

        /// <summary>Generic -> Incline -> Short -> Generic, snapped end to end.</summary>
        public void BuildDemoLine()
        {
            var cat = ConveyorCatalog.Instance;
            if (cat == null || cat.conveyors.Count == 0) return;
            if (Conveyor.All.Count > 0) PushUndo();
            ClearAll(false);

            int gen = Mathf.Max(0, cat.FindConveyor("generic"));
            int inc = cat.FindConveyor("incline");
            int sh = cat.FindConveyor("short");

            var first = Conveyor.Create(gen, false);
            first.transform.SetPositionAndRotation(new Vector3(0f, 0f, -first.Length * 1.5f), Quaternion.identity);
            Conveyor last = first;
            if (inc >= 0) last = Chain(last, inc);
            if (sh >= 0) last = Chain(last, sh);
            last = Chain(last, gen);
            Conveyor.Relink();
            LastMessage = "Demo line built";
        }

        static Conveyor Chain(Conveyor prev, int type)
        {
            var c = Conveyor.Create(type, false);
            Quaternion r = Quaternion.LookRotation(prev.FlatDir, Vector3.up);
            c.transform.SetPositionAndRotation(prev.OutW - r * c.localIn, r);
            return c;
        }
    }
}
