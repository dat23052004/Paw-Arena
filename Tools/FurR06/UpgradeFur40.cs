using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PawArena.Gameplay.Inventory;
using PawArena.Core.Inventory;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

// Run on the isolated validation project with a staged Skins.txt, PNGs and accessory binaries.
public static class UpgradeFur40
{
    const string Root="Assets/_Project/";
    const string Inventory=Root+"ScriptableObjects/Inventory/";
    const string Data=Inventory+"CatSkins/";
    const string Art=Root+"Models/Characters/Cat/R06/Fur/";
    const string Coats=Root+"Materials/Characters/Cat/R06/Fur/";
    const string Images=Root+"Textures/Characters/Cat/R06/Fur/";
    const string Stage="UserSettings/FurR06/";
    static readonly List<int> Palette = new();
    static readonly List<string> Report = new();
    static SkinnedMeshRenderer body;
    static float scale;
    static T Asset<T>(string path) where T:Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception(path);
    static T Save<T>(T value,string path) where T:Object
    {
        var original=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!original){ AssetDatabase.CreateAsset(value,path);return value;}
        if(value is Mesh || value is Texture2D)
        {
            string temp = AssetDatabase.GenerateUniqueAssetPath("Assets/TemporaryFurMesh.asset");
            AssetDatabase.CreateAsset(value,temp);
            value.name=Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(value);
            AssetDatabase.SaveAssets();
            File.Copy(temp,path,true);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            AssetDatabase.DeleteAsset(temp);
            return Asset<T>(path);
        }
        EditorUtility.CopySerialized(value,original);
        Object.DestroyImmediate(value);
        EditorUtility.SetDirty(original);
        return original;
    }
    static Vector3 ToMesh(Vector3 p)=>new Vector3(p.x,p.y,-p.z)*scale;
    static Vector3 Read(BinaryReader f)=>new Vector3(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());
    static void Animate(int fx,Vector3 p,out Vector3 idle,out Vector3 phase,out Vector3 action)
    {
        idle=phase=action=Vector3.zero;
        var sign=Mathf.Sign(p.x);
        if(fx==1)
        {
            idle=new Vector3(.12f*sign,0,.104f)*(p.z-1);
            action=new Vector3(.14f*sign,.1f,.26f)*(p.z-1);
        }
        if(fx==2)action=p-new Vector3(0,.47f,1.1f);
        if(fx==4||fx==5||fx==6)
        {
            var origin=new Vector3(0,.88f,2.72f);
            action=(origin-p)*.20f;
            if(fx!=4)
            {
                idle=(fx==5?1:-1)*new Vector3(1.34f,0,.43f);
                phase=(fx==5?1:-1)*new Vector3(0,.77f,.33f);
                // Positive blend weights interpolate from the starting point.
                action=Vector3.zero;
            }
        }
        if(fx==7)idle=Vector3.forward*.075f;
        if(fx==8)
        {
            idle=new Vector3(.1f*sign,.03f,.105f)*Mathf.Clamp01(p.z-1.93f);
            action=new Vector3(.102f*sign,0,.15f);
        }
        if(fx==9)action=new Vector3(0,0,(p.z-2.525f)*.78f);
    }
    // Fitted cuffs and tail tips cross joints. Sample the four nearest surface
    // vertices in the corresponding limb, then normalize the merged influences.
    // Rigid accessories continue to use their authored bone.
    static readonly Dictionary<string, List<int>> regions = new();
    static readonly Dictionary<(string, Vector3), BoneWeight> bindings = new();
    static Vector3[] surface;
    static BoneWeight[] influences;
    static void CacheBody()
    {
        regions.Clear();
        bindings.Clear();
        surface = body.sharedMesh.vertices;
        influences = body.sharedMesh.boneWeights;
        var bones = body.bones;
        foreach (int i in body.sharedMesh.GetTriangles(0).Distinct())
        {
            var name = bones[influences[i].boneIndex0].name;
            var area = name.StartsWith("Tail_") ? "@tail" :
                name.EndsWith("Arm") || name.EndsWith("Hand") ? "@arm" :
                name.EndsWith("Leg") || name.EndsWith("Foot") ? "@leg" : null;
            if (area == null) continue;
            if (!regions.TryGetValue(area, out var list)) regions.Add(area, list = new List<int>());
            list.Add(i);
        }
    }
    static BoneWeight Fit(string area,Vector3 point)
    {
        if (bindings.TryGetValue((area,point),out var result)) return result;
        var d = new float[] {float.MaxValue,float.MaxValue,float.MaxValue,float.MaxValue};
        var ids = new int[4];
        foreach (var i in regions[area])
        {
            if (area != "@tail" && point.x * surface[i].x < 0f) continue;
            float distance = (surface[i]-point).sqrMagnitude;
            if (distance >= d[3]) continue;
            int slot = 3;
            while (slot > 0 && distance < d[slot-1])
            {
                ids[slot]=ids[slot-1];
                d[slot]=d[slot-1];
                slot--;
            }
            ids[slot]=i;
            d[slot]=distance;
        }
        if (d[3] == float.MaxValue || d[0] > .25f*.25f) throw new Exception("Unbound "+area+" "+point);
        var totals = new float[body.sharedMesh.bindposeCount];
        for(int n=0;n<4;n++)
        {
            var b=influences[ids[n]];
            float w=1f/(d[n]+.000025f);
            totals[b.boneIndex0]+=w*b.weight0;
            totals[b.boneIndex1]+=w*b.weight1;
            totals[b.boneIndex2]+=w*b.weight2;
            totals[b.boneIndex3]+=w*b.weight3;
        }
        var order=Enumerable.Range(0,totals.Length).OrderByDescending(i=>totals[i]).Take(4).ToArray();
        float sum=order.Sum(i=>totals[i]);
        if (!(sum>0)) throw new Exception("Empty skin weights");
        result=new BoneWeight{
            boneIndex0=order[0],weight0=totals[order[0]]/sum,
            boneIndex1=order[1],weight1=totals[order[1]]/sum,
            boneIndex2=order[2],weight2=totals[order[2]]/sum,
            boneIndex3=order[3],weight3=totals[order[3]]/sum};
        bindings[(area,point)]=result;
        return result;
    }
    static Mesh Ornament(string id)
    {
        var verts=new List<Vector3>();var norms=new List<Vector3>();var uv=new List<Vector2>();
        var weights=new List<BoneWeight>();var indices=new List<int>();
        var idle=new List<Vector3>();var phase=new List<Vector3>();var action=new List<Vector3>();
        bool mythic=false;
        using var f=new BinaryReader(File.OpenRead(Stage+id+".bin"));
        while(f.BaseStream.Position<f.BaseStream.Length)
        {
            string bone=System.Text.Encoding.ASCII.GetString(f.ReadBytes(16)).TrimEnd('\0');
            int b=Array.FindIndex(body.bones,t=>t.name==bone);
            if(b<0 && !regions.ContainsKey(bone))throw new Exception(bone);
            int fx=f.ReadInt32(),color=f.ReadInt32(),n=f.ReadInt32(),tri=f.ReadInt32(),offset=verts.Count;
            if(!Palette.Contains(color))Palette.Add(color);
            var slot=Palette.IndexOf(color);
            mythic|=fx!=0;
            for(int i=0;i<n;i++)
            {
                var p=Read(f);var normal=Read(f);
                Animate(fx,p,out var a,out var b2,out var c);
                if(fx==2||fx==9)p-=c;
                if(fx==5||fx==6){p-=2*a+b2;a*=2;b2*=2;}
                else {p-=a;a*=2;}
                verts.Add(ToMesh(p));norms.Add(ToMesh(normal).normalized);
                uv.Add(new Vector2((slot+.5f)/512,.5f));
                weights.Add(b<0 ? Fit(bone,ToMesh(p)) : new BoneWeight{boneIndex0=b,weight0=1});
                idle.Add(ToMesh(a));phase.Add(ToMesh(b2));action.Add(ToMesh(c));
            }
            for(int t=0;t<tri;t++)
            {
                int a=f.ReadInt32(),b1=f.ReadInt32(),c=f.ReadInt32();
                indices.Add(offset+a);indices.Add(offset+c);indices.Add(offset+b1);
            }
        }
        var mesh=new Mesh{name="Fur_"+id};
        mesh.SetVertices(verts);mesh.SetNormals(norms);mesh.SetUVs(0,uv);
        mesh.SetTriangles(indices,0);mesh.bindposes=body.sharedMesh.bindposes;
        mesh.boneWeights=weights.ToArray();
        if(mythic)
        {
            mesh.AddBlendShapeFrame("FurIdle",100,idle.ToArray(),null,null);
            mesh.AddBlendShapeFrame("FurOrbit",100,phase.ToArray(),null,null);
            mesh.AddBlendShapeFrame("FurAction",100,action.ToArray(),null,null);
        }
        mesh.RecalculateBounds();
        Report.Add(id+" vertices="+mesh.vertexCount+" tris="+indices.Count/3+" blended="+weights.Count(w=>w.weight1>0.001f)+" shapes="+mesh.blendShapeCount);
        return Save(mesh,Art+mesh.name+".asset");
    }
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var actor=Asset<GameObject>(Root+"Prefabs/Player/PF_Player.prefab");
        body=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(t=>t.name=="SK_Cat_UnityRefined");
        var hand=body.sharedMesh.bindposes[Array.FindIndex(body.bones,t=>t.name=="LeftHand")].inverse.MultiplyPoint3x4(Vector3.zero);
        scale=.48870823f;
        Debug.Log("R06HAND "+hand.ToString("F4")+" bounds="+body.sharedMesh.bounds);
        if(Vector3.Distance(hand,ToMesh(new Vector3(1.84407f,-.01274f,1.51942f)))>.01f)throw new Exception("Invalid hand space");
        CacheBody();
        Report.Clear();
        Palette.Clear();
        var lines=File.ReadAllLines(Stage+"Skins.txt").Where(s=>!string.IsNullOrWhiteSpace(s)).Select(s=>s.Split(' ')).ToArray();
        var library=Asset<CatSkinLibrary>(Data+"CatSkinLibrary.asset");
        var trim=Asset<Material>(Coats+"M_Fur_Trim.mat");
        var meshes=new Dictionary<string,Mesh>();
        foreach(var line in lines)meshes.Add(line[0],Ornament(line[0]));
        if(Palette.Count>512)throw new Exception("palette overflow");
        var swatches=new Texture2D(512,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,name="FurSwatches"};
        for(int i=0;i<Palette.Count;i++){
            int v=Palette[i];swatches.SetPixel(i,0,new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255));
        }
        swatches.Apply();
        var atlas=Save(swatches,Art+"FurSwatches.asset");
        if(trim.GetTexture("_BaseMap")!=atlas)throw new Exception("Trim palette reference changed");
        foreach(var line in lines)
        {
            var def=library.Skins.Single(s=>s.ItemId=="fur_"+line[0]);
            var so=new SerializedObject(def);
            so.FindProperty("_detailMesh").objectReferenceValue=meshes[line[0]];
            so.FindProperty("_detailMaterial").objectReferenceValue=trim;
            var names=so.FindProperty("_detailBoneNames");
            names.arraySize=body.bones.Length;
            for(int i=0;i<names.arraySize;i++)names.GetArrayElementAtIndex(i).stringValue=body.bones[i].name;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
        }
        AssetDatabase.SaveAssets();
        Report.Add("Saved "+meshes.Count+" details, "+Palette.Count+" swatches");
        File.WriteAllLines("Library/FurCreatedV2.txt", Report);
        RenderAll();
    }
    static void RenderAll(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  string folder="Assets/_Project/ScriptableObjects/Inventory/CatSkins/";
  var lib=AssetDatabase.LoadAssetAtPath<CatSkinLibrary>(folder+"CatSkinLibrary.asset");
  var cat=AssetDatabase.LoadAssetAtPath<ItemCatalog>(folder+"CatSkinCatalog.asset");
  var inv=new InventoryService(cat);
  var actor=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/PF_Player.prefab"));
  var skin=actor.GetComponent<CatSkinController>();
  skin.Initialize(lib,inv);
  var body=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="SK_Cat_UnityRefined");
  var camera=new GameObject("Camera").AddComponent<Camera>();
  camera.orthographic=true;camera.orthographicSize=1.32f;camera.clearFlags=CameraClearFlags.SolidColor;
  camera.backgroundColor=new Color(.09f,.14f,.23f);
  var sun=new GameObject("Key").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.45f;
  RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;
  var rt=new RenderTexture(448,448,24);
  camera.targetTexture=rt;
  var im=new Texture2D(448,448,TextureFormat.RGB24,false);
  Directory.CreateDirectory("Library/FurScreens");
  foreach(var s in lib.Skins){
    inv.TryGrant(s.ItemId);
    inv.TryEquip(s.ItemId,SkinInventorySession.SkinSlot);
    if(skin.CurrentSkinId!=s.ItemId||body.sharedMaterials[0]!=s.Coat)throw new Exception("inventory failed: "+s.ItemId);
    if(s.Coat.GetTexture("_EmissionMap")&&!s.Coat.IsKeywordEnabled("_EMISSION")){
      s.Coat.EnableKeyword("_EMISSION");EditorUtility.SetDirty(s.Coat);
    }

    foreach(int sign in new[]{1,-1}){
      var center=new Vector3(0,1.08f,0);
      var eye=new Vector3(.18f,.14f,sign*6f);
      camera.transform.position=center+eye;camera.transform.LookAt(center);
      sun.transform.rotation=Quaternion.LookRotation(new Vector3(.46f,-.57f,-sign));
      camera.Render();camera.Render();RenderTexture.active=rt;
      im.ReadPixels(new Rect(0,0,448,448),0,0);im.Apply();
      File.WriteAllBytes("Library/FurScreens/"+s.ItemId+(sign==1?"":"_back")+".png",im.EncodeToPNG());
      RenderTexture.active=null;
    }
  }
  AssetDatabase.SaveAssets();
  Debug.Log("FUR_INVENTORY_PASS count="+lib.Skins.Count+" emission="+lib.Skins.Count(x=>x.Coat.IsKeywordEnabled("_EMISSION")));
 }
}
