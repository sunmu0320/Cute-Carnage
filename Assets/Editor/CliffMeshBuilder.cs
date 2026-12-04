using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;

/// <summary>Builds a CliffShape's visual mesh (submesh 0 = grass top + lip, 1 = rock wall) and a plain prism
/// collider mesh, and saves both into one asset under Assets/Generated/Cliffs. Works in the cliff's local space.</summary>
public static class CliffMeshBuilder
{
    public const string MeshFolder = "Assets/Generated/Cliffs";
    const float CapSegments = 6;

    /// <summary>Returns null on success, otherwise a message for the inspector.</summary>
    public static string Build(CliffShape c)
    {
        var container = c.GetComponent<SplineContainer>();
        Spline spline = container != null ? container.Spline : null;
        if (spline == null || spline.Count < 2) return "Press Draw Points and click at least 2 points on the ground.";
        bool closed = spline.Closed;
        if (closed && spline.Count < 3) return "A closed plateau needs at least 3 knots.";

        List<Vector2> outline = Outline(spline, closed, c);
        if (outline.Count < 3) return "Shape is too small.";
        if (SignedArea(outline) < 0f) outline.Reverse();

        int n = outline.Count;
        var normals = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = outline[i] - outline[(i - 1 + n) % n];
            Vector2 next = outline[(i + 1) % n] - outline[i];
            Vector2 sum = new Vector2(prev.y, -prev.x).normalized + new Vector2(next.y, -next.x).normalized;
            normals[i] = sum.sqrMagnitude > 1e-6f ? sum.normalized : new Vector2(next.y, -next.x).normalized;
        }

        float lean = Mathf.Tan(c.wallLean * Mathf.Deg2Rad);
        float wallTop = c.height - Mathf.Min(c.rimDrop, c.height * 0.5f);
        var bottom = new float[n];
        float avgSpan = 0f;
        for (int i = 0; i < n; i++)
        {
            bottom[i] = Mathf.Min(GroundY(c.transform, outline[i]) - c.sinkDepth, wallTop - 0.5f);
            avgSpan += wallTop - bottom[i];
        }
        int rows = Mathf.Max(1, Mathf.CeilToInt(avgSpan / n / c.rowHeight));

        // Wall grid: n+1 columns (last repeats the first so the texture u wraps without a jump).
        var grid = new Vector3[(n + 1) * (rows + 1)];
        var gridUv = new Vector2[grid.Length];
        float u = 0f;
        for (int col = 0; col <= n; col++)
        {
            int i = col % n;
            if (col > 0) u += Vector2.Distance(outline[col - 1], outline[i]);
            for (int r = 0; r <= rows; r++)
            {
                float y = Mathf.Lerp(bottom[i], wallTop, (float)r / rows);
                Vector2 xz = outline[i] + normals[i] * (lean * (wallTop - y));
                xz += normals[i] * (Noise(xz.x, y, xz.y, c) * c.noiseStrength);
                grid[col * (rows + 1) + r] = new Vector3(xz.x, y, xz.y);
                gridUv[col * (rows + 1) + r] = new Vector2(u, y);
            }
        }

        var topRing = new List<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = grid[i * (rows + 1) + rows];
            topRing.Add(new Vector2(p.x, p.z));
        }
        if (SelfIntersects(topRing))
            return closed ? "Outline crosses itself — move knots apart or lower Noise Strength."
                          : "Ridge folds over itself — widen the bends, lower Thickness or Noise Strength.";
        // Grass starts rimWidth (×0.5–1.5 by noise) inside the wall top; the band between is rock.
        // Small shapes or sharp kinks make the inset cross itself — then narrow the band until it fits.
        var grassRing = new List<Vector2>(n);
        foreach (float scale in new[] { 1f, 0.6f, 0.3f, 0f })
        {
            grassRing.Clear();
            for (int i = 0; i < n; i++)
            {
                float w = scale * c.rimWidth * (1f + 0.5f * Noise(topRing[i].x, 50f, topRing[i].y, c));
                grassRing.Add(topRing[i] - normals[i] * w);
            }
            if (!SelfIntersects(grassRing)) break;
        }
        List<int> capTris = Triangulate(grassRing);
        List<int> colCapTris = Triangulate(outline);
        if (capTris == null || colCapTris == null) return "Could not fill the top — simplify the outline.";

        Mesh wall = BuildWall(grid, gridUv, n, rows, grassRing, c.height, c.faceted);
        Mesh top = BuildTop(grassRing, capTris, c.height);
        var visual = new Mesh { indexFormat = IndexFormat.UInt32 };
        visual.CombineMeshes(new[]
        {
            new CombineInstance { mesh = top, transform = Matrix4x4.identity },
            new CombineInstance { mesh = wall, transform = Matrix4x4.identity },
        }, false, true);
        Object.DestroyImmediate(top);
        Object.DestroyImmediate(wall);

        Mesh collider = BuildCollider(outline, normals, bottom, colCapTris, c.height, lean);
        Store(c, visual, collider);
        return null;
    }

    // ---------- outline ----------

    static List<Vector2> Outline(Spline spline, bool closed, CliffShape c)
    {
        float length = spline.GetLength();
        int segments = Mathf.Max(closed ? 3 : 1, Mathf.CeilToInt(length / c.sampleSpacing));
        var pts = new List<Vector2>();
        int count = closed ? segments : segments + 1;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = spline.EvaluatePosition((float)i / segments);
            AddIfApart(pts, new Vector2(p.x, p.z));
        }
        if (closed)
        {
            if (pts.Count > 1 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 0.0025f) pts.RemoveAt(pts.Count - 1);
            return pts;
        }
        return Ridge(pts, c.thickness * 0.5f);
    }

    /// <summary>Turns an open polyline into a closed outline `half` wide on each side, with round end caps.</summary>
    static List<Vector2> Ridge(List<Vector2> line, float half)
    {
        int m = line.Count;
        var result = new List<Vector2>();
        if (m < 2) return result;
        var side = new Vector2[m];
        for (int i = 0; i < m; i++)
        {
            Vector2 t = (line[Mathf.Min(i + 1, m - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
            side[i] = new Vector2(-t.y, t.x); // left
        }
        Vector2 endDir = (line[m - 1] - line[m - 2]).normalized;
        Vector2 startDir = (line[1] - line[0]).normalized;

        for (int i = 0; i < m; i++) AddIfApart(result, line[i] + side[i] * half);
        Cap(result, line[m - 1], side[m - 1], endDir, half);
        for (int i = m - 1; i >= 0; i--) AddIfApart(result, line[i] - side[i] * half);
        Cap(result, line[0], -side[0], -startDir, half);
        if ((result[0] - result[result.Count - 1]).sqrMagnitude < 0.0025f) result.RemoveAt(result.Count - 1);
        return result;
    }

    /// <summary>Half circle from +from through +forward to -from.</summary>
    static void Cap(List<Vector2> pts, Vector2 center, Vector2 from, Vector2 forward, float radius)
    {
        for (int k = 1; k < CapSegments; k++)
        {
            float a = Mathf.PI * k / CapSegments;
            AddIfApart(pts, center + radius * (Mathf.Cos(a) * from + Mathf.Sin(a) * forward));
        }
    }

    static void AddIfApart(List<Vector2> pts, Vector2 p)
    {
        if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 0.0025f) pts.Add(p);
    }

    static float GroundY(Transform t, Vector2 localXZ)
    {
        Vector3 world = t.TransformPoint(new Vector3(localXZ.x, 0f, localXZ.y));
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 pos = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            if (world.x < pos.x || world.z < pos.z || world.x > pos.x + size.x || world.z > pos.z + size.z) continue;
            world.y = terrain.SampleHeight(world) + pos.y;
            return t.InverseTransformPoint(world).y;
        }
        return 0f;
    }

    static float Noise(float x, float y, float z, CliffShape c)
    {
        // Low vertical frequency stretches bumps into column-like ribs.
        float s = c.noiseScale;
        float o = (c.seed * 17.13f) % 1000f;
        float a = Mathf.PerlinNoise(x * s + o, z * s + y * s * 0.35f);
        float b = Mathf.PerlinNoise(x * s * 2.3f + 31.7f + o, z * s * 2.3f - y * s * 0.8f);
        return (a * 0.7f + b * 0.3f) * 2f - 1f;
    }

    // ---------- meshes ----------

    /// <summary>Rock wall plus the rock band on top, from the wall's top edge in to the grass ring.</summary>
    static Mesh BuildWall(Vector3[] grid, Vector2[] uv, int n, int rows, List<Vector2> grassRing, float height, bool faceted)
    {
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        var pos = new List<Vector3>(grid);
        var tex = new List<Vector2>(uv);
        var tris = new List<int>(n * (rows + 1) * 6);
        int stride = rows + 1;
        for (int col = 0; col < n; col++)
        for (int r = 0; r < rows; r++)
        {
            int a = col * stride + r, b = (col + 1) * stride + r;
            // Seen from outside, col+1 is to the right; clockwise = front face in Unity.
            tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
            tris.Add(a); tris.Add(b + 1); tris.Add(b);
        }

        // Rock band: n+1 inner points (last repeats the first, like the wall columns), texture continues up from the wall.
        int rim = pos.Count;
        for (int col = 0; col <= n; col++)
        {
            int top = col * stride + rows;
            Vector2 g = grassRing[col % n];
            var p = new Vector3(g.x, height, g.y);
            pos.Add(p);
            tex.Add(uv[top] + new Vector2(0f, Vector3.Distance(grid[top], p)));
        }
        for (int col = 0; col < n; col++)
        {
            int outA = col * stride + rows, outB = (col + 1) * stride + rows;
            int inA = rim + col, inB = rim + col + 1;
            tris.Add(inA); tris.Add(inB); tris.Add(outB); // clockwise seen from above
            tris.Add(inA); tris.Add(outB); tris.Add(outA);
        }

        if (faceted)
        {
            var v = new Vector3[tris.Count];
            var t = new Vector2[tris.Count];
            for (int i = 0; i < tris.Count; i++) { v[i] = pos[tris[i]]; t[i] = tex[tris[i]]; tris[i] = i; }
            mesh.vertices = v;
            mesh.uv = t;
        }
        else
        {
            mesh.SetVertices(pos);
            mesh.SetUVs(0, tex);
        }
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    /// <summary>Flat grass cap; normals straight up so big triangles shade evenly.</summary>
    static Mesh BuildTop(List<Vector2> ring, List<int> capTris, float height)
    {
        int n = ring.Count;
        var v = new List<Vector3>();
        var nrm = new List<Vector3>();
        var tris = new List<int>();

        for (int i = 0; i < n; i++) { v.Add(new Vector3(ring[i].x, height, ring[i].y)); nrm.Add(Vector3.up); }
        for (int i = 0; i < capTris.Count; i += 3)
        {
            // Ear clipping gives counter-clockwise (from above); Unity front faces are clockwise.
            tris.Add(capTris[i]); tris.Add(capTris[i + 2]); tris.Add(capTris[i + 1]);
        }

        var uv = new List<Vector2>(v.Count);
        foreach (Vector3 p in v) uv.Add(new Vector2(p.x, p.z));
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(v);
        mesh.SetNormals(nrm);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        return mesh;
    }

    static Mesh BuildCollider(List<Vector2> outline, Vector2[] outward, float[] bottom, List<int> capTris, float height, float lean)
    {
        int n = outline.Count;
        var v = new List<Vector3>(n * 2);
        for (int i = 0; i < n; i++) v.Add(new Vector3(outline[i].x, height, outline[i].y));
        for (int i = 0; i < n; i++)
        {
            Vector2 b = outline[i] + outward[i] * (lean * (height - bottom[i]));
            v.Add(new Vector3(b.x, bottom[i], b.y));
        }
        var tris = new List<int>();
        for (int i = 0; i < capTris.Count; i += 3) { tris.Add(capTris[i]); tris.Add(capTris[i + 2]); tris.Add(capTris[i + 1]); }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            int a = n + i, b = n + j; // bottom
            tris.Add(a); tris.Add(i); tris.Add(j);
            tris.Add(a); tris.Add(j); tris.Add(b);
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "CliffCollider" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    // ---------- asset storage ----------

    static void Store(CliffShape c, Mesh visual, Mesh collider)
    {
        var filter = c.GetComponent<MeshFilter>();
        var meshCollider = c.GetComponent<MeshCollider>();
        Mesh existing = filter.sharedMesh;
        string path = existing != null ? AssetDatabase.GetAssetPath(existing) : null;
        bool reuse = !string.IsNullOrEmpty(path) && path.StartsWith(MeshFolder) && !UsedByAnotherCliff(c, existing);

        visual.name = c.name;
        if (reuse)
        {
            CopyMesh(visual, existing);
            existing.name = c.name;
            Object.DestroyImmediate(visual);
            Mesh oldCollider = null;
            foreach (Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
                if (o is Mesh m) { oldCollider = m; break; }
            if (oldCollider != null)
            {
                CopyMesh(collider, oldCollider);
                oldCollider.name = "CliffCollider";
                Object.DestroyImmediate(collider);
                collider = oldCollider;
            }
            else AssetDatabase.AddObjectToAsset(collider, existing);
            EditorUtility.SetDirty(existing);
            visual = existing;
        }
        else
        {
            Directory.CreateDirectory(MeshFolder);
            path = $"{MeshFolder}/Cliff_{GUID.Generate()}.asset";
            AssetDatabase.CreateAsset(visual, path);
            AssetDatabase.AddObjectToAsset(collider, visual);
        }
        AssetDatabase.SaveAssetIfDirty(visual);

        if (!reuse) Undo.RecordObjects(new Object[] { filter, meshCollider }, "Rebuild Cliff"); // new asset → scene must save it
        filter.sharedMesh = visual;
        meshCollider.sharedMesh = null; // force the physics mesh to re-cook
        meshCollider.sharedMesh = collider;
    }

    /// <summary>Copies through the Mesh API so the GPU copy is re-uploaded
    /// (EditorUtility.CopySerialized updates the data but the Scene view keeps drawing the old mesh).</summary>
    static void CopyMesh(Mesh src, Mesh dst)
    {
        dst.Clear();
        dst.indexFormat = src.indexFormat;
        dst.vertices = src.vertices;
        dst.normals = src.normals;
        dst.tangents = src.tangents;
        dst.uv = src.uv;
        dst.subMeshCount = src.subMeshCount;
        for (int i = 0; i < src.subMeshCount; i++) dst.SetTriangles(src.GetTriangles(i), i);
        dst.RecalculateBounds();
    }

    static bool UsedByAnotherCliff(CliffShape self, Mesh mesh)
    {
        foreach (CliffShape other in Object.FindObjectsByType<CliffShape>(FindObjectsSortMode.None))
            if (other != self && other.GetComponent<MeshFilter>().sharedMesh == mesh) return true;
        return false;
    }

    // ---------- 2D geometry ----------

    static float SignedArea(List<Vector2> p)
    {
        float a = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            Vector2 q = p[i], r = p[(i + 1) % p.Count];
            a += q.x * r.y - r.x * q.y;
        }
        return a * 0.5f;
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    // ponytail: O(n²) edge test; fine for a few hundred outline points per cliff.
    static bool SelfIntersects(List<Vector2> p)
    {
        int n = p.Count;
        for (int i = 0; i < n; i++)
        for (int j = i + 2; j < n; j++)
        {
            if (i == 0 && j == n - 1) continue; // neighbours through the wrap
            if (SegmentsCross(p[i], p[(i + 1) % n], p[j], p[(j + 1) % n])) return true;
        }
        return false;
    }

    static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a);
        float d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
        return d1 * d2 < 0f && d3 * d4 < 0f;
    }

    // ponytail: ear clipping O(n³) worst case; a 300m plateau (~200 points) still builds in well under a second.
    /// <summary>Counter-clockwise polygon → triangle indices (counter-clockwise), or null if it fails.</summary>
    public static List<int> Triangulate(List<Vector2> p)
    {
        var idx = new List<int>(p.Count);
        for (int i = 0; i < p.Count; i++) idx.Add(i);
        var tris = new List<int>((p.Count - 2) * 3);
        while (idx.Count > 3)
        {
            int n = idx.Count;
            bool clipped = false;
            for (int k = 0; k < n; k++)
            {
                int ia = idx[(k - 1 + n) % n], ib = idx[k], ic = idx[(k + 1) % n];
                Vector2 a = p[ia], b = p[ib], c = p[ic];
                if (Cross(b - a, c - b) < 0f) continue; // reflex corner
                bool blocked = false;
                foreach (int j in idx)
                {
                    if (j == ia || j == ib || j == ic) continue;
                    if (StrictlyInside(p[j], a, b, c)) { blocked = true; break; }
                }
                if (blocked) continue;
                tris.Add(ia); tris.Add(ib); tris.Add(ic);
                idx.RemoveAt(k);
                clipped = true;
                break;
            }
            if (!clipped) return null;
        }
        tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]);
        return tris;
    }

    static bool StrictlyInside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        const float e = 1e-5f;
        return Cross(b - a, p - a) > e && Cross(c - b, p - b) > e && Cross(a - c, p - c) > e;
    }
}
