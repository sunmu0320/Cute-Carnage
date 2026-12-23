using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class MartYardImport
{
    const string Art = "Assets/Art/Props/MartYard/";
    const string Modules = "Assets/Prefabs/Map/Mart/Modules/";
    const string Output = "Assets/Prefabs/Props/MartYard/";
    const string Roof = "YardRoof_12x14";

    [MenuItem("Tools/West Mart/Build MartYard Prefabs")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build MartYard in Edit Mode.");

        var model = Load<GameObject>(Art + "MartYard.fbx");
        var meshes = model.GetComponentsInChildren<MeshFilter>(true)
            .ToDictionary(m => m.name, m => m.sharedMesh);
        var palette = Load<Texture2D>(Art + "T_MartYard_BaseColor.png");
        var red = Load<Material>(Art + "M_MartYard.mat");
        var teal = Load<Material>(Art + "M_MartYard_Teal.mat");
        var grimeWall = Load<Material>("Assets/Art/Materials/SurfaceGrime/M_Grime_Wall.mat");
        var grimeDock = Load<Material>(Art + "M_Grime_YardDock.mat");
        var rampMat = Load<Material>(Art + "M_MartYard_Ramp.mat");
        var importer = AssetImporter.GetAtPath(Art + "MartYard.fbx") as ModelImporter;
        if (!importer || importer.materialImportMode != ModelImporterMaterialImportMode.None ||
            meshes.Count != 8 || palette.filterMode != FilterMode.Point)
            throw new InvalidDataException("Check the MartYard model and palette import settings.");
        foreach (var mat in new[] { red, teal })
            if (mat.shader.name != "Universal Render Pipeline/Lit" || mat.GetTexture("_BaseMap") != palette ||
                mat.GetTextureOffset("_BaseMap") != new Vector2(mat == teal ? .5f : 0, 0) ||
                mat.IsKeywordEnabled("_EMISSION"))
                throw new InvalidDataException("Check palette and shader on " + mat.name);

        // As in MartSigns, mesh vertices are already in prefab space after Unity's X reflection.
        void Check(string part, Vector3 min, Vector3 max)
        {
            var mesh = meshes[part];
            if (!mesh || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) > 4500 ||
                Vector3.Distance(mesh.bounds.min, min) > .003f || Vector3.Distance(mesh.bounds.max, max) > .003f)
                throw new InvalidDataException("Check bounds, scale or topology of " + part);
        }
        Check(Roof, new Vector3(-6.3f, 4, -7.4f), new Vector3(6.3f, 4.97f, 7.3f));
        foreach (string state in new[] { "Closed", "Damaged" })
            Check("YardShutter_" + state, new Vector3(-1.7f, 0, -.25f), new Vector3(1.7f, 3.2f, .21f));
        Check("YardDock", new Vector3(-7.5f, 0, -3.2f), new Vector3(2.5f, 1.202f, 3));
        Check("YardDock_Ramp", new Vector3(2.5f, 0, -3), new Vector3(7.5f, 1.2f, 3));
        Check("Container_Body", new Vector3(-1.25f, 0, -3f), new Vector3(1.25f, 2.6f, 3f));
        Check("Container_Door_L", new Vector3(-1.106f, .145f, -3), new Vector3(-.008f, 2.348f, -2.73f));
        Check("Container_Door_R", new Vector3(.008f, .145f, -3), new Vector3(1.106f, 2.348f, -2.73f));

        var modules = new[] { "Wall_4m", "Wall_2m", "Wall_OpenFrame_4m", "Corner_Pillar" }
            .ToDictionary(name => name, name => Load<GameObject>(Modules + name + ".prefab"));
        EnsureFolder(Output.TrimEnd('/'));
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            // Keep every temporary object in the private scene, even at creation.
            var empty = (GameObject)Object.Instantiate(model, scene);
            while (empty.transform.childCount > 0)
                Object.DestroyImmediate(empty.transform.GetChild(0).gameObject);
            if (empty.GetComponents<Component>().Length != 1)
                throw new InvalidDataException("Expected a transform-only MartYard root.");
            empty.layer = 0;
            empty.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            empty.transform.localScale = Vector3.one;

            GameObject Node(string name, GameObject parent = null)
            {
                var obj = (GameObject)Object.Instantiate(empty, scene);
                obj.name = name;
                if (parent) obj.transform.SetParent(parent.transform, false);
                return obj;
            }

            GameObject Part(GameObject root, string key, Material material, string name = null)
            {
                var obj = Node(name ?? key, root);
                obj.AddComponent<MeshFilter>().sharedMesh = meshes[key];
                obj.AddComponent<MeshRenderer>().sharedMaterial = material;
                // Same mesh drawn again as world-space dirt, as on the mart walls.
                var grime = Node("Grime", obj);
                grime.AddComponent<MeshFilter>().sharedMesh = meshes[key];
                var dirt = grime.AddComponent<MeshRenderer>();
                dirt.sharedMaterial = key.StartsWith("YardDock") ? grimeDock : grimeWall;
                dirt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dirt.receiveShadows = false;
                return obj;
            }

            GameObject Save(GameObject root, int colliderCount)
            {
                string path = Output + root.name + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new IOException("Cannot save " + path);
                Object.DestroyImmediate(root);
                var asset = Load<GameObject>(path);
                if (asset.GetComponentsInChildren<Transform>(true).Any(t => t.gameObject.layer != 0) ||
                    asset.GetComponentsInChildren<Collider>(true).Length != colliderCount)
                    throw new InvalidDataException("Check Default layers and colliders in " + path);
                return asset;
            }

            var roof = Node(Roof);
            Part(roof, Roof, red, "Roof");
            var roofAsset = Save(roof, 0);

            var dock = Node("YardDock");
            Part(dock, "YardDock", red, "Platform");
            Box(dock, -2.5f, .6f, 0, 10, 1.2f, 6);
            // Use the rendered triangular prism itself. Both tops meet at (2.5, 1.2).
            var ramp = Part(dock, "YardDock_Ramp", rampMat, "Ramp").AddComponent<MeshCollider>();
            ramp.sharedMesh = meshes["YardDock_Ramp"];
            ramp.convex = true;
            Save(dock, 2);

            foreach (var mat in new[] { red, teal })
            foreach (bool open in new[] { false, true })
            {
                string color = mat == red ? "Red" : "Teal";
                var root = Node("YardContainer_" + color + (open ? "_Open" : "_Closed"));
                Part(root, "Container_Body", mat);
                foreach (bool swung in new[] { false, true })
                {
                    var pair = Node(swung ? "Doors_Open" : "Doors_Closed", root);
                    foreach (int side in new[] { -1, 1 })
                    {
                        string key = "Container_Door_" + (side == -1 ? "L" : "R");
                        var door = Part(pair, key, mat, key + (swung ? "_Open" : "_Closed")).transform;
                        if (!swung) continue;
                        var hinge = new Vector3(side * 1.055f, 0, -2.92f);
                        door.localRotation = Quaternion.Euler(0, -side * 130, 0);
                        door.localPosition = hinge - door.localRotation * hinge;
                    }
                    pair.SetActive(open == swung);
                }
                if (!open) Box(root, 0, 1.3f, 0, 2.5f, 2.6f, 6);
                // Leave the mouth of the open one clear.
                if (open)
                {
                    Box(root, 0, .07f, 0, 2.5f, .14f, 6);
                    Box(root, 0, 2.475f, 0, 2.5f, .25f, 6);
                    foreach (int side in new[] { -1, 1 })
                        Box(root, side * 1.1425f, 1.245f, 0, .215f, 2.21f, 6);
                    Box(root, 0, 1.245f, 2.8875f, 2.07f, 2.21f, .225f);
                }
                var asset = Save(root, open ? 5 : 1);
                var active = asset.GetComponentsInChildren<MeshFilter>().Where(m => m.name != "Grime").ToArray();
                if (active.Length != 3 || active.Sum(m => (long)m.sharedMesh.GetIndexCount(0)) > 4500)
                    throw new InvalidDataException("Check enabled doors in " + asset.name);
            }

            // Mirrored dock (ramp to the west), so the lane between the warehouses stays open.
            var dockWest = Node("YardDock_West");
            var flip = new Vector3(-1, 1, 1);
            Part(dockWest, "YardDock", red, "Platform").transform.localScale = flip;
            Box(dockWest, 2.5f, .6f, 0, 10, 1.2f, 6);
            var rampWest = Part(dockWest, "YardDock_Ramp", rampMat, "Ramp").AddComponent<MeshCollider>();
            rampWest.transform.localScale = flip;
            rampWest.sharedMesh = meshes["YardDock_Ramp"];
            rampWest.convex = true;
            var dockWestAsset = Save(dockWest, 2);

            // Concrete base: a cube whose UVs all sit on the ramp's concrete swatch.
            const string plinthPath = Art + "YardPlinth.asset";
            var plinthMesh = AssetDatabase.LoadAssetAtPath<Mesh>(plinthPath);
            if (!plinthMesh)
            {
                plinthMesh = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
                plinthMesh.uv = Enumerable.Repeat(meshes["YardDock_Ramp"].uv[0], plinthMesh.vertexCount).ToArray();
                AssetDatabase.CreateAsset(plinthMesh, plinthPath);
            }
            meshes["YardPlinth"] = plinthMesh;

            var shutters = new System.Collections.Generic.Dictionary<string, GameObject>();
            // "Dock" comes last: it reuses both shutters, raised to the dock's height.
            foreach (string state in new[] { "Closed", "Damaged", "Dock" })
            {
                bool raised = state == "Dock";
                if (!raised)
                {
                var shutter = Node("YardShutter_" + state);
                Part(shutter, shutter.name, red, "Shutter");
                Box(shutter, 0, 1.6f, 0, 3.4f, 3.2f, .5f);
                shutters[state] = Save(shutter, 1);
                }
                var warehouse = Node("YardWarehouse_" + state);
                void Nest(GameObject source, string name, float x, float z, float yaw = 0)
                {
                    var obj = (GameObject)PrefabUtility.InstantiatePrefab(source, scene);
                    obj.transform.SetParent(warehouse.transform, false);
                    obj.transform.localPosition = new Vector3(x, 0, z);
                    obj.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                    obj.name = name;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                }
                for (int i = 0; i < 3; ++i)
                {
                    if (!raised) Nest(modules[i == 1 ? "Wall_OpenFrame_4m" : "Wall_4m"], "South_" + i, -6 + 4*i, -7);
                    Nest(modules["Wall_4m"], "North_" + i, 6 - 4*i, 7, 180);
                }
                if (raised)
                {
                    Nest(modules["Wall_2m"], "South_0", -6, -7);
                    Nest(modules["Wall_OpenFrame_4m"], "South_1", -4, -7);
                    Nest(modules["Wall_OpenFrame_4m"], "South_2", 0, -7);
                    Nest(modules["Wall_2m"], "South_3", 4, -7);
                }
                foreach (int side in new[] { -1, 1 })
                {
                    string label = side == 1 ? "East" : "West";
                    for (int i = 0; i < 4; ++i)
                        Nest(modules[i == 3 ? "Wall_2m" : "Wall_4m"], label + "_" + i,
                            side * 6, side * (-7 + 4*i), -90 * side);
                    Nest(modules["Corner_Pillar"], "South" + label, side * 6, -7);
                    Nest(modules["Corner_Pillar"], "North" + label, side * 6, 7);
                }
                Nest(roofAsset, Roof, 0, 0);
                // Trim the eaves so the shutter shows from the 74.5 degree game camera.
                warehouse.transform.Find(Roof).localScale = new Vector3(1, 1, .965f);
                if (raised)
                {
                    Nest(shutters["Closed"], "Shutter_Closed", -2, -7);
                    Nest(shutters["Damaged"], "Shutter_Damaged", 2, -7);
                    foreach (Transform child in warehouse.transform) child.localPosition += Vector3.up * 1.2f;
                    var plinth = Part(warehouse, "YardPlinth", red, "Plinth");
                    plinth.transform.localPosition = Vector3.up * .6f;
                    plinth.transform.localScale = new Vector3(12.7f, 1.2f, 14.7f);
                    plinth.AddComponent<BoxCollider>();
                    Nest(dockWestAsset, "YardDock_West", -2.5f, -10.35f);
                    // 13 solid walls, 2 x 3 frame boxes, 4 pillars, 2 shutters, plinth, 2 dock.
                    var tall = Save(warehouse, 28);
                    if (tall.transform.childCount != 24)
                        throw new InvalidDataException("Incomplete warehouse " + tall.name);
                    continue;
                }
                var line = Load<GameObject>("Assets/Prefabs/Props/StreetKit/Mark_EdgeLine_4m.prefab");
                Nest(line, "Bay_West", -2.15f, -7.4f, 90);
                Nest(line, "Bay_East", 2f, -7.4f, 90);
                Nest(line, "Bay_Front", -2, -11.4f);
                var tracks = Load<GameObject>("Assets/Prefabs/Props/GroundStains/Stain_TireTracks.prefab");
                Nest(tracks, "Bay_Tracks", 0, -10.4f, 0);
                var track = warehouse.transform.Find("Bay_Tracks");
                track.localPosition += Vector3.up * .03f;
                track.localScale = new Vector3(2.6f, 1, 6.5f);
                if (!raised) Nest(shutters[state], shutters[state].name, 0, -7);
                int extra = 0, colliders = 0;
                if (state == "Damaged")
                {
                    // From above the shutter is a sliver, so the mess in front tells the two apart.
                    var pallet = Load<GameObject>("Assets/Art/AIPipeline/Prefabs/prop/CC_prop_wooden+pallet.prefab");
                    Nest(pallet, "Pallet_A", 2.9f, -8.6f, 24);
                    Nest(pallet, "Pallet_B", -3.4f, -9.6f, -38);
                    Nest(Load<GameObject>("Assets/Prefabs/Props/GroundStains/Stain_OilPool.prefab"), "Bay_Oil", .9f, -9.3f, 60);
                    var oil = warehouse.transform.Find("Bay_Oil");
                    oil.localPosition += Vector3.up * .035f;
                    oil.localScale = new Vector3(3, 1, 3);
                    extra = 3;
                    colliders = 2 * pallet.GetComponentsInChildren<Collider>(true).Length;
                }
                // 13 solid walls, 3 frame boxes, 4 pillars, 1 shutter, plus any pallets.
                var asset = Save(warehouse, 21 + colliders);
                if (asset.transform.childCount != 24 + extra)
                    throw new InvalidDataException("Incomplete warehouse " + asset.name);
                foreach (Transform child in asset.transform)
                    if (!PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject))
                        throw new InvalidDataException("Missing nested prefab link on " + child.name);
            }
            Debug.Log("Built twelve West Mart yard prefabs in " + Output);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void Box(GameObject obj, float x, float y, float z, float w, float h, float d)
    {
        var box = obj.AddComponent<BoxCollider>();
        box.center = new Vector3(x, y, z);
        box.size = new Vector3(w, h, d);
    }

    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new FileNotFoundException(path);
        return asset;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        if (slash < 0) throw new DirectoryNotFoundException(path);
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, path.Substring(slash + 1))))
            throw new IOException("Cannot create " + path);
    }
}
