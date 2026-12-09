using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Worker-side exact triangle partitioning. Upload steps change neither resolution nor collision.</summary>
internal static class CaveMeshPartitions
{
    internal static void Prepare(D product,int maximumTriangles)
    {
        if(!product.TryGetValue("valid",out var valid)||!valid.AsBool()||product.ContainsKey("mesh_parts"))return;
        var arrays=product["arrays"].AsGodotArray();
        Vector3[]? collision=product.TryGetValue("collision_faces",out var faces)?faces.AsVector3Array():null;
        product["mesh_parts"]=Split(arrays,maximumTriangles,collision);
    }

    internal static void PrepareSurface(D product,int maximumTriangles)
    {
        if(!product.TryGetValue("valid",out var valid)||!valid.AsBool()||product.ContainsKey("surface_parts"))return;
        var surfaces=new A();
        foreach(var entry in product["groups"].AsGodotDictionary())
        {
            using var group=entry.Value.AsGodotDictionary();
            bool hasAtlas=group.TryGetValue("atlas",out var rawAtlas);
            using var atlas=hasAtlas?rawAtlas.AsGodotDictionary():null;
            // Pull the full source atlas out of native Variant storage once
            // per group, not once for every small upload partition.
            byte[]? original=atlas?["bytes"].AsByteArray();
            int landMask=atlas is null||original is null?CaveSurfacePayload.AllLandBiomes:
                CaveSurfacePayload.LandBiomeMask(atlas,original);
            using var arrays=group["arrays"].AsGodotArray();
            using var split=Split(arrays,maximumTriangles,retainSourceVertices:hasAtlas,includeCollision:false);
            foreach(var raw in split)
            {
                var part=raw.AsGodotDictionary();part["source_id"]=entry.Key;
                // Reindex VERTEX_ID with the exact source mapping. Physical
                // faces are split independently below; don't expand a second
                // collision array here only to throw it away again.
                if(atlas is not null&&original is not null)
                {
                    using var sliced=SliceAtlas(atlas,original,part["source_vertices"].AsInt32Array());
                    sliced[CaveSurfacePayload.EntranceLandMask]=landMask;
                    part["atlas"]=sliced;
                    part.Remove("source_vertices");
                }
                surfaces.Add(part);
            }
        }
        var faces=product["collision_faces"].AsVector3Array();var collision=new A();
        for(int begin=0;begin<faces.Length;begin+=maximumTriangles*3)
        {
            CaveJobCancellation.Checkpoint();
            collision.Add(faces.AsSpan(begin,Math.Min(maximumTriangles*3,faces.Length-begin)).ToArray());
        }
        product["surface_parts"]=surfaces;product["collision_parts"]=collision;
    }

    private static D SliceAtlas(D atlas,byte[] original,int[] source)
    {
        int width=atlas["width"].AsInt32(),stride=atlas["texels_per_vertex"].AsInt32()*16;
        int rows=Math.Max(1,(int)(((long)source.Length*stride+width*16-1)/(width*16)));
        var bytes=new byte[checked(rows*width*16)];
        for(int index=0;index<source.Length;index++)
            original.AsSpan(checked(source[index]*stride),stride).CopyTo(bytes.AsSpan(index*stride,stride));
        var result=atlas.Duplicate();result["height"]=rows;result["bytes"]=bytes;result["vertices"]=source.Length;
        // These immutable classifications belong with numerical preparation,
        // not the scene-thread texture/material upload of every surface part.
        result["buried_vertices"]=CaveSurfacePayload.BuriedVertices(result,bytes);
        result["grass_and_coast_only"]=CaveSurfacePayload.UsesOnlyGrassAndCoast(result,bytes);
        return result;
    }

    internal static A Split(A arrays,int maximumTriangles,Vector3[]? collision=null,bool retainSourceVertices=false,bool includeCollision=true)
    {
        if(maximumTriangles<1)throw new ArgumentOutOfRangeException(nameof(maximumTriangles));
        var result=new A();if(arrays.Count==0)return result;
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if(vertices.Length==0)return result;
        bool indexed=arrays[(int)Mesh.ArrayType.Index].VariantType!=Variant.Type.Nil;
        int[] indices=indexed?arrays[(int)Mesh.ArrayType.Index].AsInt32Array():Array.Empty<int>();
        int corners=indexed?indices.Length:vertices.Length;
        if(corners%3!=0||collision is not null&&collision.Length!=corners)throw new InvalidOperationException("Cave render and collision triangles must have identical topology");
        if(corners<=maximumTriangles*3)
        {
            var part=new D{["arrays"]=arrays};
            if(includeCollision)part["collision_faces"]=collision??Expand(vertices,indices,indexed,0,corners);
            if(retainSourceVertices){var source=new int[vertices.Length];for(int index=0;index<source.Length;index++)source[index]=index;part["source_vertices"]=source;}
            result.Add(part);return result;
        }
        // Read each packed attribute once, off the scene thread. All channels
        // are copied without quantization, recomputed normals or dropped data.
        var channels=new System.Array?[arrays.Count];
        for(int slot=0;slot<arrays.Count;slot++)
        {
            if(slot==(int)Mesh.ArrayType.Index||arrays[slot].VariantType==Variant.Type.Nil)continue;
            channels[slot]=ReadChannel(arrays[slot]);
            if(channels[slot]!.Length%vertices.Length!=0)throw new InvalidOperationException("Cave vertex attribute has incompatible cardinality");
        }
        for(int begin=0;begin<corners;begin+=maximumTriangles*3)
        {
            CaveJobCancellation.Checkpoint();
            int length=Math.Min(maximumTriangles*3,corners-begin);
            var source=new List<int>(Math.Min(length,vertices.Length));var lookup=new Dictionary<int,int>();var remapped=new int[length];
            for(int offset=0;offset<length;offset++)
            {
                int original=indexed?indices[begin+offset]:begin+offset;
                if((uint)original>=(uint)vertices.Length)throw new InvalidOperationException("Cave triangle index is outside its vertex buffer");
                if(!lookup.TryGetValue(original,out int local)){local=source.Count;source.Add(original);lookup.Add(original,local);}
                remapped[offset]=local;
            }
            var part=new A();part.Resize(arrays.Count);
            for(int slot=0;slot<channels.Length;slot++)
                if(channels[slot] is {} channel)part[slot]=CopyChannel(channel,source,channel.Length/vertices.Length);
            part[(int)Mesh.ArrayType.Index]=remapped;
            var output=new D{["arrays"]=part};
            if(includeCollision)output["collision_faces"]=collision is null?Expand(vertices,indices,indexed,begin,length):collision.AsSpan(begin,length).ToArray();
            if(retainSourceVertices)output["source_vertices"]=source.ToArray();
            result.Add(output);
        }
        return result;
    }

    private static Vector3[] Expand(Vector3[] vertices,int[] indices,bool indexed,int begin,int count)
    {
        var faces=new Vector3[count];
        for(int i=0;i<count;i++)faces[i]=vertices[indexed?indices[begin+i]:begin+i];
        return faces;
    }
    private static System.Array ReadChannel(Variant channel)=>channel.VariantType switch
    {
        Variant.Type.PackedVector3Array=>channel.AsVector3Array(),Variant.Type.PackedVector2Array=>channel.AsVector2Array(),
        Variant.Type.PackedVector4Array=>channel.AsVector4Array(),Variant.Type.PackedColorArray=>channel.AsColorArray(),
        Variant.Type.PackedFloat32Array=>channel.AsFloat32Array(),Variant.Type.PackedFloat64Array=>channel.AsFloat64Array(),
        Variant.Type.PackedInt32Array=>channel.AsInt32Array(),Variant.Type.PackedInt64Array=>channel.AsInt64Array(),
        Variant.Type.PackedByteArray=>channel.AsByteArray(),
        _=>throw new InvalidOperationException("Unsupported cave mesh attribute type "+channel.VariantType)
    };
    private static Variant CopyChannel(System.Array channel,List<int> vertices,int stride)=>channel switch
    {
        Vector3[] v=>Copy(v,vertices,stride),Vector2[] v=>Copy(v,vertices,stride),Vector4[] v=>Copy(v,vertices,stride),
        Color[] v=>Copy(v,vertices,stride),float[] v=>Copy(v,vertices,stride),double[] v=>Copy(v,vertices,stride),
        int[] v=>Copy(v,vertices,stride),long[] v=>Copy(v,vertices,stride),byte[] v=>Copy(v,vertices,stride),
        _=>throw new InvalidOperationException("Unsupported cave mesh channel")
    };
    private static T[] Copy<T>(T[] input,List<int> vertices,int stride)
    {
        var result=new T[vertices.Count*stride];
        for(int i=0;i<vertices.Count;i++)input.AsSpan(vertices[i]*stride,stride).CopyTo(result.AsSpan(i*stride,stride));
        return result;
    }
}
