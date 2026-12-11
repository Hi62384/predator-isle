using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Continuous rest-space anatomical fields shared by every body and
/// appendage vertex, including seams. No material-ID interpolation artifacts.</summary>
internal sealed class BlobRegionalSurface
{
    private readonly record struct Zone(Vector3 Center,Vector3 InverseRadius,Basis Inverse,Vector4 Weight);
    private readonly List<Zone> zones=new();
    private readonly Vector3 phase;
    private readonly float size,veins,detail,boils,holes;
    internal BlobRegionalSurface(D dna,A features)
    {
        size=Math.Max(.15f,dna["size"].AsSingle());phase=dna["surface_phase"].AsVector3();
        var controls=dna["controls"].AsGodotDictionary();
        veins=Math.Clamp(controls["veins"].AsSingle(),0,1.6f);
        detail=Math.Clamp(controls["detail"].AsSingle(),0,1.5f);
        boils=Math.Clamp(controls["sacs"].AsSingle(),0,1);
        holes=Math.Clamp(Math.Max(controls["lattice"].AsSingle(),controls["cavities"].AsSingle()),0,1);
        foreach(var raw in features)
        {
            var f=raw.AsGodotDictionary();string kind=f["feature_type"].AsString();
            if(f.TryGetValue("omitted",out var omitted)&&omitted.AsBool())continue;
            Vector4 weight=kind switch
            {
                "inflated_sac" or "satellite_sac"=>new(.95f,.42f,0,0),
                "growth_nodule" or "hanging_lobe" or "boil_nodule"=>new(.24f,.92f,.12f,.18f),
                "porous_mantle" or "lattice_opening"=>new(.12f,.18f,1,.18f),
                "recess" or "cavity_organ"=>new(.30f,0,.95f,.56f),
                "embedded_face" or "anatomical_face_module"=>new(.55f,.1f,.14f,.78f),
                "limb_socket" or "muscle_shoulder" or "vine_socket" or "stalk_socket" or "tissue_graft" or "structural_muscle_band"=>new(.48f,0,.1f,1),
                "vascular_trunk"=>new(1,0,0,.10f),_=>Vector4.Zero
            };
            if(weight==Vector4.Zero)continue;
            var r=f["radii"].AsVector3()*1.65f+Vector3.One*size*.085f;
            var center=f["center"].AsVector3();
            if(f.TryGetValue("surface_attachment",out var seat))center=seat.AsGodotDictionary()["point"].AsVector3();
            var inverse=f.TryGetValue("inverse_basis",out var basis)?basis.AsBasis():Basis.Identity;
            zones.Add(new Zone(center,new Vector3(1/Math.Max(r.X,.035f),1/Math.Max(r.Y,.035f),1/Math.Max(r.Z,.035f)),inverse,weight));
        }
    }
    private static float S(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    internal Vector4 Sample(Vector3 p)
    {
        var q=p/size+phase;
        float slow=MathF.Sin(q.X*3.1f+MathF.Sin(q.Z*2.3f))*MathF.Cos(q.Y*2.9f+q.Z);
        float cross=MathF.Sin(q.Z*3.7f+q.Y*1.6f)*MathF.Cos(q.X*2.5f);
        var result=new Vector4(S(.05f,.8f,slow)*.52f,S(.15f,.86f,cross)*.65f,S(.38f,.88f,-slow)*.48f,0);
        foreach(var zone in zones)
        {
            float t=((zone.Inverse*(p-zone.Center))*zone.InverseRadius).LengthSquared();
            if(t>=1.55f)continue;
            float influence=1-S(.12f,1.55f,t);
            var w=zone.Weight*influence;
            result=new Vector4(Math.Max(result.X,w.X),Math.Max(result.Y,w.Y),Math.Max(result.Z,w.Z),Math.Max(result.W,w.W));
        }
        return new Vector4(Math.Clamp(result.X*veins,0,1),Math.Clamp(result.Y*boils*detail,0,1),
            Math.Clamp(result.Z*holes*detail,0,1),Math.Clamp(result.W,0,1));
    }
    internal void Paint(D mesh,bool enabled)
    {
        var vertices=mesh["vertices"].AsVector3Array();var values=new float[vertices.Length*4];
        if(enabled)for(int i=0;i<vertices.Length;i++){var v=Sample(vertices[i]);int j=i*4;values[j]=v.X;values[j+1]=v.Y;values[j+2]=v.Z;values[j+3]=v.W;}
        mesh["regions"]=values;
    }
}
