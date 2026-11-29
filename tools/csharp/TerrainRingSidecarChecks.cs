using Godot;
using System;
using System.Linq;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainRingSidecarChecks
{
    internal static void Run(Action<bool,string> require)
    {
        var patch=new TerrainRingLayout.Patch(new Vector3I(0,0,1),160,TerrainRingLayout.Mask.None);
        Vector2 left=new(16,16),right=new(96,96);
        var vertices=new[]{new Vector3(0,1,0),new Vector3(0,1,1),new Vector3(1,1,0),
            new Vector3(96,2,96),new Vector3(97,2,96),new Vector3(96,2,97)};
        A Surface()
        {
            var a=new A();a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex]=vertices;a[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,6).ToArray();
            a[(int)Mesh.ArrayType.Color]=Enumerable.Repeat(Colors.White,6).ToArray();a[(int)Mesh.ArrayType.TexUV]=new Vector2[6];return a;
        }
        var structures=new A();structures.Resize(3);structures[0]=Surface();
        var surfaces=new A{Surface(),Surface(),Surface(),Surface()};
        var openings=new[]{new Vector4(20,20,5,0)};
        A Roots(string name)=>new(){new D{[name]=left},new D{[name]=right}};
        var features=new D{["surfaces"]=surfaces,["openings"]=openings,["cavities"]=Roots("owner"),
            ["liquids"]=Roots("position"),["waterfalls"]=Roots("position")};
        var ranges=Enumerable.Range(0,4).SelectMany(i=>new[]{
            new TerrainOwnedRange(i,left,0,3,new Rect2(left,Vector2.One)),
            new TerrainOwnedRange(i,right,3,3,new Rect2(right,Vector2.One))}).ToArray();
        var catalogue=new TerrainRingSidecars(structures,features,ranges.Where(r=>r.Surface==0),ranges);
        var partial=patch with{Hole=new TerrainRingLayout.Mask(0,0,2,5)};
        require(!catalogue.SameStructureOwnership(patch,partial)&&!catalogue.SameFeatureOwnership(patch,partial),"Root ownership change was ignored");
        var subset=catalogue.Structures(partial);
        require(subset[0].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(vertices.Skip(3))&&
            catalogue.StructureDetail(partial).Length==1,"Structure ownership selected incorrect root vertices");
        var selected=catalogue.Features(partial);
        foreach(var a in selected["surfaces"].AsGodotArray())
            require(a.AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(vertices.Skip(3)),"Feature ownership selected incorrect triangles");
        foreach(string name in new[]{"cavities","liquids","waterfalls"})require(selected[name].AsGodotArray().Count==1,"Feature ownership duplicated or lost root metadata");
        require(selected["openings"].AsVector4Array().SequenceEqual(openings),"Coverage changed invariant cave openings");
        var hidden=patch with{Hole=new TerrainRingLayout.Mask(0,0,4,4)};
        require(catalogue.Structures(hidden)[0].VariantType==Variant.Type.Nil&&catalogue.Features(hidden)["surfaces"].AsGodotArray().All(a=>a.AsGodotArray().Count==0),"Hidden roots emitted geometry");
        require(ReferenceEquals(catalogue.Structures(patch),structures)&&ReferenceEquals(catalogue.Features(patch),features),"Restoring all roots rebuilt immutable sidecars");
    }
}
