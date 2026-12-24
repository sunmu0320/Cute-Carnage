using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Builds the T1 fence's cracked / broken meshes by cutting the original model's own planks and posts.
/// Re-run after changing a pose below; meshes are updated in place so prefab references survive.
/// ponytail: poses are hand-set for this one model. T2 is a single fused mesh and needs its own broken models.</summary>
public static class FenceDamageMeshBuilder
{
    const string PrefabPath = "Assets/Prefabs/Interactables/Defense/Fences/Fence1_Root.prefab";
    const string Folder = "Assets/Art/Base/Fences/Fence1Damage";
    const float WidthScale = 2f; // the prefab stretches the model x2 sideways; pose in real metres, then undo

    // Every FenceSlot spawn point sits this far below the terrain, so anything lying on the ground starts here.
    const float GroundY = .36f;

    // The prefab's Visual is raised so the lowest plank clears the terrain; its meshes see the ground this much lower.
    const float VisualRaise = .24f;
    const float StandingGroundY = GroundY - VisualRaise;

    // Palette swatches in rpgpp_lt_tex_a
    static readonly Vector2 FreshWood = new Vector2(.604f, .96f);
    static readonly Vector2 DarkWood = new Vector2(.635f, .646f);

    class Piece
    {
        public List<Vector3> v = new List<Vector3>(); // 3 per triangle
        public List<Vector2> uv = new List<Vector2>();

        public Vector3 Center { get { var b = new Bounds(v[0], Vector3.zero); foreach (Vector3 p in v) b.Encapsulate(p); return b.center; } }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            v.Add(a); v.Add(b); v.Add(c); uv.Add(ua); uv.Add(ub); uv.Add(uc);
        }

        public Piece Turn(Vector3 pivot, Quaternion q, Vector3 move = default)
        {
            return new Piece { v = v.Select(p => pivot + move + q * (p - pivot)).ToList(), uv = new List<Vector2>(uv) };
        }

        /// <summary>Swing around pivot so that the point "from" points toward "to".</summary>
        public Piece Swing(Vector3 pivot, Vector3 from, Vector3 to) =>
            Turn(pivot, Quaternion.FromToRotation(from - pivot, to - pivot));
    }

    [MenuItem("Tools/Cute Carnage/Build Fence T1 Damage Meshes")]
    public static void Build()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Mesh source = prefab.transform.Find("Visual").GetComponentInChildren<MeshFilter>(true).sharedMesh;
        List<Piece> pieces = Split(source);
        if (pieces.Count != 8)
        {
            Debug.LogError($"[FenceDamageMeshBuilder] Expected 8 loose parts (2 rails, 2 posts, 4 nails), found {pieces.Count}.");
            return;
        }

        Piece[] rails = pieces.OrderByDescending(p => Width(p)).Take(2).OrderByDescending(p => p.Center.y).ToArray();
        Piece[] nails = pieces.Where(p => p.Center.z > .25f).ToArray();
        Piece[] posts = pieces.Except(rails).Except(nails).OrderBy(p => p.Center.x).ToArray();
        Piece Nail(bool right, bool top) => nails.Where(n => n.Center.x > 0 == right)
            .OrderBy(n => top ? -n.Center.y : n.Center.y).First();

        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Art/Base/Fences", "Fence1Damage");

        Save("Fence1_Damaged1", Cracked(rails, posts, Nail));
        Save("Fence1_Damaged2", Broken(rails, posts, Nail));
        Save("Fence1_Destroyed", Wreck(rails, posts, nails));
        AssetDatabase.SaveAssets();
    }

    // Top rail snapped in the middle but still hanging on both nails; right post pushed over a little.
    static List<Piece> Cracked(Piece[] rails, Piece[] posts, System.Func<bool, bool, Piece> nail)
    {
        var rng = new System.Random(3);
        Vector3 postBase = Base(posts[1]);
        Quaternion lean = Quaternion.Euler(4f, 0f, -5f);
        Piece nailRT = nail(true, true).Turn(postBase, lean), nailRB = nail(true, false).Turn(postBase, lean);

        Vector3 snap = new Vector3(.6f, rails[0].Center.y, rails[0].Center.z);
        Vector3 sagged = snap + new Vector3(0f, -.24f, .2f);
        Snap(rails[0], snap, new Vector3(1f, .35f, 0f), Vector3.right, rng, out Piece left, out Piece right);
        Piece rightRail = right.Turn(postBase, lean);
        Vector3 rightSnap = postBase + lean * (snap - postBase);

        Vector3 bottomLeft = nail(false, false).Center;
        return new List<Piece>
        {
            posts[0], posts[1].Turn(postBase, lean), nail(false, true), nail(false, false), nailRT, nailRB,
            left.Swing(nail(false, true).Center, snap, sagged),
            rightRail.Swing(nailRT.Center, rightSnap, sagged),
            WithCracks(rails[1], new[] { -.9f, 1.3f }, rng).Swing(bottomLeft, nail(true, false).Center, nailRB.Center),
        };
    }

    // Right post snapped at knee height and fallen inward, top rail in two halves on the ground, bottom rail hanging on.
    static List<Piece> Broken(Piece[] rails, Piece[] posts, System.Func<bool, bool, Piece> nail)
    {
        var rng = new System.Random(8);
        Vector3 postCut = Base(posts[1]) + Vector3.up * (StandingGroundY + .3f);
        Snap(posts[1], postCut, new Vector3(.45f, 1f, 0f), Vector3.up, rng, out Piece stump, out Piece postTop);
        Quaternion fall = Quaternion.Euler(28f, 0f, 62f);
        Vector3 fallMove = new Vector3(-.12f, -.02f, .06f);

        Vector3 snap = new Vector3(.45f, rails[0].Center.y, rails[0].Center.z);
        Snap(rails[0], snap, new Vector3(1f, .35f, 0f), Vector3.right, rng, out Piece left, out Piece right);
        Vector3 hinge = nail(false, true).Center;

        Vector3 rightEnd = new Vector3(2.9f, rails[0].Center.y, rails[0].Center.z);
        Vector3 restOnStump = new Vector3(0f, -.15f, .1f);

        Vector3 bottomLeft = nail(false, false).Center, bottomRight = nail(true, false).Center;
        var pieces = new List<Piece>
        {
            posts[0].Turn(Base(posts[0]), Quaternion.Euler(3f, 0f, 4f)),
            nail(false, true), nail(false, false), nail(true, false), stump,
            postTop.Turn(postCut, fall, fallMove),
            left.Swing(hinge, snap, new Vector3(.45f, StandingGroundY + .17f, .75f)),
            right.Turn(rightEnd, Quaternion.FromToRotation(snap - rightEnd, new Vector3(.75f, StandingGroundY + .32f, 1.15f) - rightEnd), restOnStump),
            WithCracks(rails[1], new[] { -1.2f, .2f, 1.5f }, rng)
                .Swing(bottomLeft, bottomRight, bottomRight + new Vector3(0f, -.08f, .12f)),
        };

        // Loose splinters lying around the break.
        for (int i = 0; i < 5; i++)
        {
            Vector3 at = new Vector3(Range(rng, .1f, 2.1f), StandingGroundY + .03f, Range(rng, .35f, 1.2f));
            Vector3 dir = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f) * Vector3.right;
            pieces.Add(Spike(at, dir * Range(rng, .22f, .42f), .05f, FreshWood));
        }
        return pieces;
    }

    // HP 0, way open: every plank flat on the ground, only two ankle-high stumps left standing.
    static List<Piece> Wreck(Piece[] rails, Piece[] posts, Piece[] nails)
    {
        var rng = new System.Random(5);
        var slant = new Vector3(1f, .35f, 0f);
        Snap(rails[0], new Vector3(.45f, rails[0].Center.y, 0f), slant, Vector3.right, rng, out Piece topL, out Piece topR);
        Snap(rails[1], new Vector3(-.5f, rails[1].Center.y, 0f), slant, Vector3.right, rng, out Piece lowL, out Piece lowR);
        Snap(posts[0], Base(posts[0]) + Vector3.up * (GroundY + .16f), new Vector3(-.3f, 1f, 0f), Vector3.up, rng, out Piece stumpL, out Piece postL);
        Snap(posts[1], Base(posts[1]) + Vector3.up * (GroundY + .2f), new Vector3(.35f, 1f, 0f), Vector3.up, rng, out Piece stumpR, out Piece postR);

        var pieces = new List<Piece>
        {
            stumpL, stumpR,
            Lay(topL, -1.15f, .85f, 7f), Lay(topR, 1.75f, 1f, -21f),
            Lay(lowL, -1.35f, -.45f, -16f), Lay(lowR, 1.0f, .1f, 11f),
            Lay(postL, -1.45f, .22f, 38f), Lay(postR, 2.3f, -.65f, -50f),
        };
        for (int i = 0; i < nails.Length; i++)
            pieces.Add(Lay(nails[i], Range(rng, -2.2f, 2.2f), Range(rng, -.9f, 1.4f), 0f));
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f) * Vector3.right;
            pieces.Add(Spike(new Vector3(Range(rng, -2.5f, 2.5f), GroundY + .03f, Range(rng, -.9f, 1.5f)), dir * Range(rng, .2f, .45f), .05f, FreshWood));
        }
        return pieces;
    }

    /// <summary>Drops a piece flat on its back at (x, z), turned by yaw, resting on the terrain.</summary>
    static Piece Lay(Piece p, float x, float z, float yaw)
    {
        Piece flat = p.Turn(p.Center, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f));
        Vector3 c = flat.Center;
        return flat.Turn(c, Quaternion.identity, new Vector3(x - c.x, GroundY - flat.v.Min(a => a.y), z - c.z));
    }

    static float Width(Piece p) => p.v.Max(a => a.x) - p.v.Min(a => a.x);
    static Vector3 Base(Piece p) { Vector3 c = p.Center; c.y = 0f; return c; }
    static float Range(System.Random r, float a, float b) => Mathf.Lerp(a, b, (float)r.NextDouble());

    /// <summary>Cuts a plank in two at a slanted plane, caps both ends in fresh wood and adds splinters along the grain.</summary>
    static void Snap(Piece p, Vector3 at, Vector3 normal, Vector3 grain, System.Random rng, out Piece low, out Piece high)
    {
        low = Half(p, at, -normal.normalized, grain * 1f, rng);
        high = Half(p, at, normal.normalized, -grain, rng);
    }

    static Piece Half(Piece p, Vector3 at, Vector3 keep, Vector3 spikeDir, System.Random rng)
    {
        var result = new Piece();
        var rim = new List<Vector3>();
        for (int t = 0; t < p.v.Count; t += 3)
        {
            var poly = new List<(Vector3 v, Vector2 uv)>();
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = p.v[t + i], b = p.v[t + (i + 1) % 3];
                Vector2 ua = p.uv[t + i], ub = p.uv[t + (i + 1) % 3];
                float da = Vector3.Dot(a - at, keep), db = Vector3.Dot(b - at, keep);
                if (da >= 0f) poly.Add((a, ua));
                if (da >= 0f != db >= 0f)
                {
                    float k = da / (da - db);
                    Vector3 cut = Vector3.Lerp(a, b, k);
                    poly.Add((cut, Vector2.Lerp(ua, ub, k)));
                    rim.Add(cut);
                }
            }
            for (int i = 2; i < poly.Count; i++)
                result.Tri(poly[0].v, poly[i - 1].v, poly[i].v, poly[0].uv, poly[i - 1].uv, poly[i].uv);
        }

        Vector3 mid = rim.Aggregate(Vector3.zero, (s, x) => s + x) / rim.Count;
        for (int i = 0; i + 1 < rim.Count; i += 2)
        {
            Vector3 a = rim[i], b = rim[i + 1];
            if (Vector3.Dot(Vector3.Cross(a - mid, b - mid), keep) > 0f) (a, b) = (b, a); // face away from the kept side
            result.Tri(mid, a, b, FreshWood, FreshWood, FreshWood);
        }

        for (int i = 0; i < 6; i++)
        {
            Vector3 root = Vector3.Lerp(mid, rim[rng.Next(rim.Count)], Range(rng, .25f, .8f));
            Piece spike = Spike(root - spikeDir * .04f, spikeDir * Range(rng, .14f, .36f), .055f, FreshWood);
            result.v.AddRange(spike.v);
            result.uv.AddRange(spike.uv);
        }
        return result;
    }

    /// <summary>Thin four-sided splinter.</summary>
    static Piece Spike(Vector3 root, Vector3 along, float radius, Vector2 uv)
    {
        Vector3 side = Vector3.Cross(along, Mathf.Abs(along.normalized.y) > .9f ? Vector3.forward : Vector3.up).normalized * radius;
        Vector3 up = Vector3.Cross(side, along).normalized * radius * .6f;
        Vector3[] ring = { root + side, root + up, root - side, root - up };
        var p = new Piece();
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % 4], tip = root + along;
            if (Vector3.Dot(Vector3.Cross(b - a, tip - a), (a + b) * .5f - root) < 0f) (a, b) = (b, a);
            p.Tri(a, b, tip, uv, uv, uv);
        }
        return p;
    }

    /// <summary>Dark zigzag cracks over the front and back faces plus a raised light splinter on top at each x.</summary>
    static Piece WithCracks(Piece rail, float[] xs, System.Random rng)
    {
        var p = new Piece { v = new List<Vector3>(rail.v), uv = new List<Vector2>(rail.uv) };
        float front = rail.v.Max(a => a.z) + .004f, back = rail.v.Min(a => a.z) - .004f;
        foreach (float x in xs)
        {
            var near = rail.v.Where(a => Mathf.Abs(a.x - x) < 1.6f).ToList();
            float mid = near.Average(a => a.y);
            Vector2 a0 = new Vector2(x - .28f, mid + .1f), a1 = new Vector2(x, mid - .02f), a2 = new Vector2(x + .34f, mid - .09f);
            foreach (float z in new[] { front, back })
            {
                foreach ((Vector2 s, Vector2 e) in new[] { (a1, a0), (a1, a2) })
                {
                    Vector2 n = Vector2.Perpendicular(e - s).normalized * .035f;
                    Vector3 A = new Vector3(s.x + n.x, s.y + n.y, z), B = new Vector3(s.x - n.x, s.y - n.y, z), C = new Vector3(e.x, e.y, z);
                    if (Vector3.Cross(B - A, C - A).z > 0f != z > .17f) (A, B) = (B, A);
                    p.Tri(A, B, C, DarkWood, DarkWood, DarkWood);
                }
            }
        }
        return p;
    }

    static List<Piece> Split(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;
        Vector2[] uv = mesh.uv;
        int[] tris = mesh.triangles;
        int[] parent = Enumerable.Range(0, v.Length).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }

        var byPosition = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(v[i] * 5000f);
            if (byPosition.TryGetValue(key, out int same)) parent[i] = same;
            else byPosition[key] = i;
        }
        for (int i = 0; i < tris.Length; i += 3)
        {
            parent[Find(tris[i + 1])] = Find(tris[i]);
            parent[Find(tris[i + 2])] = Find(tris[i]);
        }

        var pieces = new Dictionary<int, Piece>();
        for (int i = 0; i < tris.Length; i++)
        {
            int root = Find(tris[i]);
            if (!pieces.TryGetValue(root, out Piece p)) pieces[root] = p = new Piece();
            p.v.Add(Vector3.Scale(v[tris[i]], new Vector3(WidthScale, 1f, 1f)));
            p.uv.Add(uv[tris[i]]);
        }
        return pieces.Values.ToList();
    }

    static void Save(string name, List<Piece> pieces)
    {
        string path = $"{Folder}/{name}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh { name = name };
        mesh.Clear();
        mesh.SetVertices(pieces.SelectMany(p => p.v)
            .Select(p => new Vector3(p.x / WidthScale, Mathf.Max(p.y, 0f), p.z)).ToList());
        mesh.SetUVs(0, pieces.SelectMany(p => p.uv).ToList());
        mesh.SetTriangles(Enumerable.Range(0, mesh.vertexCount).ToArray(), 0);
        mesh.RecalculateNormals(); // no shared vertices, so this is flat shading like the original
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        EditorUtility.SetDirty(mesh);
        Debug.Log($"[FenceDamageMeshBuilder] {path}: {mesh.vertexCount / 3} tris, bounds {mesh.bounds}");
    }
}
