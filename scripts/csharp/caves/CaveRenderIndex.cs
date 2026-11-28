using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Caves;

/// <summary>Exact attribute welding for live cave mesh upload. No positional
/// quantization or normal smoothing; any distinct corner remains distinct.</summary>
internal static class CaveRenderIndex
{
    private readonly record struct Corner(Vector3 Position,Vector3 Normal,Color Color,Vector2 Uv,Vector2 Uv2);
    internal static A Weld(A arrays,out Vector3[] faces)
    {
        faces=arrays.Count==0?Array.Empty<Vector3>():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if(faces.Length<12||faces.Length%3!=0||arrays.Count!=(int)Mesh.ArrayType.Max)return arrays;
        if(arrays[(int)Mesh.ArrayType.Index].VariantType!=Variant.Type.Nil)return arrays;
        // Do not silently drop a new attribute added by a later biome.
        for(int i=0;i<arrays.Count;i++)
        {
            if(i==(int)Mesh.ArrayType.Vertex||i==(int)Mesh.ArrayType.Normal||i==(int)Mesh.ArrayType.Color||
                i==(int)Mesh.ArrayType.TexUV||i==(int)Mesh.ArrayType.TexUV2)continue;
            if(arrays[i].VariantType!=Variant.Type.Nil)return arrays;
        }
        var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var colors=arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        bool hasUv=arrays[(int)Mesh.ArrayType.TexUV].VariantType!=Variant.Type.Nil;
        bool hasUv2=arrays[(int)Mesh.ArrayType.TexUV2].VariantType!=Variant.Type.Nil;
        var uv=hasUv?arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array():Array.Empty<Vector2>();
        var uv2=hasUv2?arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array():Array.Empty<Vector2>();
        if(normals.Length!=faces.Length||colors.Length!=faces.Length||
            hasUv&&uv.Length!=faces.Length||hasUv2&&uv2.Length!=faces.Length)return arrays;
        var lookup=new Dictionary<Corner,int>(faces.Length/2);
        var unique=new List<Corner>(faces.Length/2);var indices=new int[faces.Length];
        for(int i=0;i<faces.Length;i++)
        {
            var corner=new Corner(faces[i],normals[i],colors[i],hasUv?uv[i]:Vector2.Zero,hasUv2?uv2[i]:Vector2.Zero);
            if(!lookup.TryGetValue(corner,out int index))
            {index=unique.Count;lookup.Add(corner,index);unique.Add(corner);}
            indices[i]=index;
        }
        // Require a material reduction after accounting for the index buffer.
        if(unique.Count>faces.Length*.75)return arrays;
        int count=unique.Count;var positions=new Vector3[count];var ns=new Vector3[count];var cs=new Color[count];
        var first=new Vector2[hasUv?count:0];var second=new Vector2[hasUv2?count:0];
        for(int i=0;i<count;i++)
        {
            var value=unique[i];positions[i]=value.Position;ns[i]=value.Normal;cs[i]=value.Color;
            if(hasUv)first[i]=value.Uv;if(hasUv2)second[i]=value.Uv2;
        }
        var result=new A();result.Resize((int)Mesh.ArrayType.Max);
        result[(int)Mesh.ArrayType.Vertex]=positions;result[(int)Mesh.ArrayType.Normal]=ns;result[(int)Mesh.ArrayType.Color]=cs;
        if(hasUv)result[(int)Mesh.ArrayType.TexUV]=first;if(hasUv2)result[(int)Mesh.ArrayType.TexUV2]=second;
        result[(int)Mesh.ArrayType.Index]=indices;return result;
    }
}
