using UnityEngine;
using UnityEngine.Splines;

/// <summary>Editor-built cliff. Closed spline = plateau over the enclosed area; open spline = ridge of `thickness`.
/// CliffMeshBuilder (Editor) generates the meshes and saves them as assets — nothing here runs in the game.
/// The MeshCollider uses a plain prism without wall noise.</summary>
[RequireComponent(typeof(SplineContainer), typeof(MeshFilter), typeof(MeshRenderer))]
[RequireComponent(typeof(MeshCollider))]
public class CliffShape : MonoBehaviour
{
    [Header("Shape")]
    [Tooltip("Top height above this object's position (m).")]
    [Min(0.5f)] public float height = 6f;
    [Tooltip("Open spline only: ridge width (m).")]
    [Min(1f)] public float thickness = 6f;
    [Tooltip("Wall leans inward toward the top (degrees). 0 = vertical.")]
    [Range(0f, 30f)] public float wallLean = 8f;
    [Tooltip("Wall bottom goes this far below the ground so slopes never show a gap (m).")]
    [Min(0f)] public float sinkDepth = 1.5f;
    [Tooltip("Width of the bare rock band around the top edge; grass starts inside it (m). Varies ±50% along the edge.")]
    [Min(0f)] public float rimWidth = 1.2f;
    [Tooltip("How much lower the outer edge of the rock band sits than the grass (m) — a rounded-off top edge.")]
    [Min(0f)] public float rimDrop = 0.3f;

    [Header("Detail")]
    [Tooltip("Distance between wall columns along the outline (m). Smaller = more detail, more vertices.")]
    [Min(0.3f)] public float sampleSpacing = 1.5f;
    [Tooltip("Height of one wall row (m).")]
    [Min(0.3f)] public float rowHeight = 1.5f;
    [Tooltip("How far wall bumps push in/out (m).")]
    [Min(0f)] public float noiseStrength = 0.6f;
    [Tooltip("Bump frequency. Bigger = smaller, busier bumps.")]
    [Min(0.01f)] public float noiseScale = 0.25f;
    [Tooltip("Flat-shaded faces for a chiselled rock look.")]
    public bool faceted = true;
    public int seed;
}
