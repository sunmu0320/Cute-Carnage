using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Snaps selected objects onto the terrain/cliff below them (Ctrl+Shift+G, Tools/Cute Carnage/Snap Selected To Ground).
/// Also runs automatically after a prefab from Assets/Art/AIPipeline/Prefabs is dropped into the Scene view.
/// </summary>
[InitializeOnLoad]
public static class SnapToGround
{
    const string AutoFolder = "Assets/Art/AIPipeline/Prefabs";
    const float Sink = 0.02f; // wheels/legs sit a hair into the ground so nothing hovers
    static bool dragHasAutoPrefab;

    static SnapToGround() => SceneView.duringSceneGui += OnSceneGui;

    static void OnSceneGui(SceneView view)
    {
        var e = Event.current;
        if (e.type == EventType.DragUpdated)
            dragHasAutoPrefab = DragAndDrop.objectReferences.Any(o => o is GameObject &&
                AssetDatabase.GetAssetPath(o).StartsWith(AutoFolder));
        else if (e.type == EventType.DragPerform && dragHasAutoPrefab)
        {
            dragHasAutoPrefab = false;
            EditorApplication.delayCall += () => EditorApplication.delayCall += Snap; // after Unity places + selects it
        }
        else if (e.type == EventType.DragExited) dragHasAutoPrefab = false;
    }

    [MenuItem("Tools/Cute Carnage/Snap Selected To Ground %#g")]
    static void Snap()
    {
        Undo.IncrementCurrentGroup();
        int n = 0;
        foreach (var go in Selection.transforms.Select(t => t.gameObject))
            if (SnapOne(go)) n++;
        Undo.SetCurrentGroupName("Snap to ground");
        Debug.Log($"Snap To Ground: {n}/{Selection.transforms.Length} placed.");
    }

    static bool SnapOne(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return false;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);

        // 5 points under the footprint (corners + center); average the ground height.
        float sum = 0; int hits = 0;
        foreach (var o in new[] { Vector2.zero, new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
        {
            var from = new Vector3(b.center.x + o.x * b.extents.x * 0.8f, b.max.y + 200f, b.center.z + o.y * b.extents.z * 0.8f);
            var best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 1000f, ~0, QueryTriggerInteraction.Ignore))
                if ((h.collider is TerrainCollider || h.collider.GetComponentInParent<CliffShape>() != null) && h.point.y > best) best = h.point.y;
            if (best > float.NegativeInfinity) { sum += best; hits++; }
        }
        if (hits == 0) return false;

        Undo.RecordObject(go.transform, "Snap to ground");
        go.transform.position += Vector3.up * (sum / hits - Sink - b.min.y);
        return true;
    }
}
