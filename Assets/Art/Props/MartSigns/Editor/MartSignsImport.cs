using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal static class MartSignsImport
{
    const string Art = "Assets/Art/Props/MartSigns/";
    const string Prefabs = "Assets/Prefabs/Props/MartSigns";
    const string LogPath = Art + "Source~/import.log";

    [MenuItem("Tools/West Mart/Build MartSigns Prefabs")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build MartSigns in Edit Mode.");

        var model = Load<GameObject>(Art + "MartSigns.fbx");
        var parts = model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m => m.name);
        if (parts.Count != 9) throw new InvalidDataException("Expected nine sign meshes.");
        var atlas = Load<Texture2D>(Art + "T_MartSigns_BaseColor.png");
        var plain = Load<Material>(Art + "M_MartSigns.mat");
        if (plain.shader.name != "Universal Render Pipeline/Lit" || plain.GetTexture("_BaseMap") != atlas ||
            !Mathf.Approximately(plain.GetFloat("_Smoothness"), .15f) || plain.IsKeywordEnabled("_EMISSION"))
            throw new InvalidDataException("Check shader and atlas on " + plain.name);

        EnsureFolder(Prefabs);
        Directory.CreateDirectory(Art + "Source~");
        Directory.CreateDirectory(Art + "Reference~");
        var report = new StringBuilder("Unity " + Application.unityVersion + " | root-space bounds (m)\n");
        var preview = new PreviewRenderUtility();
        try
        {
            // Clone directly into the private scene. Even the empty objects must
            // never be created in the active scene, including for a single frame.
            Scene scene = preview.camera.gameObject.scene;
            var empty = (GameObject)Object.Instantiate(model, scene);
            while (empty.transform.childCount > 0)
                Object.DestroyImmediate(empty.transform.GetChild(0).gameObject);
            empty.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            empty.transform.localScale = Vector3.one;
            empty.isStatic = false;
            if (empty.GetComponents<Component>().Length != 1)
                throw new InvalidDataException("Expected a transform-only FBX root.");

            GameObject Node(string name, Transform parent = null)
            {
                var go = (GameObject)Object.Instantiate(empty, scene);
                go.name = name;
                go.transform.SetParent(parent, false);
                return go;
            }

            foreach (bool facade in new[] { true, false })
            {
                string kind = facade ? "Facade" : "Pole";
                string path = Prefabs + "/MartSign_" + kind + ".prefab";
                string looseName = facade ? "LooseT" : "LooseLamp";
                string[] names = facade
                    ? new[] { "Board", "LettersOn", "LettersFlicker", "LetterDead", looseName }
                    : new[] { "Body", "LettersOn", "LettersFlicker", looseName };
                var root = Node("MartSign_" + kind);
                try
                {
                    var pivot = Node(facade ? "ScrewPivot" : "LampPivot", root.transform).transform;
                    float tilt = (facade ? 20f : 12f) * Mathf.Deg2Rad;
                    var normal = new Vector3(0, Mathf.Sin(tilt), -Mathf.Cos(tilt));
                    pivot.localRotation = Quaternion.LookRotation(normal, Vector3.up);
                    long tris = 0;
                    foreach (string suffix in names)
                    {
                        var source = parts[kind + "_" + suffix];
                        var mesh = source.sharedMesh;
                        bool loose = suffix == looseName;
                        var origin = source.transform.localPosition;
                        if (!mesh || mesh.subMeshCount != 1 ||
                            (!loose && origin.sqrMagnitude > .000001f) ||
                            (facade && mesh.bounds.max.z + origin.z > .0001f))
                            throw new InvalidDataException("Check FBX geometry for " + source.name);
                        tris += mesh.GetIndexCount(0) / 3;
                        var node = Node(source.name, root.transform);
                        node.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var renderer = node.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = plain;
                        node.isStatic = !loose;
                        if (!loose) continue;

                        // The rest tilt is baked into vertices. Undo only the pivot's
                        // axis alignment so BrokenSign can rotate it in local space.
                        pivot.localPosition = origin;
                        node.transform.SetParent(pivot, false);
                        node.transform.localRotation = Quaternion.Inverse(pivot.localRotation);
                    }
                    var expected = facade ? new Vector3(5.215f, 1.67234f, -.52831f)
                                          : new Vector3(2.75435f, 6.65009f, -.10405f);
                    if (tris > 2500 || Vector3.Distance(pivot.localPosition, expected) > .002f)
                        throw new InvalidDataException("Check triangle budget and FBX units/axes for " + kind);

                    if (!facade)
                    {
                        // One volume per support, spanning its footing to just below the panel.
                        AddPost(root, -1.73f, 5.02f);
                        AddPost(root, 1.73f, 4.68f);
                    }
                    var sign = new SerializedObject(root.AddComponent<BrokenSign>());
                    sign.FindProperty("loosePart").objectReferenceValue = pivot;
                    sign.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved) throw new IOException("Could not write " + path);
                }
                finally { Object.DestroyImmediate(root); }

                var copy = (GameObject)Object.Instantiate(Load<GameObject>(path), scene);
                try
                {
                    Verify(copy, facade, report);
                    Capture(preview, kind, 0);
                    Capture(preview, kind, 66.5f);
                }
                finally { Object.DestroyImmediate(copy); }
            }
            Debug.Log("MartSigns built. See " + LogPath);
        }
        finally
        {
            preview.Cleanup();
            File.WriteAllText(LogPath, report.ToString());
        }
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

    static void AddPost(GameObject root, float x, float height)
    {
        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(x, height * .5f, 0);
        box.size = new Vector3(1.25f, height, 1.18f);
    }

    static void Verify(GameObject copy, bool facade, StringBuilder report)
    {
        var meshes = copy.GetComponentsInChildren<MeshFilter>();
        long total = 0;
        foreach (var filter in meshes)
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            var bounds = renderer.bounds;
            long count = filter.sharedMesh.GetIndexCount(0) / 3;
            total += count;
            report.AppendLine($"{filter.name}  {count} tris  min {bounds.min.ToString("F5")}  " +
                              $"max {bounds.max.ToString("F5")}  origin {filter.transform.position.ToString("F5")}");
        }
        var sign = new SerializedObject(copy.GetComponent<BrokenSign>());
        var pivot = sign.FindProperty("loosePart").objectReferenceValue as Transform;
        report.AppendLine($"{copy.name}  {total} tris  loosePart={pivot?.name ?? "null"}");
        if (meshes.Length != (facade ? 5 : 4) ||
            !pivot || pivot.childCount != 1 || pivot.gameObject.isStatic ||
            pivot.GetChild(0).gameObject.isStatic || pivot.GetChild(0).localPosition.sqrMagnitude > .000001f ||
            copy.GetComponentsInChildren<Collider>().Length != (facade ? 0 : 2) ||
            copy.GetComponentInChildren<Light>())
            throw new InvalidDataException("Invalid saved prefab " + copy.name);
    }

    static void Capture(PreviewRenderUtility preview, string kind, float pitch)
    {
        bool facade = kind == "Facade";
        bool game = pitch > 0;
        int width = facade ? 1440 : 880;
        int height = facade ? 384 : game ? 640 : 1120;
        var cam = preview.camera;
        cam.orthographic = true;
        cam.orthographicSize = (facade ? 6.55f : 3.55f) * height / width;
        cam.nearClipPlane = .1f;
        cam.farClipPlane = 50;
        cam.transform.rotation = Quaternion.Euler(pitch, 0, 0);
        var center = facade ? new Vector3(0, .765f, -.65f) : new Vector3(0, 4.115f, -.12f);
        cam.transform.position = center - cam.transform.forward * 20;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.52f, .51f, .5f);
        preview.ambientColor = new Color(.37f, .36f, .35f);
        var key = preview.lights[0];
        var fill = preview.lights[1];
        key.type = fill.type = LightType.Directional;
        key.color = fill.color = Color.white;
        key.intensity = 1.1f;
        fill.intensity = .45f;
        key.transform.rotation = Quaternion.Euler(48, 30, 0);
        fill.transform.rotation = Quaternion.Euler(24, -57, 0);

        var previous = RenderTexture.active;
        Texture2D image = null;
        try
        {
            preview.BeginPreview(new Rect(0, 0, width, height), GUIStyle.none);
            preview.Render(true);
            var target = (RenderTexture)preview.EndPreview();
            RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            string view = game ? "Game66" : "Front";
            File.WriteAllBytes(Art + $"Reference~/{kind}_{view}.png", image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image) Object.DestroyImmediate(image);
        }
    }
}
