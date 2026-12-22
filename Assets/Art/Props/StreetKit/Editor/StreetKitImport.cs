using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class StreetKitImport
{
    const string Art = "Assets/Art/Props/StreetKit/";
    const string Prefabs = "Assets/Prefabs/Props/StreetKit";
    const string LogPath = Art + "Source~/import.log";
    const string ImagePath = Art + "Reference~/StreetKit_Layout65.png";

    // Left-front bounds corner in the contact sheet, independent of pivot.
    static readonly (string name, float x, float z, float width, float depth)[] Layout =
    {
        ("Sidewalk_4m",          0f, 5.7f,   4f,   2f),
        ("Sidewalk_Ramp_2m",   4.6f, 5.7f,   2f,   2f),
        ("Sidewalk_2m",        7.2f, 5.7f,   2f,   2f),
        ("Sidewalk_CornerOuter",9.8f,5.7f,   2f,   2f),
        ("Sidewalk_CornerInner",12.4f,5.7f,  2f,   2f),
        ("Curb_4m",            8.7f, 4.4f,   4f,  .2f),
        ("Mark_ParkingStall",   .3f,   0f, 2.5f,   5f),
        ("Mark_Crosswalk_4m",  3.8f,  .5f,   3f,   4f),
        ("Mark_EdgeLine_4m",   8.7f, 3.4f,   4f, .15f),
        ("Mark_CenterDash_4m", 8.7f, 2.4f,   4f, .15f),
        ("Mark_Arrow",        9.45f,  .5f, 2.5f,   1f)
    };

    [MenuItem("Tools/West Mart/Build StreetKit Prefabs")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Build StreetKit in Edit Mode.");

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "StreetKit.fbx");
        if (!model) throw new FileNotFoundException("Missing StreetKit.fbx");
        var parts = model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m => m.name);
        var concrete = LoadMaterial("Concrete", false);
        var markings = LoadMaterial("Markings", true);
        if (parts.Count != Layout.Length) throw new InvalidDataException("Expected 11 street pieces.");
        foreach (var slot in Layout)
        {
            var mesh = parts[slot.name].sharedMesh;
            bool mark = slot.name.StartsWith("Mark_", StringComparison.Ordinal);
            var min = new Vector3(0, mark ? .01f : 0, 0);
            var size = new Vector3(slot.width, mark ? 0 : .15f, slot.depth);
            if (!mesh || mesh.subMeshCount != 1 || (mesh.bounds.min - min).magnitude > .001f ||
                (mesh.bounds.size - size).magnitude > .001f ||
                mesh.GetIndexCount(0) / 3 > (mark ? 2 : slot.name.Contains("Corner") ? 250 : 150))
                throw new InvalidDataException("Check FBX scale, axes and triangle count for " + slot.name);
        }

        EnsureFolder(Prefabs);
        Directory.CreateDirectory(Art + "Source~");
        Directory.CreateDirectory(Art + "Reference~");
        var report = new StringBuilder("Unity " + Application.unityVersion + " | local bounds (m)\n");
        var preview = new PreviewRenderUtility();
        try
        {
            // Both construction and rendering stay in the private preview scene.
            var scene = preview.camera.gameObject.scene;
            foreach (var slot in Layout)
            {
                var name = slot.name;
                bool mark = name.StartsWith("Mark_", StringComparison.Ordinal);
                var source = parts[name];
                var mesh = source.sharedMesh;
                var piece = (GameObject)Object.Instantiate(source.gameObject, scene);
                string path = Prefabs + "/" + name + ".prefab";
                try
                {
                    piece.name = name;
                    piece.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    piece.transform.localScale = Vector3.one;
                    piece.isStatic = true;
                    var renderer = piece.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = mark ? markings : concrete;
                    renderer.shadowCastingMode = mark ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    renderer.receiveShadows = !mark;
                    if (!mark)
                    {
                        if (name.Contains("Corner") || name.Contains("Ramp"))
                            piece.AddComponent<MeshCollider>().sharedMesh = mesh;
                        else
                        {
                            var box = piece.AddComponent<BoxCollider>();
                            box.center = mesh.bounds.center;
                            box.size = mesh.bounds.size;
                        }
                    }
                    PrefabUtility.SaveAsPrefabAsset(piece, path, out bool saved);
                    if (!saved) throw new IOException("Could not write " + path);
                }
                finally { Object.DestroyImmediate(piece); }

                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset || !asset.isStatic || asset.GetComponent<MeshFilter>().sharedMesh != mesh ||
                    asset.GetComponents<Collider>().Length != (mark ? 0 : 1))
                    throw new InvalidDataException("Invalid prefab " + name);
                var copy = (GameObject)Object.Instantiate(asset, scene);
                var bounds = copy.GetComponent<MeshRenderer>().bounds;
                report.AppendLine($"{name}  {mesh.GetIndexCount(0) / 3} tris  " +
                    $"min {bounds.min.ToString("F4")}  max {bounds.max.ToString("F4")}");
                copy.transform.position = new Vector3(slot.x - bounds.min.x, 0, slot.z - bounds.min.z);
            }
            File.WriteAllText(LogPath, report.ToString());
            Capture(preview);
            Debug.Log("StreetKit built. See " + LogPath + " and " + ImagePath);
        }
        finally { preview.Cleanup(); }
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

    static Material LoadMaterial(string kind, bool cutout)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Art + "M_StreetKit_" + kind + ".mat");
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "T_StreetKit_" + kind + ".png");
        if (!mat || !atlas || mat.shader.name != "Universal Render Pipeline/Lit" ||
            mat.GetTexture("_BaseMap") != atlas || mat.IsKeywordEnabled("_ALPHATEST_ON") != cutout)
            throw new InvalidDataException("Check StreetKit " + kind + " material and atlas.");
        return mat;
    }

    static void Capture(PreviewRenderUtility preview)
    {
        var cam = preview.camera;
        cam.orthographic = true;
        cam.orthographicSize = 4.4f;
        cam.nearClipPlane = .1f;
        cam.farClipPlane = 50;
        cam.transform.rotation = Quaternion.Euler(65, 0, 0);
        var center = new Vector3(7.2f, .075f, 3.85f);
        cam.transform.position = center - cam.transform.forward * 20;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.gray;
        preview.ambientColor = new Color(.34f, .35f, .37f);
        var key = preview.lights[0];
        var fill = preview.lights[1];
        key.type = fill.type = LightType.Directional;
        key.color = fill.color = Color.white;
        key.intensity = 1.1f;
        fill.intensity = .45f;
        key.transform.rotation = Quaternion.Euler(52, 135, 0);
        fill.transform.rotation = Quaternion.Euler(27, -40, 0);

        var ground = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ground.SetColor("_BaseColor", new Color(.34f, .35f, .36f));
        ground.SetFloat("_Smoothness", 0);
        var plane = new Mesh();
        var previous = RenderTexture.active;
        Texture2D image = null;
        try
        {
            plane.vertices = new[] { new Vector3(-20,0,-20), new Vector3(-20,0,20),
                                     new Vector3(20,0,20), new Vector3(20,0,-20) };
            plane.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            plane.RecalculateNormals();
            preview.BeginPreview(new Rect(0, 0, 2000, 1100), GUIStyle.none);
            preview.DrawMesh(plane, Matrix4x4.identity, ground, 0);
            preview.Render(true);
            var target = (RenderTexture)preview.EndPreview();
            RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(ImagePath, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image) Object.DestroyImmediate(image);
            Object.DestroyImmediate(plane);
            Object.DestroyImmediate(ground);
        }
    }
}
