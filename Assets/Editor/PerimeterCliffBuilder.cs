using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>One-off map tool: turns the band outside the playable area into natural terraced hills.
/// Outline = rim edge of MapTerrainMask.png (polar rays from the map centre) + octave Perlin in/out + a west bulge,
/// never pulled inside protected objects (south village, roads, HomeBase); gaps left where water meets the rim.
/// Outside the outline the heightmap becomes falloff ramp × 2D octave-noise hills × a terrace (stair) height curve,
/// with a noise-wobbled foot line. Paint by slope (rock / gravel / grass), rock prefabs on steep ground and at the foot,
/// decorative trees on flat terraces, and one invisible wall collider as the hard boundary.
/// Interior ground is untouched except old rim ground the outline opened up. Undo with Remove Perimeter Cliffs
/// (restores the terrain from EditorBackups/). Rerunning always starts from the original terrain.</summary>
public static class PerimeterCliffBuilder
{
    const string MaskPath = "Assets/Art/MapReference/MapTerrainMask.png";
    const float MaskMinX = -205f, MaskMinZ = -175f, MaskCell = 0.5f;
    const string RootName = "PerimeterCliffs";
    const string MeshFolder = CliffMeshBuilder.MeshFolder + "/Perimeter";
    const string RockLayerPath = "Assets/Texture/TL_CliffRock.terrainlayer";
    static readonly Vector2 Center = new Vector2(-2.19f, 28.04f); // HomeBase

    // ---- outline ----
    const int Seed = 42;
    const int Rays = 720;                    // 0.5° per ray, ~1.8 m apart at the rim
    const float NoiseWavelength = 110f;      // biggest bay/headland size along the outline (m)
    const int Octaves = 4;
    const float InwardMax = 15f, OutwardMax = 10f;
    const float WestBulge = 40f, WestHalfAngle = 55f; // widen the Mall side
    const int SmoothPasses = 3;
    const float ProtectMargin = 8f;          // keep terrain changes this far from protected objects
    const float WaterLookIn = 30f, WaterMargin = 10f, WaterGapReach = 4f; const int WaterGapPad = 4, GapBlend = 12;

    // ---- hills (the video: falloff × octave noise × height curve) ----
    const float RampWidth = 30f;             // foot → full height distance
    const float HillWavelength = 45f;        // size of individual hills
    const float MaxHeight = 16f, SouthMaxHeight = 5f; // south stays low for the camera
    const float TerraceStep = 4f, RiserFrac = 0.35f;  // stair height and the steep part of each step
    const float FootWarp = 7f, FootWarpWavelength = 22f; // foot line wobble (m)
    const float FadeStart = 80f, FadeEnd = 110f;      // blend back into the original ground this far out
    const float WallOffset = 6f, WallTop = 50f;       // invisible boundary wall, metres outside the outline
    const float NodeClearance = 2.5f;

    // ---- dressing ----
    const float RockCell = 4f, FootRockCell = 3f, TreeCell = 8f;
    const int MaxRocks = 1500, MaxTrees = 400;
    // Prefab paths to scatter. Empty = nothing placed (2026-11-25: the user removed the third-party rocks/trees and
    // dresses the hills with their own trees). Repeat a path to weight it.
    static readonly string[] BigRocks = { };   // steep slopes, 2.5–6.5 m
    static readonly string[] SmallRocks = { }; // along the foot, 0.6–1.8 m
    static readonly string[] Trees = { };      // flat terraces, prefab's own size ×0.8–1.35

    // Per-run outline state (editor one-off, single thread).
    static float[] r, minR, gapW, south;
    static bool[] gap;
    static Mask mask;

    [MenuItem("Tools/Cute Carnage/Build Perimeter Cliffs")]
    static void Build()
    {
        Terrain terrain = Terrain.activeTerrain;
        GameObject blockout = GameObject.Find("Map_Blockout");
        if (terrain == null || blockout == null || !System.IO.File.Exists(MaskPath))
        {
            Debug.LogError("[PerimeterCliffs] Needs the active Terrain, Map_Blockout and " + MaskPath);
            return;
        }
        mask = new Mask(MaskPath);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Perimeter Cliffs");
        int group = Undo.GetCurrentGroup();

        Transform old = blockout.transform.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Build Perimeter Cliffs");
        EnsureLayer(terrain.terrainData, RockLayer());
        if (!RestoreTerrain(terrain)) BackupTerrain(terrain); // every run starts from the original ground

        float[] baseR = BuildOutline(ProtectedRects(blockout.transform));
        EditTerrain(terrain, baseR, StructureRects(blockout.transform));

        var root = new GameObject(RootName);
        root.transform.SetParent(blockout.transform, false);
        Undo.RegisterCreatedObjectUndo(root, "Build Perimeter Cliffs");
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(CliffMeshBuilder.MeshFolder, "Perimeter");
        BuildWall(root.transform);
        int rocks = Dress(terrain, root.transform, out int trees);

        int disabled = 0;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!IsRimObject(t)) continue;
            Undo.RecordObject(t.gameObject, "Build Perimeter Cliffs");
            t.gameObject.SetActive(false);
            disabled++;
        }

        int removed = 0;
        var gone = new HashSet<GameObject>();
        foreach (ResourceNode node in Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None))
        {
            Vector2 p = new Vector2(node.transform.position.x, node.transform.position.z);
            if (FootDistance(p, out int i, out _) < -NodeClearance || gapW[i] > 0.5f) continue;
            GameObject go = PrefabUtility.GetOutermostPrefabInstanceRoot(node.gameObject) ?? node.gameObject;
            if (!gone.Add(go)) continue;
            Undo.DestroyObjectImmediate(go);
            removed++;
        }

        Undo.CollapseUndoOperations(group);
        Debug.Log($"[PerimeterCliffs] Hills built: {rocks} rocks, {trees} trees, {disabled} rim objects disabled, " +
                  $"{removed} resource nodes removed. Undo: Tools/Cute Carnage/Remove Perimeter Cliffs.");
    }

    /// <summary>Back to before the first Build: original terrain region, rim rocks on, generated objects and meshes gone.
    /// Removed ResourceNodes are not brought back; the TL_CliffRock layer stays on the terrain (unused).</summary>
    [MenuItem("Tools/Cute Carnage/Remove Perimeter Cliffs")]
    static void Remove()
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Remove Perimeter Cliffs");
        int group = Undo.GetCurrentGroup();
        GameObject root = GameObject.Find("Map_Blockout/" + RootName);
        if (root != null) Undo.DestroyObjectImmediate(root);
        if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
        Terrain terrain = Terrain.activeTerrain;
        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Remove Perimeter Cliffs");
        bool restored = RestoreTerrain(terrain);
        int enabled = 0;
        foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (!t.gameObject.scene.IsValid() || t.gameObject.activeSelf || !IsRimObject(t)) continue;
            Undo.RecordObject(t.gameObject, "Remove Perimeter Cliffs");
            t.gameObject.SetActive(true);
            enabled++;
        }
        Undo.CollapseUndoOperations(group);
        Debug.Log($"[PerimeterCliffs] Removed. Terrain restored: {restored}, rim objects re-enabled: {enabled}.");
    }

    static bool IsRimObject(Transform t) =>
        t.name == "RimRocks" && t.parent != null && t.parent.name == "Terrain_Features"
        || t.name.StartsWith("RimRock_") && t.name.EndsWith("_Visual");

    // ---------- outline ----------

    static float[] BuildOutline(List<Rect> protectedRects)
    {
        var dir = new Vector2[Rays];
        var baseR = new float[Rays];
        r = new float[Rays];
        minR = new float[Rays];
        gap = new bool[Rays];
        south = new float[Rays];

        for (int i = 0; i < Rays; i++)
        {
            float a = i * 360f / Rays;
            dir[i] = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad));
            south[i] = Mathf.Clamp01((-dir[i].y - 0.55f) / 0.3f);
            float rb = 0f;
            while (rb < 600f && !mask.Outside(Center + dir[i] * rb)) rb += MaskCell;
            baseR[i] = rb;

            float waterR = -1f;
            for (float q = rb - WaterLookIn; q <= rb; q += MaskCell)
                if (mask.Water(Center + dir[i] * q)) waterR = q;
            if (waterR >= rb - WaterGapReach) gap[i] = true;
            minR[i] = waterR >= 0f ? waterR + WaterMargin : 0f;
            foreach (Rect rect in protectedRects) minR[i] = Mathf.Max(minR[i], RayExit(dir[i], rect));

            float n = CircleFbm(a);
            float west = Mathf.Abs(Mathf.DeltaAngle(a, 270f));
            float bulge = west < WestHalfAngle ? WestBulge * 0.5f * (1f + Mathf.Cos(Mathf.PI * west / WestHalfAngle)) : 0f;
            r[i] = rb + bulge + (n > 0f ? n * OutwardMax : n * InwardMax);
        }
        var padded = (bool[])gap.Clone();
        for (int i = 0; i < Rays; i++)
            if (gap[i]) for (int k = -WaterGapPad; k <= WaterGapPad; k++) padded[(i + k + Rays) % Rays] = true;
        gap = padded;

        for (int pass = 0; pass < SmoothPasses; pass++)
        {
            var smooth = new float[Rays];
            for (int i = 0; i < Rays; i++)
            {
                float s = 0f;
                for (int k = -3; k <= 3; k++) s += r[(i + k + Rays) % Rays];
                smooth[i] = gap[i] ? baseR[i] : Mathf.Max(s / 7f, minR[i]);
            }
            r = smooth;
        }

        // 1 inside a gap, easing to 0 over GapBlend rays: there the original rim (and its slope) is kept.
        gapW = new float[Rays];
        for (int i = 0; i < Rays; i++)
        {
            float w = 0f;
            for (int k = -GapBlend; k <= GapBlend; k++)
                if (gap[(i + k + Rays) % Rays]) w = Mathf.Max(w, 1f - Mathf.Abs(k) / (float)(GapBlend + 1));
            gapW[i] = Mathf.SmoothStep(0f, 1f, w);
        }
        return baseR;
    }

    // Octave Perlin sampled on a circle so 0° and 360° match. Roughly -1..1.
    static float CircleFbm(float angleDeg)
    {
        float rad = angleDeg * Mathf.Deg2Rad, radius = 200f / NoiseWavelength;
        float x = Mathf.Cos(rad) * radius + Seed * 0.37f, y = Mathf.Sin(rad) * radius + Seed * 0.71f;
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int o = 0; o < Octaves; o++)
        {
            sum += amp * (Mathf.PerlinNoise(x * freq + o * 13.1f, y * freq) * 2f - 1f);
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return Mathf.Clamp(sum / norm * 1.8f, -1f, 1f);
    }

    /// <summary>2D octave Perlin, 0..1 (each octave: half the size, half the strength).</summary>
    static float Fbm2(Vector2 q, int octaves, float offset)
    {
        float sum = 0f, amp = 1f, freq = 1f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * Mathf.PerlinNoise(q.x * freq + offset + o * 31.7f, q.y * freq + Seed * 0.913f + o * 17.3f);
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum / norm;
    }

    /// <summary>XZ boxes (plus ProtectMargin) of the south village (minus its gatherables), roads and HomeBase.</summary>
    static List<Rect> ProtectedRects(Transform blockout)
    {
        var roots = new List<Transform>();
        Transform village = blockout.Find("Zone_South_RuinedVillage");
        if (village != null) foreach (Transform c in village) if (c.name != "Resources") roots.Add(c);
        if (blockout.Find("Roads") is Transform roads) roots.Add(roads);
        if (GameObject.Find("HomeBase") is GameObject home) roots.Add(home.transform);

        var rects = new List<Rect>();
        foreach (Transform root in roots)
        {
            foreach (Renderer x in root.GetComponentsInChildren<Renderer>()) rects.Add(Flat(x.bounds));
            foreach (Collider x in root.GetComponentsInChildren<Collider>()) if (!x.isTrigger) rects.Add(Flat(x.bounds));
        }
        return rects;
    }

    /// <summary>XZ footprints of placed structures (zones and roads, not their gatherables): copied grass would poke
    /// through their floors, so the opened-ground grass copy skips them.</summary>
    static List<Rect> StructureRects(Transform blockout)
    {
        var rects = new List<Rect>();
        foreach (Transform zone in blockout)
        {
            if (!zone.name.StartsWith("Zone_") && zone.name != "Roads") continue;
            foreach (Renderer x in zone.GetComponentsInChildren<Renderer>())
            {
                if (x.GetComponentInParent<ResourceNode>() != null) continue;
                Bounds b = x.bounds;
                rects.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
            }
        }
        return rects;
    }

    static Rect Flat(Bounds b) => Rect.MinMaxRect(b.min.x - ProtectMargin, b.min.z - ProtectMargin, b.max.x + ProtectMargin, b.max.z + ProtectMargin);

    /// <summary>Distance along the ray from Center to where it leaves the rect, or 0 if it misses.</summary>
    static float RayExit(Vector2 d, Rect rect)
    {
        float tMin = 0f, tMax = 1e6f;
        for (int axis = 0; axis < 2; axis++)
        {
            float o = Center[axis], v = d[axis], lo = rect.min[axis], hi = rect.max[axis];
            if (Mathf.Abs(v) < 1e-6f) { if (o < lo || o > hi) return 0f; continue; }
            float t1 = (lo - o) / v, t2 = (hi - o) / v;
            tMin = Mathf.Max(tMin, Mathf.Min(t1, t2));
            tMax = Mathf.Min(tMax, Mathf.Max(t1, t2));
        }
        return tMax >= tMin ? tMax : 0f;
    }

    static void Polar(Vector2 p, out int nearest, out float radius)
    {
        Vector2 d = p - Center;
        float a = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
        if (a < 0f) a += 360f;
        float f = a / 360f * Rays;
        int i0 = Mathf.FloorToInt(f) % Rays;
        radius = Mathf.Lerp(r[i0], r[(i0 + 1) % Rays], f - Mathf.Floor(f));
        nearest = Mathf.RoundToInt(f) % Rays;
    }

    /// <summary>Signed distance outward past the hills' foot (noise-wobbled outline). Near protected objects
    /// the wobble may only push the foot outward.</summary>
    static float FootDistance(Vector2 p, out int ray, out float outlineDistance)
    {
        Polar(p, out ray, out float rLine);
        outlineDistance = Vector2.Distance(p, Center) - rLine;
        float warp = (Fbm2(p / FootWarpWavelength, 3, 211f) - 0.5f) * 2f * FootWarp;
        if (r[ray] - minR[ray] < ProtectMargin) warp = Mathf.Min(warp, 0f);
        return outlineDistance + warp;
    }

    /// <summary>Hill height (m above the playfield) at `foot` metres past the foot.</summary>
    static float HillHeight(Vector2 p, float foot, float southness)
    {
        float ramp = Mathf.SmoothStep(0f, 1f, foot / RampWidth);
        float hills = Fbm2(p / HillWavelength, 3, 0f);
        float peak = Mathf.Lerp(MaxHeight, SouthMaxHeight, southness) * (0.45f + 0.75f * hills);
        float bumps = (Fbm2(p / 11f, 2, 57f) - 0.5f) * 2f;
        float raw = Mathf.Max(0f, ramp * (peak + bumps));
        // Terrace curve: flat treads, steep risers. Step size wanders so contour lines don't line up.
        float step = Mathf.Lerp(TerraceStep, TerraceStep * 0.6f, southness) * (0.75f + 0.5f * Fbm2(p / 80f, 2, 91f));
        float k = Mathf.Floor(raw / step), f = raw / step - k;
        return (k + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - RiserFrac, 1f, f))) * step;
    }

    // ---------- terrain ----------

    static void EditTerrain(Terrain terrain, float[] baseR, List<Rect> structures)
    {
        TerrainData d = terrain.terrainData;
        Vector3 pos = terrain.GetPosition(), size = d.size;
        Regions(terrain, out RectInt hr, out RectInt ar, out RectInt dr);

        int res = d.heightmapResolution;
        float[,] h = d.GetHeights(hr.x, hr.y, hr.width, hr.height);
        float ground = -pos.y / size.y;
        for (int z = 0; z < hr.height; z++)
        for (int x = 0; x < hr.width; x++)
        {
            var p = new Vector2(pos.x + (hr.x + x) / (float)(res - 1) * size.x, pos.z + (hr.y + z) / (float)(res - 1) * size.z);
            float foot = FootDistance(p, out int i, out float outline);
            ref float v = ref h[z, x];
            float original = v;
            float made;
            if (foot > 0f)
            {
                made = (HillHeight(p, foot, south[i]) - pos.y) / size.y;
                made = Mathf.Lerp(made, original, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FadeStart, FadeEnd, outline)));
            }
            else made = mask.Outside(p) && original > ground ? ground : original;
            v = Mathf.Lerp(made, original, gapW[i]);
        }
        d.SetHeights(hr.x, hr.y, h);

        // Ground the outline opened up: copy paint and grass from 10 m inside the old rim (same direction, jittered sideways).
        bool Source(Vector2 p, out Vector2 src)
        {
            src = default;
            float foot = FootDistance(p, out int i, out float outline);
            if (gap[i] || foot > 0f || outline >= 0f) return false;
            float dist = outline + r[i];
            if (!mask.Outside(p) && !(r[i] > baseR[i] + 1f && dist > baseR[i] - 4f)) return false;
            Vector2 dirP = (p - Center).normalized;
            float side = (Mathf.PerlinNoise(p.x * 0.15f, p.y * 0.15f) - 0.5f) * 10f;
            src = Center + dirP * (baseR[i] - 10f) + new Vector2(dirP.y, -dirP.x) * side;
            return true;
        }
        Vector2 World(int x, int z, int texRes) => new Vector2(pos.x + (x + 0.5f) / texRes * size.x, pos.z + (z + 0.5f) / texRes * size.z);
        int Tex(float w, float origin, float span, int texRes) => Mathf.Clamp(Mathf.FloorToInt((w - origin) / span * texRes), 0, texRes - 1);

        int ares = d.alphamapResolution, layers = d.alphamapLayers;
        int rock = LayerIndex(d, "TL_CliffRock"), gravel = LayerIndex(d, "TL_Gravel"), dirt = LayerIndex(d, "TL_Dirt");
        int grass = LayerIndex(d, "TL_Grass"), light = LayerIndex(d, "TL_LightGrass"), green = LayerIndex(d, "TL_GroundGreen");
        float[,,] all = d.GetAlphamaps(0, 0, ares, ares);
        float[,,] a = d.GetAlphamaps(ar.x, ar.y, ar.width, ar.height);
        var w = new float[layers];
        for (int z = 0; z < ar.height; z++)
        for (int x = 0; x < ar.width; x++)
        {
            Vector2 p = World(ar.x + x, ar.y + z, ares);
            if (Source(p, out Vector2 src))
            {
                int sx = Tex(src.x, pos.x, size.x, ares), sz = Tex(src.y, pos.z, size.z, ares);
                for (int l = 0; l < layers; l++) a[z, x, l] = all[sz, sx, l];
                continue;
            }
            float foot = FootDistance(p, out int i, out float outline);
            if (foot <= -2f || outline > FadeEnd) continue;
            // Slope paint: rock on steep risers, gravel on the shoulders, mixed grass on flat treads.
            float steep = d.GetSteepness((p.x - pos.x) / size.x, (p.y - pos.z) / size.z);
            float rockW = Mathf.InverseLerp(28f, 42f, steep);
            float gravelW = Mathf.InverseLerp(14f, 28f, steep) * (1f - rockW);
            float flat = 1f - rockW - gravelW;
            float mix = Fbm2(p / 18f, 2, 7f);
            System.Array.Clear(w, 0, layers);
            if (rock >= 0) w[rock] += rockW;
            if (gravel >= 0) w[gravel] += gravelW * 0.7f;
            if (dirt >= 0) w[dirt] += gravelW * 0.3f;
            if (grass >= 0) w[grass] += flat * Mathf.Clamp01(1.2f - mix);
            if (light >= 0) w[light] += flat * Mathf.Clamp01(mix - 0.35f);
            if (green >= 0) w[green] += flat * 0.25f;
            float sum = 0f; foreach (float v in w) sum += v;
            float blend = Mathf.Clamp01((foot + 2f) / 4f) * (1f - gapW[i]); // ease in over the foot, keep gaps as they were
            for (int l = 0; l < layers; l++) a[z, x, l] = Mathf.Lerp(a[z, x, l], sum > 0f ? w[l] / sum : a[z, x, l], blend);
        }
        d.SetAlphamaps(ar.x, ar.y, a);

        int dres = d.detailResolution;
        var underStructure = new bool[dr.height, dr.width];
        foreach (Rect s in structures)
            for (int z = Tex(s.yMin, pos.z, size.z, dres) - dr.y; z <= Tex(s.yMax, pos.z, size.z, dres) - dr.y; z++)
            for (int x = Tex(s.xMin, pos.x, size.x, dres) - dr.x; x <= Tex(s.xMax, pos.x, size.x, dres) - dr.x; x++)
                if (z >= 0 && x >= 0 && z < dr.height && x < dr.width) underStructure[z, x] = true;
        for (int l = 0; l < d.detailPrototypes.Length; l++)
        {
            int[,] allD = d.GetDetailLayer(0, 0, dres, dres, l);
            int[,] det = d.GetDetailLayer(dr.x, dr.y, dr.width, dr.height, l);
            for (int z = 0; z < dr.height; z++)
            for (int x = 0; x < dr.width; x++)
            {
                Vector2 p = World(dr.x + x, dr.y + z, dres);
                if (Source(p, out Vector2 src)) det[z, x] = underStructure[z, x] ? 0 : allD[Tex(src.y, pos.z, size.z, dres), Tex(src.x, pos.x, size.x, dres)];
                else if (FootDistance(p, out int i, out _) > 0f && gapW[i] < 0.5f
                         && d.GetSteepness((p.x - pos.x) / size.x, (p.y - pos.z) / size.z) > 25f) det[z, x] = 0; // no grass on rock
            }
            d.SetDetailLayer(dr.x, dr.y, l, det);
        }
    }

    static int LayerIndex(TerrainData d, string name)
    {
        TerrainLayer[] ls = d.terrainLayers;
        for (int i = 0; i < ls.Length; i++) if (ls[i] != null && ls[i].name == name) return i;
        return -1;
    }

    static TerrainLayer RockLayer()
    {
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(RockLayerPath);
        if (layer != null) return layer;
        layer = new TerrainLayer
        {
            diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture/Seamless Faceted Cliff Rock Wall.png"),
            normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture/Seamless Faceted Cliff Rock Wall_Normal.png"),
            tileSize = new Vector2(8f, 8f),
        };
        AssetDatabase.CreateAsset(layer, RockLayerPath);
        return layer;
    }

    static void EnsureLayer(TerrainData d, TerrainLayer layer)
    {
        var ls = new List<TerrainLayer>(d.terrainLayers);
        if (ls.Contains(layer)) return;
        ls.Add(layer);
        d.terrainLayers = ls.ToArray();
    }

    // ---------- boundary + dressing ----------

    /// <summary>Invisible double-sided wall WallOffset outside the outline: the hard map edge
    /// (terraces are walkable, so the slope alone is not a boundary).</summary>
    static void BuildWall(Transform parent)
    {
        var v = new List<Vector3>(Rays * 2);
        var tris = new List<int>(Rays * 12);
        for (int i = 0; i < Rays; i++)
        {
            float a = i * 360f / Rays * Mathf.Deg2Rad;
            Vector2 p = Center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (r[i] + WallOffset);
            v.Add(new Vector3(p.x, -10f, p.y));
            v.Add(new Vector3(p.x, WallTop, p.y));
        }
        for (int i = 0; i < Rays; i++)
        {
            int a0 = i * 2, b0 = (i + 1) % Rays * 2;
            tris.AddRange(new[] { a0, a0 + 1, b0 + 1, a0, b0 + 1, b0 });
            tris.AddRange(new[] { a0, b0 + 1, a0 + 1, a0, b0, b0 + 1 });
        }
        var mesh = new Mesh { name = "PerimeterWall" };
        mesh.SetVertices(v);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshFolder + "/PerimeterWall.asset");

        var go = new GameObject("BoundaryWall");
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Build Perimeter Cliffs");
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    /// <summary>Rocks on steep ground and along the foot, trees on flat treads. Returns the rock count.</summary>
    static int Dress(Terrain terrain, Transform parent, out int trees)
    {
        TerrainData d = terrain.terrainData;
        Vector3 pos = terrain.GetPosition(), size = d.size;
        var rng = new System.Random(Seed);
        float Rand(float lo, float hi) => Mathf.Lerp(lo, hi, (float)rng.NextDouble());
        var rockRoot = new GameObject("Rocks").transform;
        rockRoot.SetParent(parent, false);
        var treeRoot = new GameObject("Trees").transform;
        treeRoot.SetParent(parent, false);
        var spans = new Dictionary<GameObject, float>();

        GameObject Place(string path, Transform under, Vector2 p, float span, float sink, float tilt)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, under);
            if (!spans.TryGetValue(prefab, out float native))
            {
                Bounds b = new Bounds(go.transform.position, Vector3.zero);
                foreach (Renderer x in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(x.bounds);
                native = Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
                spans[prefab] = native;
            }
            var world = new Vector3(p.x, terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + pos.y, p.y);
            Vector3 n = d.GetInterpolatedNormal((p.x - pos.x) / size.x, (p.y - pos.z) / size.z);
            go.transform.position = world - Vector3.up * sink;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, n, tilt))
                                    * Quaternion.Euler(Rand(-8f, 8f), Rand(0f, 360f), Rand(-8f, 8f));
            if (span > 0f) go.transform.localScale *= span / native;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        float Steep(Vector2 p) => d.GetSteepness((p.x - pos.x) / size.x, (p.y - pos.z) / size.z);
        const float MinX = -380f, MaxX = 350f, MinZ = -320f, MaxZ = 380f;

        int rocks = 0;
        // Big rocks on risers and steep slopes (they also hide stretched terrain texture there).
        for (float z = MinZ; z < MaxZ && rocks < MaxRocks && BigRocks.Length > 0; z += RockCell)
        for (float x = MinX; x < MaxX && rocks < MaxRocks; x += RockCell)
        {
            var p = new Vector2(x + Rand(0f, RockCell), z + Rand(0f, RockCell));
            float foot = FootDistance(p, out int i, out float outline);
            if (foot <= 0.5f || outline > FadeStart || gapW[i] > 0.3f || Steep(p) < 26f || rng.NextDouble() > 0.5) continue;
            Place(BigRocks[rng.Next(BigRocks.Length)], rockRoot, p, Rand(2.5f, 6.5f), Rand(0.3f, 0.9f), 0.6f);
            rocks++;
        }
        // Rubble along the foot line.
        for (float z = MinZ; z < MaxZ && rocks < MaxRocks && SmallRocks.Length > 0; z += FootRockCell)
        for (float x = MinX; x < MaxX && rocks < MaxRocks; x += FootRockCell)
        {
            var p = new Vector2(x + Rand(0f, FootRockCell), z + Rand(0f, FootRockCell));
            float foot = FootDistance(p, out int i, out _);
            if (foot < -1.5f || foot > 5f || gapW[i] > 0.3f || rng.NextDouble() > 0.4) continue;
            Place(SmallRocks[rng.Next(SmallRocks.Length)], rockRoot, p, Rand(0.6f, 1.8f), 0.1f, 0.8f);
            rocks++;
        }
        // Trees on flat treads, clumped by noise.
        trees = 0;
        for (float z = MinZ; z < MaxZ && trees < MaxTrees && Trees.Length > 0; z += TreeCell)
        for (float x = MinX; x < MaxX && trees < MaxTrees; x += TreeCell)
        {
            var p = new Vector2(x + Rand(0f, TreeCell), z + Rand(0f, TreeCell));
            float foot = FootDistance(p, out int i, out float outline);
            if (foot < WallOffset + 2f || outline > FadeStart || gapW[i] > 0.3f || Steep(p) > 16f) continue;
            if (rng.NextDouble() > Fbm2(p / 35f, 2, 133f) * 0.9f - 0.1f) continue;
            GameObject t = Place(Trees[rng.Next(Trees.Length)], treeRoot, p, 0f, 0.1f, 0f);
            if (t != null) t.transform.localScale *= Rand(0.8f, 1.35f);
            trees++;
        }
        return rocks;
    }

    // ---------- terrain backup (original ground of the edited region, written once) ----------

    const string TerrainBackupPath = "EditorBackups/PerimeterTerrainOriginal.bytes"; // outside Assets: not imported or built

    static bool RestoreTerrain(Terrain terrain)
    {
        if (!System.IO.File.Exists(TerrainBackupPath)) return false;
        TerrainData d = terrain.terrainData;
        Regions(terrain, out RectInt hr, out RectInt ar, out RectInt dr);
        using (var br = new System.IO.BinaryReader(System.IO.File.OpenRead(TerrainBackupPath)))
        {
            var h = new float[hr.height, hr.width];
            for (int z = 0; z < hr.height; z++) for (int x = 0; x < hr.width; x++) h[z, x] = br.ReadSingle();
            int layers = d.alphamapLayers;
            var a = new float[ar.height, ar.width, layers];
            for (int z = 0; z < ar.height; z++) for (int x = 0; x < ar.width; x++) for (int l = 0; l < layers; l++) a[z, x, l] = br.ReadSingle();
            d.SetHeights(hr.x, hr.y, h);
            d.SetAlphamaps(ar.x, ar.y, a);
            for (int l = 0; l < d.detailPrototypes.Length; l++)
            {
                var det = new int[dr.height, dr.width];
                for (int z = 0; z < dr.height; z++) for (int x = 0; x < dr.width; x++) det[z, x] = br.ReadInt32();
                d.SetDetailLayer(dr.x, dr.y, l, det);
            }
        }
        return true;
    }

    static void BackupTerrain(Terrain terrain)
    {
        TerrainData d = terrain.terrainData;
        Regions(terrain, out RectInt hr, out RectInt ar, out RectInt dr);
        float[,] h = d.GetHeights(hr.x, hr.y, hr.width, hr.height);
        float[,,] a = d.GetAlphamaps(ar.x, ar.y, ar.width, ar.height);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(TerrainBackupPath));
        using (var bw = new System.IO.BinaryWriter(System.IO.File.Create(TerrainBackupPath)))
        {
            foreach (float v in h) bw.Write(v); // row-major [z, x]
            foreach (float v in a) bw.Write(v);
            for (int l = 0; l < d.detailPrototypes.Length; l++)
                foreach (int v in d.GetDetailLayer(dr.x, dr.y, dr.width, dr.height, l)) bw.Write(v);
        }
    }

    // Covers outline + FadeEnd on every side. Changing it invalidates the backup: Remove first, delete the file, then Build.
    const float EditMinX = -380f, EditMaxX = 350f, EditMinZ = -320f, EditMaxZ = 380f;

    /// <summary>Heightmap, alphamap and detail index rects covering the edited world area.</summary>
    static void Regions(Terrain terrain, out RectInt heights, out RectInt alphas, out RectInt details)
    {
        TerrainData d = terrain.terrainData;
        Vector3 pos = terrain.GetPosition(), size = d.size;
        RectInt Rect(int res, int last)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((EditMinX - pos.x) / size.x * res), 0, last);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((EditMaxX - pos.x) / size.x * res), 0, last);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((EditMinZ - pos.z) / size.z * res), 0, last);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((EditMaxZ - pos.z) / size.z * res), 0, last);
            return new RectInt(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        }
        heights = Rect(d.heightmapResolution - 1, d.heightmapResolution - 1);
        alphas = Rect(d.alphamapResolution, d.alphamapResolution - 1);
        details = Rect(d.detailResolution, d.detailResolution - 1);
    }

    // ---------- mask ----------

    sealed class Mask
    {
        readonly int nx, nz;
        readonly bool[] water, outside;

        public Mask(string path)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(path)); // row 0 = south
            nx = tex.width;
            nz = tex.height;
            Color32[] px = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            water = new bool[px.Length];
            outside = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) { water[i] = px[i].r > 127; outside[i] = px[i].g > 127; }
        }

        int Index(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - MaskMinX) / MaskCell), z = Mathf.FloorToInt((p.y - MaskMinZ) / MaskCell);
            return x < 0 || z < 0 || x >= nx || z >= nz ? -1 : z * nx + x;
        }

        public bool Outside(Vector2 p) { int i = Index(p); return i < 0 || outside[i]; }
        public bool Water(Vector2 p) { int i = Index(p); return i >= 0 && water[i]; }
    }
}
