using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VACAC.EditorTools
{
    /// <summary>
    /// One-click setup: measures the provided FBX models (belt surface start/end,
    /// bounds, sensible scale), builds the demo scene and makes a Windows build.
    /// </summary>
    public static class VACACSetup
    {
        /// <summary>When true (automation), no dialogs are shown.</summary>
        public static bool Silent;

        static void Dialog(string msg)
        {
            Debug.Log("[VACAC] " + msg);
            if (!Silent) EditorUtility.DisplayDialog("VACAC", msg, "OK");
        }

        const string Root = "Assets/VACAC/BOUTIQUE/";
        const string ScenePath = "Assets/Scenes/ConveyorDemo.unity";
        const string BuildPath = "Builds/Windows/VACAC_ConveyorBuilder.exe";

        static readonly string[,] ConveyorAssets =
        {
            { Root + "Conveyors/VA_Conveyor_Belt_Generic.fbx", "Conveyor - Generic" },
            { Root + "Conveyors/VA_Conveyor_Belt_Short.fbx",   "Conveyor - Short" },
            { Root + "Conveyors/VA_incline_Conveyor_Belt.fbx", "Conveyor - Incline" },
        };

        static readonly string[,] ProductAssets =
        {
            { Root + "Products/VA_Cardboard_Box.fbx", "Box" },
            { Root + "Products/VA_Slim_Can.fbx",      "Can" },
        };

        // ------------------------------------------------------------------ scene

        [MenuItem("VACAC/1. Create Demo Scene", priority = 1)]
        public static void CreateScene()
        {
            if (!Silent && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var conveyors = new List<ConveyorType>();
            var products = new List<ProductType>();
            try
            {
                for (int i = 0; i < ConveyorAssets.GetLength(0); i++)
                {
                    EditorUtility.DisplayProgressBar("VACAC setup", "Measuring " + ConveyorAssets[i, 1], (float)i / 5f);
                    var t = MeasureConveyor(ConveyorAssets[i, 0], ConveyorAssets[i, 1]);
                    if (t != null) conveyors.Add(t);
                }
                for (int i = 0; i < ProductAssets.GetLength(0); i++)
                {
                    EditorUtility.DisplayProgressBar("VACAC setup", "Measuring " + ProductAssets[i, 1], (3f + i) / 5f);
                    var p = MeasureProduct(ProductAssets[i, 0], ProductAssets[i, 1]);
                    if (p != null) products.Add(p);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            if (conveyors.Count == 0)
            {
                Dialog("Conveyor models not found under " + Root + "\nImport the VACAC .unitypackage first.");
                return;
            }

            ApplyScales(conveyors, products);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Floor
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            var floorR = floor.GetComponent<MeshRenderer>();
            var floorMat = new Material(floorR.sharedMaterial) { color = new Color(0.55f, 0.57f, 0.60f) };
            const string matPath = "Assets/VACAC/Floor.mat";
            AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(floorMat, matPath);
            floorR.sharedMaterial = floorMat;

            // Light
            var light = Object.FindAnyObjectByType<Light>();
            if (light != null)
            {
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                light.shadows = LightShadows.Soft;
            }

            // Systems
            var systems = new GameObject("Conveyor System");
            var cat = systems.AddComponent<ConveyorCatalog>();
            cat.conveyors = conveyors;
            cat.products = products;
            systems.AddComponent<SimulationManager>();
            var pc = systems.AddComponent<PlacementController>();
            systems.AddComponent<ConveyorUI>();

            // Camera
            var cam = Camera.main;
            if (cam != null)
            {
                var cc = cam.gameObject.AddComponent<CameraController>();
                cc.distance = 9f;
                cc.pivot = new Vector3(0f, 0.5f, 0f);
                cam.farClipPlane = 500f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.13f, 0.15f, 0.19f);
                pc.cam = cam;
            }

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            Dialog("Demo scene created at " + ScenePath + " and added to Build Settings. Press Play to try it.");
        }

        // ------------------------------------------------------------------ build

        [MenuItem("VACAC/2. Build Windows Player", priority = 2)]
        public static void BuildWindows()
        {
            if (!File.Exists(ScenePath))
            {
                Dialog("Run 'VACAC/1. Create Demo Scene' first.");
                return;
            }
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[VACAC] Build succeeded: " + BuildPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
                if (!Silent) EditorUtility.RevealInFinder(BuildPath);
            }
            else
            {
                Dialog("Build failed: " + report.summary.result + ". Check the Console. Is 'Windows Build Support' installed?");
            }
        }

        // ------------------------------------------------------------------ measuring

        static Bounds RendererBounds(GameObject inst)
        {
            var rs = inst.GetComponentsInChildren<Renderer>();
            var b = new Bounds(inst.transform.position, Vector3.zero);
            bool has = false;
            foreach (var r in rs)
            {
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// Finds the belt surface at both ends: the highest vertex near the belt's
        /// centre line at each end (side rails are excluded by the lateral window).
        /// The lower end becomes the input, so inclines always run uphill.
        /// </summary>
        static ConveyorType MeasureConveyor(string path, string displayName)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) { Debug.LogError("[VACAC] Missing model: " + path); return null; }

            var inst = Object.Instantiate(model);
            try
            {
                Bounds b = RendererBounds(inst);
                bool alongX = b.size.x >= b.size.z;
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                Vector3 lat = alongX ? Vector3.forward : Vector3.right;
                float half = alongX ? b.extents.x : b.extents.z;
                float latHalf = alongX ? b.extents.z : b.extents.x;
                float endAlong = half * 0.85f;
                Vector3 c = b.center;
                Vector3 endA = c - axis * endAlong;
                Vector3 endB = c + axis * endAlong;

                // Cast a vertical ray at each end of the belt's centre line against every
                // triangle and keep the highest hit: that is the belt's top surface there.
                float hA = float.NegativeInfinity, hB = float.NegativeInfinity;
                int total = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    Vector3[] verts;
                    int[] tris;
                    try { verts = mesh.vertices; tris = mesh.triangles; }
                    catch { continue; }
                    Matrix4x4 m = mf.transform.localToWorldMatrix;
                    var w = new Vector3[verts.Length];
                    for (int i = 0; i < verts.Length; i++) w[i] = m.MultiplyPoint3x4(verts[i]);
                    total += tris.Length / 3;
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        Vector3 a = w[tris[i]], bb = w[tris[i + 1]], cc = w[tris[i + 2]];
                        if (TopHit(a, bb, cc, endA.x, endA.z, out float yA) && yA > hA) hA = yA;
                        if (TopHit(a, bb, cc, endB.x, endB.z, out float yB) && yB > hB) hB = yB;
                    }
                }
                int nA = float.IsNegativeInfinity(hA) ? 0 : 1, nB = float.IsNegativeInfinity(hB) ? 0 : 1;
                if (float.IsNegativeInfinity(hA)) hA = b.max.y;
                if (float.IsNegativeInfinity(hB)) hB = b.max.y;

                // Probe points are 15% in from the ends (clear of rollers); move the snap points
                // out to the real ends, extending the measured slope, so belts butt together.
                float probe = endAlong, edge = half * 0.995f;
                float slope = (hB - hA) / (2f * probe);
                endA = c - axis * edge; endA.y = hA - slope * (edge - probe);
                endB = c + axis * edge; endB.y = hB + slope * (edge - probe);

                var t = new ConveyorType { displayName = displayName, model = model, bounds = b };
                if (hA <= hB) { t.calibIn = endA; t.calibOut = endB; }
                else { t.calibIn = endB; t.calibOut = endA; }

                Debug.Log($"[VACAC] {displayName}: size {b.size}, centre {b.center}, tris {total}, hitA {nA} h {hA:0.000}, hitB {nB} h {hB:0.000}, in {t.calibIn}, out {t.calibOut}");
                return t;
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>Height where a vertical line at (x,z) crosses triangle abc, if it does.</summary>
        static bool TopHit(Vector3 a, Vector3 b, Vector3 c, float x, float z, out float y)
        {
            y = 0f;
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Mathf.Abs(d) < 1e-10f) return false;
            float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
            float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-5f || l2 < -1e-5f || l3 < -1e-5f) return false;
            y = l1 * a.y + l2 * b.y + l3 * c.y;
            return true;
        }

        static ProductType MeasureProduct(string path, string displayName)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) { Debug.LogError("[VACAC] Missing model: " + path); return null; }
            var inst = Object.Instantiate(model);
            try
            {
                return new ProductType { displayName = displayName, model = model, bounds = RendererBounds(inst) };
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>
        /// Keeps real-world units if the models look like metres; otherwise rescales so the
        /// generic belt is 3 m long. Products are sized to sit sensibly on the belt.
        /// </summary>
        static void ApplyScales(List<ConveyorType> conveyors, List<ProductType> products)
        {
            var reference = conveyors[0];
            float rawLen = Mathf.Max(reference.bounds.size.x, reference.bounds.size.z);
            float rawWidth = Mathf.Min(reference.bounds.size.x, reference.bounds.size.z);
            float s = (rawLen >= 0.5f && rawLen <= 12f) ? 1f : 3f / Mathf.Max(rawLen, 1e-4f);
            foreach (var c in conveyors) c.scale = s;

            float width = rawWidth * s;
            float[] unitGuesses = { 1f, 0.01f, 0.001f, 0.0254f, 10f, 100f };
            foreach (var p in products)
            {
                Vector3 sz = p.bounds.size;
                float rawMax = Mathf.Max(sz.x, sz.y, sz.z, 1e-5f);
                p.scale = s;
                bool found = false;
                foreach (float u in unitGuesses)
                {
                    float m = rawMax * s * u;
                    if (m >= 0.05f && m <= 0.75f * width) { p.scale = s * u; found = true; break; }
                }
                if (!found) p.scale = 0.4f * width / rawMax;
                Debug.Log($"[VACAC] {p.displayName}: raw size {sz}, scale {p.scale}, final size {sz * p.scale}");
            }
            Debug.Log($"[VACAC] Conveyor scale {s}, belt width {width:0.00} m");
        }
    }
}
