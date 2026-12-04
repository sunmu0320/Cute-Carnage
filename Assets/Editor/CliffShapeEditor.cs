using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;

[CustomEditor(typeof(CliffShape)), CanEditMultipleObjects]
public class CliffShapeEditor : Editor
{
    // Editor-session values for the Add Lower Tier button (not saved on the cliff).
    static float tierDrop = 2.5f;
    static float tierSpread = 3f;

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "Draw Points → click on the ground in the Scene view. Click the first point again to close = plateau.\n" +
            "Leave it open = ridge (uses Thickness). Enter or Esc = stop drawing. Edit Points = drag existing points.",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Draw Points", GUILayout.Height(28)))
            {
                // Splines' own "Create Spline" tool is internal. It only adds knots to the selected container
                // while the Spline tool context is active; otherwise it spawns a new "Spline" GameObject.
                UnityEditor.EditorTools.ToolManager.SetActiveContext<UnityEditor.Splines.SplineToolContext>();
                var tool = System.Type.GetType("UnityEditor.Splines.CreateSplineTool, Unity.Splines.Editor");
                if (tool == null) Debug.LogWarning("Splines 'Create Spline' tool not found — pick it in the Scene view Tools overlay.");
                // Next editor tick, so the context has picked up the selected container first.
                else EditorApplication.delayCall += () => UnityEditor.EditorTools.ToolManager.SetActiveTool(tool);
                SceneView.lastActiveSceneView?.Focus();
            }
            if (GUILayout.Button("Edit Points", GUILayout.Height(28)))
            {
                UnityEditor.EditorTools.ToolManager.SetActiveContext<UnityEditor.Splines.SplineToolContext>();
                Tools.current = Tool.Move;
                SceneView.lastActiveSceneView?.Focus();
            }
        }

        if (DrawDefaultInspector())
            foreach (Object t in targets) CliffRebuild.Schedule((CliffShape)t);

        if (GUILayout.Button("Rebuild"))
            foreach (Object t in targets) CliffRebuild.RebuildNow((CliffShape)t);

        using (new EditorGUI.DisabledScope(targets.Length != 1))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("Add Lower Tier",
                    "Copy of this cliff, Tier Drop lower, outline pushed Tier Spread outward (open ridge: wider instead)."),
                    GUILayout.Height(24)))
                CliffRebuild.AddLowerTier((CliffShape)target, tierDrop, tierSpread);
            EditorGUIUtility.labelWidth = 40;
            tierDrop = EditorGUILayout.FloatField("Drop", tierDrop, GUILayout.Width(80));
            tierSpread = EditorGUILayout.FloatField("Spread", tierSpread, GUILayout.Width(80));
            EditorGUIUtility.labelWidth = 0;
        }

        foreach (Object t in targets)
            if (CliffRebuild.Errors.TryGetValue((CliffShape)t, out string error))
                EditorGUILayout.HelpBox(error, MessageType.Warning);
    }
}

/// <summary>Rebuilds cliffs 0.3s after their spline, values or an undo changed them (one-shot, no polling while idle).</summary>
[InitializeOnLoad]
public static class CliffRebuild
{
    const double Delay = 0.3;
    const string MaterialFolder = "Assets/Art/Materials/Cliff";
    public static readonly Dictionary<CliffShape, string> Errors = new Dictionary<CliffShape, string>();
    static readonly HashSet<CliffShape> pending = new HashSet<CliffShape>();
    static readonly HashSet<Spline> changedSplines = new HashSet<Spline>();
    static double due;
    static bool ticking;

    static CliffRebuild()
    {
        Spline.Changed += OnSplineChanged;
        Undo.undoRedoPerformed += () =>
        {
            foreach (CliffShape c in Selection.GetFiltered<CliffShape>(SelectionMode.Editable)) Schedule(c);
        };
    }

    public static void Schedule(CliffShape c)
    {
        if (c == null) return;
        pending.Add(c);
        Arm();
    }

    static void Arm()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { pending.Clear(); changedSplines.Clear(); return; }
        due = EditorApplication.timeSinceStartup + Delay;
        if (ticking) return;
        ticking = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < due) return;
        EditorApplication.update -= Tick;
        ticking = false;

        if (changedSplines.Count > 0)
        {
            foreach (CliffShape c in Object.FindObjectsByType<CliffShape>(FindObjectsSortMode.None))
            {
                var container = c.GetComponent<SplineContainer>();
                if (container != null && changedSplines.Contains(container.Spline)) pending.Add(c);
            }
            changedSplines.Clear();
        }
        foreach (CliffShape c in pending) RebuildNow(c);
        pending.Clear();
    }

    static bool snapping;

    /// <summary>Keeps cliff knots on the terrain: a knot that was added or moved is put where the camera ray
    /// through it meets the terrain (so a point clicked on an existing cliff top lands on the ground under the cursor).</summary>
    static void OnSplineChanged(Spline spline, int knotIndex, SplineModification modification)
    {
        changedSplines.Add(spline);
        Arm();
        if (snapping || knotIndex < 0 || knotIndex >= spline.Count) return;
        if (modification != SplineModification.KnotModified && modification != SplineModification.KnotInserted) return;
        CliffShape owner = null;
        foreach (CliffShape c in Object.FindObjectsByType<CliffShape>(FindObjectsSortMode.None))
            if (c.GetComponent<SplineContainer>()?.Spline == spline) { owner = c; break; }
        if (owner == null) return;

        Transform t = owner.transform;
        BezierKnot knot = spline[knotIndex];
        Vector3 world = t.TransformPoint((Vector3)knot.Position);
        if (!GroundHeight(world, out float groundY) || Mathf.Abs(world.y - groundY) < 0.02f) return;

        Vector3 target = new Vector3(world.x, groundY, world.z);
        Camera cam = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : null;
        // Follow the camera ray only for a modest slide (a click on a cliff top); a shallow ray or a knot pushed
        // far off the ground (e.g. dragged on the Y arrow) would land far away, so then just drop it straight down.
        if (cam != null && RaycastTerrain(new Ray(cam.transform.position, world - cam.transform.position), out Vector3 hit)
            && Vector2.Distance(new Vector2(hit.x, hit.z), new Vector2(world.x, world.z)) <= Mathf.Abs(world.y - groundY) * 3f)
            target = hit;
        knot.Position = t.InverseTransformPoint(target);
        snapping = true;
        try { spline[knotIndex] = knot; }
        finally { snapping = false; }
    }

    /// <summary>Straight down onto the terrain — for knots with no cursor to follow (old cliffs, undo).</summary>
    static void DropKnotsToGround(CliffShape c)
    {
        Spline spline = c.GetComponent<SplineContainer>()?.Spline;
        if (spline == null) return;
        snapping = true;
        try
        {
            for (int i = 0; i < spline.Count; i++)
            {
                BezierKnot knot = spline[i];
                Vector3 world = c.transform.TransformPoint((Vector3)knot.Position);
                if (!GroundHeight(world, out float groundY) || Mathf.Abs(world.y - groundY) < 0.02f) continue;
                knot.Position = c.transform.InverseTransformPoint(new Vector3(world.x, groundY, world.z));
                spline[i] = knot;
            }
        }
        finally { snapping = false; }
    }

    /// <summary>Duplicates the cliff one step lower: closed outline pushed `spread` outward along each knot's
    /// outward direction, open ridge made 2×spread wider. Gets its own mesh asset and a new seed.</summary>
    public static void AddLowerTier(CliffShape source, float drop, float spread)
    {
        GameObject go = Object.Instantiate(source.gameObject, source.transform.parent);
        go.name = source.name + "_Lower";
        go.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
        Undo.RegisterCreatedObjectUndo(go, "Add Lower Cliff Tier");

        var cliff = go.GetComponent<CliffShape>();
        go.GetComponent<MeshFilter>().sharedMesh = null; // builder makes a new asset instead of sharing the source's
        go.GetComponent<MeshCollider>().sharedMesh = null;
        cliff.height = Mathf.Max(0.5f, source.height - drop);
        cliff.seed = source.seed + 1;

        Spline spline = go.GetComponent<SplineContainer>().Spline;
        if (!spline.Closed) cliff.thickness = source.thickness + spread * 2f;
        else
        {
            int n = spline.Count;
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) p[i] = new Vector2(spline[i].Position.x, spline[i].Position.z);
            float area = 0f;
            for (int i = 0; i < n; i++) area += p[i].x * p[(i + 1) % n].y - p[(i + 1) % n].x * p[i].y;
            float side = area >= 0f ? 1f : -1f; // counter-clockwise → outward is to the right of each edge

            snapping = true;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    Vector2 prev = p[i] - p[(i - 1 + n) % n];
                    Vector2 next = p[(i + 1) % n] - p[i];
                    Vector2 outward = (new Vector2(prev.y, -prev.x).normalized + new Vector2(next.y, -next.x).normalized) * side;
                    if (outward.sqrMagnitude < 1e-6f) continue; // duplicate knot
                    Vector2 q = p[i] + outward.normalized * spread;

                    Vector3 world = go.transform.TransformPoint(new Vector3(q.x, 0f, q.y));
                    if (GroundHeight(world, out float groundY)) world.y = groundY;
                    BezierKnot knot = spline[i];
                    knot.Position = go.transform.InverseTransformPoint(world);
                    spline[i] = knot;
                }
            }
            finally { snapping = false; }
        }

        RebuildNow(cliff);
        Selection.activeGameObject = go;
    }

    static bool GroundHeight(Vector3 world, out float y)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 pos = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            if (world.x < pos.x || world.z < pos.z || world.x > pos.x + size.x || world.z > pos.z + size.z) continue;
            y = terrain.SampleHeight(world) + pos.y;
            return true;
        }
        y = 0f;
        return false;
    }

    static bool RaycastTerrain(Ray ray, out Vector3 point)
    {
        point = default;
        float best = float.MaxValue;
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null && collider.Raycast(ray, out RaycastHit hit, 5000f) && hit.distance < best)
            {
                best = hit.distance;
                point = hit.point;
            }
        }
        return best < float.MaxValue;
    }

    public static void RebuildNow(CliffShape c)
    {
        if (c == null) return;
        DropKnotsToGround(c);
        string error = CliffMeshBuilder.Build(c);
        if (error == null) Errors.Remove(c);
        else Errors[c] = error;
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }

    [MenuItem("Tools/Cute Carnage/Rebuild All Cliffs")]
    static void RebuildAll()
    {
        foreach (CliffShape c in Object.FindObjectsByType<CliffShape>(FindObjectsSortMode.None)) RebuildNow(c);
    }

    [MenuItem("GameObject/Cute Carnage/Cliff Shape", false, 10)]
    static void Create(MenuCommand command)
    {
        var go = new GameObject("Cliff");
        GameObjectUtility.SetParentAndAlign(go, command.context as GameObject);
        if (command.context == null && SceneView.lastActiveSceneView != null)
        {
            Vector3 p = SceneView.lastActiveSceneView.pivot;
            Terrain terrain = Terrain.activeTerrain;
            if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.GetPosition().y;
            go.transform.position = p;
        }
        go.AddComponent<CliffShape>(); // RequireComponent adds the spline container, mesh filter/renderer and collider
        go.GetComponent<MeshRenderer>().sharedMaterials = new[] { GetMaterial("CliffTop"), GetMaterial("CliffWall") };
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
        Undo.RegisterCreatedObjectUndo(go, "Create Cliff");
        Selection.activeGameObject = go;
    }

    /// <summary>Default materials, created once: wall = URP Lit with the road texture, top = grass/gravel blend.</summary>
    static Material GetMaterial(string name)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        System.IO.Directory.CreateDirectory(MaterialFolder);
        if (name == "CliffWall")
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", Layer("TL_Road"));
            mat.SetTextureScale("_BaseMap", new Vector2(0.1f, 0.1f)); // wall UVs are in metres → 10 m per tile
            mat.SetFloat("_Smoothness", 0.1f);
        }
        else
        {
            mat = new Material(Shader.Find("Cute Carnage/Cliff Top"));
            mat.SetTexture("_GrassTex", Layer("TL_Grass"));
            mat.SetTexture("_GravelTex", Layer("TL_Gravel"));
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static Texture2D Layer(string name) =>
        AssetDatabase.LoadAssetAtPath<TerrainLayer>($"Assets/Texture/{name}.terrainlayer")?.diffuseTexture;
}
