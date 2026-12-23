using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class MartFrontImport
{
    const string Art = "Assets/Art/Props/MartFront/";
    const string Output = "Assets/Prefabs/Props/MartFront/";
    const string Merchandiser = "IceFreezer_Glass";

    [MenuItem("Tools/West Mart/Build MartFront Prefabs")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build MartFront in Edit Mode.");

        var model = Load<GameObject>(Art + "MartFront.fbx");
        var meshes = model.GetComponentsInChildren<MeshFilter>(true)
            .ToDictionary(f => f.name, f => f.sharedMesh);
        var importer = AssetImporter.GetAtPath(Art + "MartFront.fbx") as ModelImporter;
        var palette = Load<Texture2D>(Art + "T_MartFront_BaseColor.png");
        var paint = Load<Material>(Art + "M_MartFront.mat");
        var glass = Load<Material>("Assets/Art/Buildings/Mart/M_MartGlass.mat");
        if (!importer || importer.materialImportMode != ModelImporterMaterialImportMode.None ||
            meshes.Count != 9 || palette.filterMode != FilterMode.Point ||
            paint.GetTexture("_BaseMap") != palette || paint.IsKeywordEnabled("_EMISSION"))
            throw new InvalidDataException("Check MartFront model and palette settings.");

        // Like MartYard, vertices already include the conversion to Unity prefab space.
        int Check(string name, Vector3 size, int limit)
        {
            var m = meshes[name];
            if (!m || m.subMeshCount != 1 || m.GetTopology(0) != MeshTopology.Triangles ||
                m.GetIndexCount(0) > limit * 3 ||
                Vector3.Distance(m.bounds.size, size) > .003f ||
                Vector3.Distance(m.bounds.center, Vector3.up * (size.y * .5f)) > .003f)
                throw new InvalidDataException("Check topology, pivot and bounds of " + name);
            return (int)m.GetIndexCount(0) / 3;
        }

        Check("Bollard", new Vector3(.36f, 1.05f, .36f), 150);
        Check("Bollard_Bent", new Vector3(.57011f, 1.01168f, .46239f), 150);
        Check("Bollard_Fallen", new Vector3(1.30773f, .26614f, .57085f), 150);
        Check("ShoppingCart", new Vector3(.66191f, 1.05228f, 1.0085f), 700);
        Check("ShoppingCart_Tipped", new Vector3(1.13355f, .67625f, 1.03585f), 700);
        Check("CartCorral", new Vector3(5.5f, 1.1f, 2f), 1800);
        Check("IceFreezer_Chest", new Vector3(1.8f, 1.05f, .9f), 600);
        int body = Check(Merchandiser, new Vector3(1.8f, 1.5f, .9f), 600);
        var panes = meshes["Glass"];
        if (!panes || panes.subMeshCount != 1 || panes.GetTopology(0) != MeshTopology.Triangles ||
            panes.GetIndexCount(0) > (600 - body) * 3 ||
            Vector3.Distance(panes.bounds.min, new Vector3(-.832f, .8566f, -.388f)) > .003f ||
            Vector3.Distance(panes.bounds.max, new Vector3(.832f, 1.4308f, .306f)) > .003f)
            throw new InvalidDataException("Check MartFront glass geometry.");

        EnsureFolder(Output.TrimEnd('/'));
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            // Instantiate inside the preview scene so the open scene stays untouched.
            var empty = (GameObject)Object.Instantiate(model, scene);
            while (empty.transform.childCount > 0)
                Object.DestroyImmediate(empty.transform.GetChild(0).gameObject);
            if (empty.GetComponents<Component>().Length != 1)
                throw new InvalidDataException("Expected a transform-only MartFront root.");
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

            void Part(GameObject obj, string key, Material material)
            {
                obj.AddComponent<MeshFilter>().sharedMesh = meshes[key];
                obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            foreach (string key in meshes.Keys.Where(k => k != "Glass").OrderBy(k => k))
            {
                var root = Node(key);
                Part(Node("Body", root), key, paint);
                if (key == Merchandiser)
                    Part(Node("Glass", root), "Glass", glass);

                int expected = 1;
                if (key == "Bollard" || key == "Bollard_Bent")
                {
                    var axis = root;
                    if (key == "Bollard_Bent")
                    {
                        // The plate is offset from the centre of the bent footprint.
                        axis = Node("PostCollider", root);
                        var lean = new Vector3(.2962f, .93969f, .17101f).normalized;
                        axis.transform.localRotation = Quaternion.FromToRotation(Vector3.up, lean);
                        axis.transform.localPosition = new Vector3(-.10506f, .08f, -.05119f) - lean * .08f;
                    }
                    var cap = axis.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.height = 1.05f;
                    cap.radius = .14f;
                    cap.center = Vector3.up * .525f;
                }
                else if (key == "CartCorral")
                {
                    // Two sides, rear rail and the bent section on the right.
                    Box(root, -2.63f, .55f, 0, .2f, 1.1f, 1.96f);
                    Box(root, 2.63f, .55f, 0, .2f, 1.1f, 1.96f);
                    Box(root, 0, .55f, .88f, 5.26f, 1.1f, .16f);
                    Box(root, 2.495f, .916f, .17f, .182f, .29f, .68f);
                    // Separate baskets, leaving the -Z entrance and gaps open.
                    for (int x = -2; x <= 2; ++x)
                        Box(root, x, .52625f, .0925f, .662f, 1.0525f, 1.007f);
                    expected = 9;
                }
                else
                {
                    var bounds = meshes[key].bounds;
                    var box = root.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = bounds.size;
                }

                var path = Output + key + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new IOException("Cannot save " + path);
                Object.DestroyImmediate(root);
                var asset = Load<GameObject>(path);
                if (asset.GetComponentsInChildren<Transform>(true).Any(t => t.gameObject.layer != 0) ||
                    asset.GetComponentsInChildren<Collider>(true).Length != expected ||
                    asset.GetComponentsInChildren<MeshFilter>(true).Length != (key == Merchandiser ? 2 : 1) ||
                    (key == Merchandiser && asset.transform.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial != glass))
                    throw new InvalidDataException("Check MartFront prefab " + path);
            }
            Debug.Log("Built eight West Mart storefront prefabs in " + Output);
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

