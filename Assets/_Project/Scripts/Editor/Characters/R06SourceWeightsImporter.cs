using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.Characters
{
    /// <summary>Preserves locked source weights which Unity's native FBX import otherwise prunes below 0.001.</summary>
    public sealed class R06SourceWeightsImporter : AssetPostprocessor
    {
        private const string ModelPath="Assets/_Project/Models/Characters/Cat/R06/PawArena_Cat_Base.fbx";
        private const string ContractPath="Assets/_Project/Models/Characters/Cat/R06/PawArena_Cat_SourceWeights.json";
        private const float CellSize=.0001f;
        [Serializable] private sealed class Contract { public Vertex[] vertices; }
        [Serializable] private sealed class Vertex { public Vector3 position; public string[] names; public float[] weights; }
        public override uint GetVersion() => 1;
        private void OnPreprocessModel()
        {
            if(assetPath!=ModelPath) return;
            context.DependsOnSourceAsset(ContractPath);
        }
        private void OnPostprocessModel(GameObject root)
        {
            if(assetPath!=ModelPath) return;
            var source=JsonUtility.FromJson<Contract>(File.ReadAllText(ContractPath));
            var scale=((ModelImporter)assetImporter).globalScale;
            var renderer=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(renderer==null || source.vertices.Length!=12269) throw new InvalidOperationException("Invalid R06 source-weight contract.");
            var bones=renderer.bones.Select((b,i)=>(b.name,index:i)).ToDictionary(b=>b.name,b=>b.index);
            var grid=new Dictionary<Vector3Int,List<int>>();
            var sourceWorld=new Vector3[source.vertices.Length];
            for(var i=0;i<sourceWorld.Length;i++)
            {
                var p=source.vertices[i].position;sourceWorld[i]=new Vector3(-p.x,p.z,-p.y)*scale;
                var cell=Cell(sourceWorld[i]);if(!grid.TryGetValue(cell,out var list)) grid.Add(cell,list=new List<int>());list.Add(i);
            }
            var mesh=renderer.sharedMesh;var vertices=mesh.vertices;
            var counts=new NativeArray<byte>(vertices.Length,Allocator.Temp);
            var weights=new List<BoneWeight1>(vertices.Length*4);
            try
            {
                for(var i=0;i<vertices.Length;i++)
                {
                    var p=root.transform.InverseTransformPoint(renderer.transform.TransformPoint(vertices[i]));
                    var cell=Cell(p);var best=-1;var distance=float.PositiveInfinity;
                    for(var x=-1;x<=1;x++)for(var y=-1;y<=1;y++)for(var z=-1;z<=1;z++)
                    {
                        if(!grid.TryGetValue(cell+new Vector3Int(x,y,z),out var nearby)) continue;
                        foreach(var j in nearby)
                        { var d=(p-sourceWorld[j]).sqrMagnitude;if(d<distance){distance=d;best=j;} }
                    }
                    if(best<0 || distance>1e-10f) throw new InvalidOperationException("R06 weight correspondence failed at imported vertex "+i+"; refuse guessed mapping.");
                    var vertex=source.vertices[best];counts[i]=(byte)vertex.weights.Length;
                    foreach(var j in Enumerable.Range(0,vertex.weights.Length).OrderByDescending(j=>vertex.weights[j]))
                        weights.Add(new BoneWeight1 { boneIndex=bones[vertex.names[j]],weight=vertex.weights[j] });
                }
                using(var packed=new NativeArray<BoneWeight1>(weights.ToArray(),Allocator.Temp)) mesh.SetBoneWeights(counts,packed);
            }
            finally { counts.Dispose(); }
        }
        private static Vector3Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x/CellSize),Mathf.FloorToInt(p.y/CellSize),Mathf.FloorToInt(p.z/CellSize));
    }
}
