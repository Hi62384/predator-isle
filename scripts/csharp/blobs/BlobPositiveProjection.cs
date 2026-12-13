using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Worker-local positive geometry projection, with all feature data
/// decoded once. Updates newly fused paths in feature order, preserving
/// the original smooth-union composition and avoiding native Variant calls
/// inside every Newton projection sample.</summary>
internal sealed class BlobPositiveProjection
{
    private readonly List<(BlobVisualField.Primitive Shape,double Blend)> fields=new();
    private readonly D dna;
    private readonly double blend;
    private static readonly string[] TissueNames={"flesh","sac","sponge","root","face","membrane","belly","leg","cavity","cartilage","vein","eye","mouth"};
    internal BlobPositiveProjection(A features,D value)
    {
        dna=value;blend=Math.Max(.001,dna["size"].AsDouble()*.12*dna["controls"].AsGodotDictionary()["fusion"].AsDouble());
        foreach(var entry in features)Update(entry.AsGodotDictionary());
    }
    internal void Update(D feature)
    {
        if(feature["subtract"].AsBool()||feature.ContainsKey("points")&&(!feature.TryGetValue("fused_path",out var fused)||!fused.AsBool()))return;
        int id=feature["id"].AsInt32();
        var p=new BlobVisualField.Primitive(feature,dna,TissueNames,.04f,false);
        var r=feature["radii"].AsVector3();double k=feature["pass_created"].AsInt32()>=4?Math.Min(blend,Math.Min(r.X,Math.Min(r.Y,r.Z))*.6):blend;
        int index=fields.FindIndex(x=>x.Shape.Id>=id);
        var item=(p,k);
        if(index<0)fields.Add(item);
        else if(fields[index].Shape.Id==id)fields[index]=item;
        else fields.Insert(index,item);
    }
    internal double Evaluate(Vector3 point)
    {
        double distance=100;
        foreach(var field in fields)
        {
            // A positive primitive outside the current union cannot lower
            // it once its conservative bounding sphere is beyond the blend.
            double d=field.Shape.Distance(point),k=field.Blend;
            double h=Math.Max(k-Math.Abs(distance-d),0)/k;
            distance=Math.Min(distance,d)-h*h*k*.25;
        }
        return distance;
    }
}
