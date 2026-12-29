using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the village weeds once from a small placement file, because the combined meshes would be 100 MB on disk.
/// The generated children are never saved. Placement record: x, z, width, height, yaw (degrees), dry (0/1) as floats.
/// </summary>
[ExecuteAlways]
public class WeedField : MonoBehaviour
{
    const float CellSize = 24f; // one renderer per cell, so off-screen weeds are culled
    const int FloatsPerWeed = 6;

    [SerializeField] TextAsset placements;
    [SerializeField] Mesh tuft; // must be Read/Write enabled, or nothing is built in Play Mode
    [SerializeField] Material green;
    [SerializeField] Material dry;

    [NonSerialized] bool built;

    void OnEnable()
    {
        if (built || !placements || !tuft) return;
        Clear(); // left over from before a script reload in the editor
        Build();
        built = true;
    }

    void OnDestroy() => Clear();

    void Build()
    {
        byte[] bytes = placements.bytes;
        var data = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, data, 0, data.Length * sizeof(float));

        var cells = new Dictionary<(int, int, bool), List<CombineInstance>>();
        for (int i = 0; i + FloatsPerWeed <= data.Length; i += FloatsPerWeed)
        {
            float x = data[i], z = data[i + 1], width = data[i + 2];
            var key = (Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize), data[i + 5] > 0.5f);
            if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<CombineInstance>();
            list.Add(new CombineInstance
            {
                mesh = tuft,
                transform = Matrix4x4.TRS(new Vector3(x, 0f, z), Quaternion.Euler(0f, data[i + 4], 0f), new Vector3(width, data[i + 3], width))
            });
        }

        foreach (var cell in cells)
        {
            var mesh = new Mesh { name = "Weeds", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
            mesh.CombineMeshes(cell.Value.ToArray(), true, true);
            mesh.UploadMeshData(true);

            var go = new GameObject($"Weeds {cell.Key.Item1},{cell.Key.Item2}") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = cell.Key.Item3 ? dry : green;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if ((child.hideFlags & HideFlags.DontSave) != HideFlags.DontSave) continue;
            if (child.TryGetComponent(out MeshFilter filter)) Remove(filter.sharedMesh);
            Remove(child);
        }
    }

    static void Remove(UnityEngine.Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
