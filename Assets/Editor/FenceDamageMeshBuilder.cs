using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Builds the T1 fence's cracked / broken meshes by cutting the original model's own planks and posts, and the
/// T2 fence (T1 plus a middle post, a diagonal plank and two iron straps) with the same three damage looks.
/// Re-run after changing a pose below; meshes are updated in place so prefab references survive.
/// ponytail: poses are hand-set for this one model.</summary>
public static class FenceDamageMeshBuilder
{
    const string PrefabPath = "Assets/Prefabs/Interactables/Defense/Fences/Fence1_Root.prefab";
    const string Folder = "Assets/Art/Base/Fences/Fence1Damage";
    const string FolderT2 = "Assets/Art/Base/Fences/Fence2";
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

    [MenuItem("Tools/Cute Carnage/Build Fence T1 and T2 Meshes")]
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

        foreach (string folder in new[] { Folder, FolderT2 })
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Art/Base/Fences", System.IO.Path.GetFileName(folder));

        Save($"{Folder}/Fence1_Damaged1", Cracked(rails, posts, Nail));
        Save($"{Folder}/Fence1_Damaged2", Broken(rails, posts, Nail));
        Save($"{Folder}/Fence1_Destroyed", Wreck(rails, posts, nails));

        var extra = new Extras(rails, posts);
        Save($"{FolderT2}/Fence2", pieces.Concat(new[] { extra.post, extra.brace, extra.strapL, extra.strapR }).ToList());
        Save($"{FolderT2}/Fence2_Damaged1", Cracked(rails, posts, Nail).Concat(extra.Cracked(posts)).ToList());
        Save($"{FolderT2}/Fence2_Damaged2", Broken(rails, posts, Nail).Concat(extra.Broken(posts)).ToList());
        Save($"{FolderT2}/Fence2_Destroyed", Wreck(rails, posts, nails).Concat(extra.Wreck()).ToList());
    }

    // What T2 adds on top of T1. Each damage look adds its own pose of these to the T1 one.
    class Extras
    {
        static readonly Vector2 Iron = new Vector2(.925f, .792f);
        const float BraceFront = .11f; // the diagonal plank is nailed over the rails

        public readonly Piece post, brace, strapL, strapR;
        readonly Vector3 low, high; // brace ends

        public Extras(Piece[] rails, Piece[] posts)
        {
            post = posts[0].Turn(posts[0].Center, Quaternion.Euler(0f, 180f, 0f));
            post = post.Turn(post.Center, Quaternion.identity, new Vector3(.05f - post.Center.x, 0f, posts[0].Center.z - post.Center.z));

            Vector3 c = rails[0].Center;
            low = new Vector3(-2.15f, .4f, c.z + BraceFront);
            high = new Vector3(2.1f, .98f, c.z + BraceFront);
            float length = Vector3.Distance(low, high) / Width(rails[0]);
            brace = new Piece
            {
                v = rails[0].v.Select(p => (low + high) * .5f + Quaternion.FromToRotation(Vector3.right, high - low)
                    * Vector3.Scale(p - c, new Vector3(length, .72f, .8f))).ToList(),
                uv = rails[0].uv.Select(u => u.y > .9f ? DarkWood : new Vector2(.612f, .833f)).ToList(),
            };
            strapL = Strap(posts[0].Center.x);
            strapR = Strap(posts[1].Center.x);
        }

        static Piece Strap(float x) => Box(new Vector3(x, .66f, .235f), new Vector3(.2f, 1.02f, .03f), Iron);

        // Diagonal plank has lost its upper nail and hangs from the lower one; right strap leans with its post.
        public Piece[] Cracked(Piece[] posts)
        {
            var rng = new System.Random(21);
            return new[]
            {
                post, strapL, strapR.Turn(Base(posts[1]), Quaternion.Euler(4f, 0f, -5f)),
                WithCracks(brace, new[] { .4f }, rng, .3f).Swing(low, high, new Vector3(2.05f, StandingGroundY + .28f, low.z + .55f)),
            };
        }

        // Middle post snapped, diagonal plank in two on the ground, right strap bent away.
        public Piece[] Broken(Piece[] posts)
        {
            var rng = new System.Random(22);
            Vector3 cut = Base(post) + Vector3.up * (StandingGroundY + .42f);
            Snap(post, cut, new Vector3(-.4f, 1f, 0f), Vector3.up, rng, out Piece stump, out Piece top);
            Snap(brace, (low + high) * .5f, new Vector3(1f, .3f, 0f), Vector3.right, rng, out Piece left, out Piece right);
            return new[]
            {
                stump, top.Turn(cut, Quaternion.Euler(-24f, 0f, 14f), new Vector3(0f, -.02f, -.03f)),
                strapL, strapR.Turn(strapR.Center, Quaternion.Euler(-82f, 35f, 0f), new Vector3(-.5f, StandingGroundY + .06f - strapR.Center.y, .95f)),
                Lay(left, -1.25f, .75f, 14f, StandingGroundY), Lay(right, 1.7f, 1.35f, -24f, StandingGroundY),
            };
        }

        public Piece[] Wreck()
        {
            var rng = new System.Random(23);
            Snap(post, Base(post) + Vector3.up * (GroundY + .12f), new Vector3(.3f, 1f, 0f), Vector3.up, rng, out Piece stump, out Piece top);
            Snap(brace, (low + high) * .5f, new Vector3(1f, .3f, 0f), Vector3.right, rng, out Piece left, out Piece right);
            return new[]
            {
                stump, Lay(top, .35f, 1.15f, 64f), Lay(left, -1.9f, 1.3f, 24f), Lay(right, .95f, -.65f, -9f),
                Lay(strapL, -2.45f, .25f, 80f), Lay(strapR, 1.95f, .45f, 28f),
            };
        }
    }

    static Piece Box(Vector3 center, Vector3 size, Vector2 uv)
    {
        var p = new Piece();
        for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 n = Vector3.zero, a = Vector3.zero, b = Vector3.zero;
                n[axis] = sign; a[(axis + 1) % 3] = sign; b[(axis + 2) % 3] = 1f;
                Vector3 Corner(float s, float t) => center + Vector3.Scale(n + a * s + b * t, size * .5f);
                p.Tri(Corner(-1, -1), Corner(1, -1), Corner(1, 1), uv, uv, uv);
                p.Tri(Corner(-1, -1), Corner(1, 1), Corner(-1, 1), uv, uv, uv);
            }
        return p;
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
    static Piece Lay(Piece p, float x, float z, float yaw, float groundY = GroundY)
    {
        Piece flat = p.Turn(p.Center, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-90f, 0f, 0f));
        Vector3 c = flat.Center;
        return flat.Turn(c, Quaternion.identity, new Vector3(x - c.x, groundY - flat.v.Min(a => a.y), z - c.z));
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
    static Piece WithCracks(Piece rail, float[] xs, System.Random rng, float middleZ = .17f)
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
                    if (Vector3.Cross(B - A, C - A).z > 0f != z > middleZ) (A, B) = (B, A);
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

    static void Save(string assetPath, List<Piece> pieces)
    {
        string path = assetPath + ".asset", name = System.IO.Path.GetFileName(assetPath);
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
        AssetDatabase.SaveAssetIfDirty(mesh); // only this mesh, never everything else that happens to be unsaved
        Debug.Log($"[FenceDamageMeshBuilder] {path}: {mesh.vertexCount / 3} tris, bounds {mesh.bounds}");
    }
}
