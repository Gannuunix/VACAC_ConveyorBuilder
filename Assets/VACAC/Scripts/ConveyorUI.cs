using UnityEngine;

namespace VACAC
{
    /// <summary>
    /// Immediate-mode UI: conveyor palette, simulation controls, stats, layout tools and help.
    /// IMGUI keeps the project free of extra UI packages and works with either input system.
    /// </summary>
    public class ConveyorUI : MonoBehaviour
    {
        public static ConveyorUI Instance { get; private set; }

        bool showHelp = true;
        float uiScale = 1f;
        Rect panelRect;
        Rect helpRect;
        GUIStyle title, small;

        const float PanelWidth = 290f;

        void Awake() => Instance = this;

        public bool IsOverUI(Vector2 screenPos)
        {
            Vector2 g = new Vector2(screenPos.x, Screen.height - screenPos.y) / uiScale;
            return panelRect.Contains(g) || (showHelp && helpRect.Contains(g));
        }

        void OnGUI()
        {
            var cat = ConveyorCatalog.Instance;
            var sim = SimulationManager.Instance;
            var pc = PlacementController.Instance;
            if (cat == null || sim == null || pc == null) return;

            uiScale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));

            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            }

            // ------------------------------------------------ main panel
            GUILayout.BeginArea(new Rect(10f, 10f, PanelWidth, Screen.height / uiScale - 20f));
            GUILayout.BeginVertical("box");

            GUILayout.Label("VACAC Conveyor Builder", title);

            GUILayout.Label("Place a conveyor");
            for (int i = 0; i < cat.conveyors.Count; i++)
            {
                bool active = pc.GhostType == i;
                string label = (i < 9 ? "[" + (i + 1) + "] " : "") + cat.conveyors[i].displayName + (active ? "  ◀" : "");
                if (GUILayout.Button(label))
                {
                    if (active) pc.CancelPlacing(); else pc.BeginPlacing(i);
                }
            }

            if (pc.Ghost != null)
            {
                GUILayout.Label(pc.Snapped ? "Snapped to an open end ✓" : "Free placement (grid)", small);
                GUILayout.Label("LMB place  •  R rotate  •  RMB/Esc cancel", small);
            }
            else if (pc.Selected != null)
            {
                GUILayout.Label("Selected: " + pc.Selected.DisplayName + "  (" + pc.Selected.ItemCount + " products)", small);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Rotate (R)")) pc.RotateSelected();
                if (GUILayout.Button("Delete (Del)")) pc.DeleteSelected();
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("Click a conveyor to select it.", small);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Simulation");
            if (GUILayout.Button(sim.Paused ? "▶ Resume (Space)" : "❚❚ Pause (Space)")) sim.SetPaused(!sim.Paused);
            sim.spawning = GUILayout.Toggle(sim.spawning, " Spawn products at line starts");

            GUILayout.Label("Belt speed: " + sim.speed.ToString("0.0") + " m/s", small);
            sim.speed = GUILayout.HorizontalSlider(sim.speed, 0.2f, 4f);
            GUILayout.Label("Spawn every: " + sim.spawnInterval.ToString("0.0") + " s", small);
            sim.spawnInterval = GUILayout.HorizontalSlider(sim.spawnInterval, 0.4f, 5f);

            string[] modes = new string[cat.products.Count + 1];
            modes[0] = "Mixed";
            for (int i = 0; i < cat.products.Count; i++) modes[i + 1] = cat.products[i].displayName;
            sim.productMode = GUILayout.Toolbar(Mathf.Clamp(sim.productMode, 0, modes.Length - 1), modes);

            GUILayout.Space(6f);
            GUILayout.Label("Stats");
            GUILayout.Label(
                "Conveyors: " + Conveyor.All.Count +
                "   Products in scene: " + Product.ActiveCount +
                "\nSpawned: " + sim.Spawned + "   Delivered: " + sim.Delivered +
                "\nThroughput: " + sim.ThroughputPerMinute + " / min", small);
            if (GUILayout.Button("Reset stats")) sim.ResetStats();

            GUILayout.Space(6f);
            GUILayout.Label("Layout");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Demo line")) pc.BuildDemoLine();
            if (GUILayout.Button("Clear")) pc.ClearAll();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save")) pc.SaveLayout();
            if (GUILayout.Button("Load")) pc.LoadLayout();
            GUI.enabled = pc.CanUndo;
            if (GUILayout.Button("Undo")) pc.Undo();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(pc.LastMessage)) GUILayout.Label(pc.LastMessage, small);
            showHelp = GUILayout.Toggle(showHelp, " Show controls");

            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                panelRect = new Rect(r.x + 10f, r.y + 10f, r.width, r.height);
            }
            GUILayout.EndArea();

            // ------------------------------------------------ help box
            if (showHelp)
            {
                float w = 300f, h = 190f;
                helpRect = new Rect(Screen.width / uiScale - w - 10f, 10f, w, h);
                GUILayout.BeginArea(helpRect, "Controls", "window");
                GUILayout.Label(
                    "1-3 / buttons   pick a conveyor\n" +
                    "Left click      place / select\n" +
                    "R               rotate ghost / selection\n" +
                    "Del             delete selection\n" +
                    "Right click/Esc cancel\n" +
                    "Ctrl+Z          undo\n" +
                    "Space           pause / resume\n" +
                    "WASD  Q/E       pan / rotate camera\n" +
                    "Middle drag     orbit    Scroll  zoom", small);
                GUILayout.EndArea();
            }
        }
    }
}
