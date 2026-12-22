using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

internal static class WestMartCartonImport
{
    const string N = "HalfOpenCardboardBox";
    const string D = "Assets/Art/Props/" + N + "/";
    const string Fbx = D + N + ".fbx";
    const string Tex = D + "T_" + N + "_BaseColor.png";
    const string Mat = D + "M_" + N + ".mat";
    const string Prefab = "Assets/Prefabs/Props/" + N + ".prefab";
    const string Progress = D + "Source~/import.log";
    static void Log(string s) => File.AppendAllText(Progress, s + "\n");

    [MenuItem("Tools/West Mart/Verify and Capture HalfOpenCardboardBox")]
    static void VerifyAndCapture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Run this command in Edit Mode.");
        try { Build(); }
        catch (Exception e) { Log(e.ToString()); throw; }
    }

    static void Build()
    {
        File.WriteAllText(Progress, "Unity " + Application.unityVersion + " play=" + Application.isPlaying + "\n");
        var material=AssetDatabase.LoadAssetAtPath<Material>(Mat);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Tex);
        if (!texture || !material || material.shader.name!="Universal Render Pipeline/Lit" ||
            material.GetTexture("_BaseMap")!=texture)
            throw new InvalidOperationException("Check the carton URP Lit material and atlas.");
        var model=AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        var meshes=model.GetComponentsInChildren<MeshFilter>(true).OrderBy(r=>r.name).ToArray();
        if(meshes.Length!=3) throw new InvalidOperationException("Expected three FBX meshes.");
        // Resolve by LOD name so the prop survives importer-specific FBX local IDs.
        var root=PrefabUtility.LoadPrefabContents(Prefab);
        try {
            var lod=root.GetComponent<LODGroup>();
            var col=root.GetComponent<BoxCollider>();
            if (!lod || !col || lod.lodCount!=3 || !root.isStatic || root.transform.localPosition!=Vector3.zero)
                throw new InvalidOperationException("Expected a static, origin-centred carton with three LODs and a box collider.");
            bool dirty=false;
            var levels=lod.GetLODs();
            for(int i=0;i<3;i++){
                var r=levels[i].renderers.Single();
                var mf=r.GetComponent<MeshFilter>();
                if(r.name!=N+"_LOD"+i || !meshes[i].name.EndsWith("_LOD"+i) || !meshes[i].sharedMesh)
                    throw new InvalidOperationException("Unexpected LOD order.");
                if(mf.sharedMesh!=meshes[i].sharedMesh){ mf.sharedMesh=meshes[i].sharedMesh; dirty=true; }
                if(r.sharedMaterial!=material){ r.sharedMaterial=material; dirty=true; }
                if(!r.gameObject.isStatic) throw new InvalidOperationException("Non-static LOD: "+r.name);
                Log(r.name+" "+mf.sharedMesh.GetIndexCount(0)/3+" tris "+r.bounds.ToString("F5"));
            }
            var b=levels[0].renderers[0].bounds;
            if(Mathf.Abs(b.min.y)>.001f || Mathf.Abs(b.size.x-.60f)>.002f ||
               Mathf.Abs(b.size.y-.33f)>.002f || Mathf.Abs(b.size.z-.31f)>.002f)
                throw new InvalidOperationException("Check FBX scale or axes. "+b.ToString("F5"));
            if(dirty){
                lod.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool ok);
                if(!ok) throw new IOException("Failed to save mesh bindings.");
            }
        } finally { PrefabUtility.UnloadPrefabContents(root); }

        var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        Log("saved "+saved.name+" "+saved.GetComponent<LODGroup>().lodCount+" levels");
        var preview=new PreviewRenderUtility();
        try{
            var cam=preview.camera;
            var go=(GameObject)Object.Instantiate(saved,cam.gameObject.scene);
            go.GetComponent<LODGroup>().ForceLOD(0);
            var bounds=go.GetComponent<LODGroup>().GetLODs()[0].renderers[0].bounds;
            var front=Mathf.Sign(bounds.center.z);
            Log("front "+front);
            preview.ambientColor=new Color(.38f,.38f,.38f);
            var key=preview.lights[0];
            var fill=preview.lights[1];
            key.type=fill.type=LightType.Directional;
            key.color=fill.color=Color.white;
            key.intensity=1.17f; fill.intensity=.65f;
            key.transform.rotation=Quaternion.LookRotation(new Vector3(-.42f*front,-.91f,-.65f*front));
            fill.transform.rotation=Quaternion.LookRotation(new Vector3(.84f*front,-.34f,-.45f*front));
            cam.nearClipPlane=.02f;
            cam.farClipPlane=6;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.20f,.23f,.26f);
            cam.orthographic=true;
            cam.orthographicSize=.29f;
            foreach(int pitch in new[]{30,65}){
                float angle= (pitch==30? 32 : 19)*Mathf.Deg2Rad;
                float elevation=pitch*Mathf.Deg2Rad;
                Vector3 dir=new Vector3(front*Mathf.Sin(angle)*Mathf.Cos(elevation),Mathf.Sin(elevation),front*Mathf.Cos(angle)*Mathf.Cos(elevation));
                cam.transform.position=new Vector3(0,.15f,0)+dir*2;
                cam.transform.rotation=Quaternion.LookRotation(-dir);
                preview.BeginPreview(new Rect(0,0,1350,1000),GUIStyle.none);
                preview.Render(true);
                var rt=(RenderTexture)preview.EndPreview();
                var old=RenderTexture.active;
                var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                try{
                    RenderTexture.active=rt;
                    img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                    img.Apply();
                    File.WriteAllBytes(D+"Reference~/"+N+"_Prefab_"+(pitch==30?"ThreeQuarter":"Game65")+".png",img.EncodeToPNG());
                }finally{RenderTexture.active=old; Object.DestroyImmediate(img);}
                Log("Captured "+pitch);
            }
        }finally{preview.Cleanup();}
        Log("DONE");
        Debug.Log("HalfOpenCardboardBox verified. Captures in "+D+"Reference~/");
    }
}
