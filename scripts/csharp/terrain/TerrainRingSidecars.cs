using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

// A root can extend across a tile boundary, but exactly one half-open owner
// emits it. The complete generated geometry is immutable; changing a terrain
// mask merely selects ranges from its root catalogue.
internal readonly record struct TerrainOwnedRange(int Surface,Vector2 Root,int Start,int Count,Rect2? Detail=null);

internal sealed class TerrainRingSidecars
{
    private readonly A structures;
    private readonly D features;
    private readonly TerrainOwnedRange[] structureRanges,featureRanges;
    private readonly Vector2[] featureRoots;
    internal long Bytes{get;}

    internal TerrainRingSidecars(A structures,D features,
        IEnumerable<TerrainOwnedRange> structureRanges,IEnumerable<TerrainOwnedRange> featureRanges)
    {
        this.structures=structures;this.features=features;
        this.structureRanges=structureRanges.ToArray();this.featureRanges=featureRanges.ToArray();
        var roots=new List<Vector2>();
        if(features.Count>0)
        {
            foreach(string name in new[]{"cavities","liquids","waterfalls"})
                foreach(var raw in features[name].AsGodotArray())
                {
                    var record=raw.AsGodotDictionary();
                    roots.Add(record[name=="cavities"?"owner":"position"].AsVector2());
                }
        }
        featureRoots=roots.ToArray();
        Bytes=TerrainPayloadMemory.Estimate(structures)+TerrainPayloadMemory.Estimate(features)
            +64L*(this.structureRanges.Length+this.featureRanges.Length)+8L*featureRoots.Length;
    }

    private static bool Owns(TerrainRingLayout.Patch patch,Vector2 point)=>patch.Contains(point.X,point.Y);
    internal bool SameStructureOwnership(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)=>
        a.Hole==b.Hole||structureRanges.All(root=>Owns(a,root.Root)==Owns(b,root.Root));
    internal bool SameFeatureOwnership(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)=>
        a.Hole==b.Hole||featureRoots.All(root=>Owns(a,root)==Owns(b,root));
    internal A Structures(TerrainRingLayout.Patch patch)=>
        SelectSurfaces(structures,structureRanges,patch,true);
    internal Rect2[] StructureDetail(TerrainRingLayout.Patch patch)=>
        structureRanges.Where(r=>r.Detail.HasValue&&Owns(patch,r.Root)).Select(r=>r.Detail!.Value).ToArray();
    internal D Features(TerrainRingLayout.Patch patch)
    {
        if(features.Count==0||patch.Hole.Empty||featureRoots.All(root=>Owns(patch,root)))return features;
        var output=features.Duplicate();
        output["surfaces"]=SelectSurfaces(features["surfaces"].AsGodotArray(),featureRanges,patch);
        foreach(string name in new[]{"cavities","liquids","waterfalls"})
        {
            var visible=new A();
            foreach(var raw in features[name].AsGodotArray())
            {
                var record=raw.AsGodotDictionary();
                if(Owns(patch,record[name=="cavities"?"owner":"position"].AsVector2()))visible.Add(raw);
            }
            output[name]=visible;
        }
        // Openings intersecting this carrier are invariant, even when the
        // cavity shell itself is owned by an adjacent or finer patch.
        return output;
    }

    private static A SelectSurfaces(A source,TerrainOwnedRange[] ranges,TerrainRingLayout.Patch patch,bool absentIsNil=false)
    {
        if(patch.Hole.Empty||ranges.All(r=>Owns(patch,r.Root)))return source;
        var result=source.Duplicate();
        for(int surface=0;surface<source.Count;surface++)
        {
            if(source[surface].VariantType==Variant.Type.Nil)continue;
            var arrays=source[surface].AsGodotArray();
            if(arrays.Count==0)continue;
            var roots=ranges.Where(r=>r.Surface==surface).ToArray();
            var visible=roots.Where(r=>Owns(patch,r.Root)).ToArray();
            if(visible.Length==roots.Length)continue;
            if(visible.Length==0){result[surface]=absentIsNil?default(Variant):Variant.From(new A());continue;}
            int count=visible.Sum(r=>r.Count);
            var vertices=new Vector3[count];var normals=new Vector3[count];
            var colors=new Color[count];var uv=new Vector2[count];
            var sourceVertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var sourceNormals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var sourceColors=arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var sourceUv=arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            if(roots.Sum(r=>r.Count)!=sourceVertices.Length)
                throw new InvalidOperationException("Incomplete terrain feature ownership catalogue.");
            int index=0;
            foreach(var range in visible)
            {
                System.Array.Copy(sourceVertices,range.Start,vertices,index,range.Count);
                System.Array.Copy(sourceNormals,range.Start,normals,index,range.Count);
                System.Array.Copy(sourceColors,range.Start,colors,index,range.Count);
                System.Array.Copy(sourceUv,range.Start,uv,index,range.Count);
                index+=range.Count;
            }
            var selected=new A();selected.Resize((int)Mesh.ArrayType.Max);
            selected[(int)Mesh.ArrayType.Vertex]=vertices;
            selected[(int)Mesh.ArrayType.Normal]=normals;
            selected[(int)Mesh.ArrayType.Color]=colors;
            selected[(int)Mesh.ArrayType.TexUV]=uv;
            result[surface]=selected;
        }
        return result;
    }
}
